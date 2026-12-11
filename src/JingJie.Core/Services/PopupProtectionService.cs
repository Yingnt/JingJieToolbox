using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using JingJie.Core.Infrastructure;
using JingJie.Core.Models;
using JingJie.Core.Native;

namespace JingJie.Core.Services;

public sealed class PopupProtectionService : IDisposable
{
    private static readonly string[] SmartTitleKeywords =
    {
        "广告", "推广", "优惠", "红包", "抽奖", "福利", "今日推荐", "热点资讯", "今日", "限时", "秒杀", "直播", "游戏", "免费领取", "扫码", "下载客户端", "新闻",
        "弹窗", "活动推荐", "限时活动", "点击领取", "立即下载", "软件推荐", "资讯推荐"
    };

    private static readonly HashSet<string> BrowserProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        "chrome.exe", "msedge.exe", "firefox.exe", "iexplore.exe", "opera.exe", "msedgewebview2.exe", "vivaldi.exe", "brave.exe",
        "brave.exe", "360se.exe", "360chrome.exe", "qqbrowser.exe", "sogouexplorer.exe"
    };

    private readonly SettingsService _settings;
    private readonly object _gate = new();
    private readonly HashSet<IntPtr> _pending = new();
    private readonly Dictionary<IntPtr, long> _lastHandled = new();
    private readonly Queue<PopupBlockRecord> _records = new();
    private readonly List<IntPtr> _hooks = new();
    private NativeMethods.WinEventDelegate? _winEventCallback;
    private System.Threading.Timer? _scanTimer;
    private CancellationTokenSource? _cts;
    private bool _running;

    public event EventHandler<PopupBlockRecord>? PopupBlocked;

    public PopupProtectionService(SettingsService settings) => _settings = settings;

    public bool IsRunning => _running;
    public int ActiveHookCount => _hooks.Count;

    public IReadOnlyList<PopupBlockRecord> RecentRecords
    {
        get { lock (_gate) return _records.ToList(); }
    }

    public void Start()
    {
        if (_running) return;
        _running = true;
        _cts = new CancellationTokenSource();
        _winEventCallback = OnWinEvent;
        // SetWinEventHook requires eventMin <= eventMax. The new-window and
        // foreground events are in different ranges, so install two hooks.
        var showHook = NativeMethods.SetWinEventHook(NativeMethods.EVENT_OBJECT_SHOW,
            NativeMethods.EVENT_OBJECT_SHOW, IntPtr.Zero, _winEventCallback, 0, 0,
            NativeMethods.WINEVENT_OUTOFCONTEXT | NativeMethods.WINEVENT_SKIPOWNPROCESS);
        if (showHook != IntPtr.Zero) _hooks.Add(showHook);
        var foregroundHook = NativeMethods.SetWinEventHook(NativeMethods.EVENT_SYSTEM_FOREGROUND,
            NativeMethods.EVENT_SYSTEM_FOREGROUND, IntPtr.Zero, _winEventCallback, 0, 0,
            NativeMethods.WINEVENT_OUTOFCONTEXT | NativeMethods.WINEVENT_SKIPOWNPROCESS);
        if (foregroundHook != IntPtr.Zero) _hooks.Add(foregroundHook);
        _scanTimer = new System.Threading.Timer(_ => ScanVisibleWindows(), null, 1200, 3000);
        AppLogger.Info("弹窗拦截服务已启动");
    }

    public void Stop()
    {
        if (!_running) return;
        _running = false;
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
        foreach (var hook in _hooks) NativeMethods.UnhookWinEvent(hook);
        _hooks.Clear();
        _lastHandled.Clear();
        _scanTimer?.Dispose();
        _scanTimer = null;
        AppLogger.Info("弹窗拦截服务已停止");
    }

    public void ApplySettings()
    {
        if (_settings.Current.PopupProtectionEnabled) Start();
        else Stop();
    }

    private void OnWinEvent(IntPtr hook, uint eventType, IntPtr hwnd, int idObject, int idChild,
        uint thread, uint time)
    {
        if (!_running || hwnd == IntPtr.Zero || idObject != NativeMethods.OBJID_WINDOW) return;
        QueueEvaluation(hwnd);
    }

    private void QueueEvaluation(IntPtr hwnd)
    {
        lock (_gate)
        {
            if (!_pending.Add(hwnd)) return;
        }
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(280).ConfigureAwait(false);
                if (_running) EvaluateWindow(hwnd);
            }
            finally
            {
                lock (_gate) _pending.Remove(hwnd);
            }
        });
    }

    private void ScanVisibleWindows()
    {
        if (!_running) return;
        try
        {
            NativeMethods.EnumWindows((hwnd, _) =>
            {
                if (_running && NativeMethods.IsWindowVisible(hwnd)) EvaluateWindow(hwnd);
                return true;
            }, IntPtr.Zero);
        }
        catch (Exception ex)
        {
            AppLogger.Warn("扫描窗口失败: " + ex.Message);
        }
    }

    public PopupWindowInfo? GetWindowInfo(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero || !NativeMethods.IsWindow(hwnd)) return null;
        NativeMethods.GetWindowThreadProcessId(hwnd, out var pid);
        if (pid == 0) return null;
        if (pid == Environment.ProcessId) return null;

        string processName = "";
        string processPath = "";
        bool isMainWindow = false;
        try
        {
            using var process = Process.GetProcessById((int)pid);
            processName = process.ProcessName + ".exe";
            try { processPath = process.MainModule?.FileName ?? ""; } catch { }
            isMainWindow = process.MainWindowHandle == hwnd;
        }
        catch { }

        var title = NativeMethods.GetWindowTitle(hwnd);
        var cls = NativeMethods.GetWindowClassName(hwnd);
        var bounds = NativeMethods.GetWindowBounds(hwnd);
        var exStyle = NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE);
        var owner = NativeMethods.GetWindow(hwnd, NativeMethods.GW_OWNER);
        return new PopupWindowInfo
        {
            Handle = hwnd,
            ProcessId = (int)pid,
            ProcessName = processName,
            ProcessPath = processPath,
            Title = title,
            ClassName = cls,
            HasOwner = owner != IntPtr.Zero,
            IsMainWindow = isMainWindow,
            IsVisible = NativeMethods.IsWindowVisible(hwnd),
            IsTopMost = (exStyle & NativeMethods.WS_EX_TOPMOST) != 0,
            IsToolWindow = (exStyle & NativeMethods.WS_EX_TOOLWINDOW) != 0,
            Width = bounds.Width,
            Height = bounds.Height
        };
    }

    public IReadOnlyList<PopupWindowInfo> EnumerateSelectableWindows()
    {
        var result = new List<PopupWindowInfo>();
        NativeMethods.EnumWindows((hwnd, _) =>
        {
            if (!NativeMethods.IsWindowVisible(hwnd)) return true;
            var info = GetWindowInfo(hwnd);
            if (info == null) return true;
            if (string.IsNullOrWhiteSpace(info.Title)) return true;
            if (IsShellWindow(info)) return true;
            if (info.Width < 40 || info.Height < 20) return true;
            result.Add(info);
            return true;
        }, IntPtr.Zero);
        return result.OrderByDescending(x => x.SeenAt).ToList();
    }

    private void EvaluateWindow(IntPtr hwnd)
    {
        try
        {
            if (!NativeMethods.IsWindowVisible(hwnd)) return;
            long now = Environment.TickCount64;
            lock (_gate)
            {
                if (_lastHandled.TryGetValue(hwnd, out var last) && now - last < 1500) return;
                _lastHandled[hwnd] = now;
                if (_lastHandled.Count > 256)
                {
                    foreach (var key in _lastHandled.Where(p => now - p.Value > 5000).Select(p => p.Key).ToList())
                        _lastHandled.Remove(key);
                }
            }
            var info = GetWindowInfo(hwnd);
            if (info == null || string.IsNullOrWhiteSpace(info.Title)) return;
            if (IsShellWindow(info) || IsProtectedProcess(info)) return;

            var settings = _settings.Current;
            if (!settings.PopupProtectionEnabled) return;
            if (settings.PopupAllowList.Any(p => string.Equals(p, info.ProcessName, StringComparison.OrdinalIgnoreCase))) return;

            var rule = settings.PopupRules.FirstOrDefault(r => r.Enabled && r.IsBlock && r.Matches(info));
            string? reason = rule?.Name;
            if (rule == null && settings.PopupSmartDetection && IsSuspiciousPopup(info))
                reason = "智能识别";

            if (reason == null) return;

            NativeMethods.PostMessage(hwnd, NativeMethods.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
            var record = new PopupBlockRecord
            {
                ProcessName = info.ProcessName,
                Title = info.Title,
                ClassName = info.ClassName,
                Reason = reason,
                Blocked = true
            };
            lock (_gate)
            {
                _records.Enqueue(record);
                while (_records.Count > 200) _records.Dequeue();
            }
            PopupBlocked?.Invoke(this, record);
            AppLogger.Info($"已拦截弹窗 [{info.ProcessName}] {info.Title} ({reason})");
        }
        catch (Exception ex)
        {
            AppLogger.Warn("处理弹窗失败: " + ex.Message);
        }
    }

    private static bool IsSuspiciousPopup(PopupWindowInfo info)
    {
        if (BrowserProcesses.Contains(info.ProcessName)) return false;
        if (info.Width > 1100 || info.Height > 900) return false;
        if (!SmartTitleKeywords.Any(k => info.Title.Contains(k, StringComparison.OrdinalIgnoreCase))) return false;
        // Small floating windows, topmost windows, owned dialogs or non-main windows are typical ad popup shapes.
        return info.IsTopMost || info.HasOwner || !info.IsMainWindow || info.IsToolWindow;
    }

    private static bool IsShellWindow(PopupWindowInfo info)
    {
        var cls = info.ClassName;
        if (cls is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or
            "NotifyIconOverflowWindow")
            return true;
        return info.ProcessName.Equals("explorer.exe", StringComparison.OrdinalIgnoreCase) &&
               (cls.Contains("Shell", StringComparison.OrdinalIgnoreCase) || cls is "Progman" or "WorkerW");
    }

    private static bool IsProtectedProcess(PopupWindowInfo info)
    {
        if (info.ProcessName.Equals("explorer.exe", StringComparison.OrdinalIgnoreCase)) return true;
        if (info.ProcessName.Equals("csrss.exe", StringComparison.OrdinalIgnoreCase) ||
            info.ProcessName.Equals("winlogon.exe", StringComparison.OrdinalIgnoreCase) ||
            info.ProcessName.Equals("dwm.exe", StringComparison.OrdinalIgnoreCase) ||
            info.ProcessName.Equals("System", StringComparison.OrdinalIgnoreCase) ||
            info.ProcessName.Equals("Registry", StringComparison.OrdinalIgnoreCase))
            return true;
        return false;
    }

    public void Dispose() => Stop();
}
