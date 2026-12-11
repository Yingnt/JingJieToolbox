using System.Runtime.InteropServices;
using JingJie.Core.Infrastructure;
using JingJie.Core.Models;
using JingJie.Core.Native;

namespace JingJie.Core.Services;

public sealed class PopupPickerService : IDisposable
{
    private readonly PopupProtectionService _popup;
    private readonly object _sync = new();
    private NativeMethods.LowLevelMouseProc? _mouseProc;
    private IntPtr _hook;
    private Action<PopupWindowInfo?>? _callback;
    private bool _active;

    public PopupPickerService(PopupProtectionService popup) => _popup = popup;

    public bool IsActive => _active;

    public void Start(Action<PopupWindowInfo?> callback)
    {
        lock (_sync)
        {
            if (_active) return;
            _callback = callback;
            _active = true;
            _mouseProc = HookCallback;
            _hook = NativeMethods.SetWindowsHookEx(NativeMethods.WH_MOUSE_LL, _mouseProc,
                NativeMethods.GetModuleHandle(null), 0);
            if (_hook == IntPtr.Zero)
            {
                _active = false;
                _callback = null;
            }
        }

        if (!_active)
        {
            AppLogger.Warn("窗口选取器启动失败，全局鼠标钩子不可用");
            callback(null);
            return;
        }
        AppLogger.Info("窗口选取器已启动");
    }

    public void Cancel()
    {
        if (!_active) return;
        Finish(null);
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode < 0 || !_active) return NativeMethods.CallNextHookEx(_hook, nCode, wParam, lParam);

        var msg = wParam.ToInt32();
        if (msg == NativeMethods.WM_RBUTTONDOWN)
        {
            Finish(null);
            return (IntPtr)1;
        }
        if (msg != NativeMethods.WM_LBUTTONDOWN) return NativeMethods.CallNextHookEx(_hook, nCode, wParam, lParam);

        var data = Marshal.PtrToStructure<NativeMethods.MSLLHOOKSTRUCT>(lParam);
        var target = RootWindowFromPoint(data.pt);

        // Clicks on our own hint bar or windows are not a selection. Let them
        // through so the hint bar's 取消 button keeps working, and stay active.
        if (IsOwnProcess(target)) return NativeMethods.CallNextHookEx(_hook, nCode, wParam, lParam);

        _ = Task.Run(async () =>
        {
            await Task.Delay(90).ConfigureAwait(false);
            var info = _popup.GetWindowInfo(target);
            if (info == null || IsShellSurface(target)) return; // ignore, keep picking
            Finish(info);
        });
        return (IntPtr)1;
    }

    private static IntPtr RootWindowFromPoint(NativeMethods.POINT point)
    {
        var hwnd = NativeMethods.WindowFromPoint(point);
        if (hwnd == IntPtr.Zero) return IntPtr.Zero;
        var root = NativeMethods.GetAncestor(hwnd, NativeMethods.GA_ROOT);
        return root == IntPtr.Zero ? hwnd : root;
    }

    private static bool IsOwnProcess(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return true;
        NativeMethods.GetWindowThreadProcessId(hwnd, out var pid);
        return pid == Environment.ProcessId;
    }

    private static bool IsShellSurface(IntPtr hwnd)
    {
        var className = NativeMethods.GetWindowClassName(hwnd);
        return className is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd"
            or "TaskListThumbnailWnd" or "Windows.UI.Core.CoreWindow" or "XamlExplorerHostIslandWindow";
    }

    private void Finish(PopupWindowInfo? info)
    {
        Action<PopupWindowInfo?>? callback;
        lock (_sync)
        {
            if (!_active) return;
            _active = false;
            if (_hook != IntPtr.Zero)
            {
                NativeMethods.UnhookWindowsHookEx(_hook);
                _hook = IntPtr.Zero;
            }
            callback = _callback;
            _callback = null;
        }

        AppLogger.Info("窗口选取器已结束");
        callback?.Invoke(info);
    }

    public void Dispose() => Cancel();
}