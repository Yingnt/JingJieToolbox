using System.Diagnostics;
using System.Threading;
using System.Windows;
using JingJie.Core.Infrastructure;

namespace JingJie.App;

public partial class App : System.Windows.Application
{
    private Mutex? _singleInstanceMutex;
    private EventWaitHandle? _showEvent;
    private EventWaitHandle? _commandEvent;
    private RegisteredWaitHandle? _showWait;
    private RegisteredWaitHandle? _commandWait;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        if (e.Args.Length >= 1 && e.Args[0].Equals("--cleanup", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                new Core.Services.ContextMenuService().DisableIntegration();
                new Core.Services.AutoStartService().SetEnabled(false);
            }
            catch (Exception ex) { AppLogger.Warn("卸载清理失败: " + ex.Message); }
            Shutdown(0);
            return;
        }

        if (e.Args.Length >= 2 && e.Args[0].Equals("--elevated", StringComparison.OrdinalIgnoreCase))
        {
            var exitCode = Core.Services.ElevatedHelper.RunElevatedRequest(e.Args[1]);
            Shutdown(exitCode);
            return;
        }

        _singleInstanceMutex = new Mutex(true, @"Local\JingJieToolbox.SingleInstance", out var isFirst);
        if (!isFirst)
        {
            var forwarded = string.Join(" ", e.Args);
            if (!string.IsNullOrWhiteSpace(forwarded))
                Core.Services.SingleInstanceBridge.TrySendCommand(forwarded);
            else
                SignalExistingInstance();
            Shutdown(0);
            return;
        }

        _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\JingJieToolbox.ShowWindow");
        _showWait = ThreadPool.RegisterWaitForSingleObject(_showEvent, (_, _) =>
        {
            Dispatcher.Invoke(() =>
            {
                if (MainWindow is Views.MainWindow window) window.RestoreFromExternal();
            });
        }, null, Timeout.Infinite, false);

        _commandEvent = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\JingJieToolbox.Command");
        _commandWait = ThreadPool.RegisterWaitForSingleObject(_commandEvent, (_, _) =>
            Dispatcher.Invoke(HandleForwardedCommand), null, Timeout.Infinite, false);

        AppPaths.EnsureCreated();
        var window = new Views.MainWindow();
        MainWindow = window;

        // Autostart passes --background. Give the window an HWND (needed by the
        // tray, single-instance signalling and DWM calls) but never show it, so
        // logging in does not flash a window on screen.
        var startHidden = e.Args.Any(arg => arg.Equals("--background", StringComparison.OrdinalIgnoreCase))
            && window.DataContext is ViewModels.MainViewModel vm0 && vm0.StartMinimized;
        if (startHidden)
            new System.Windows.Interop.WindowInteropHelper(window).EnsureHandle();
        else
            window.Show();

        if (e.Args.Any(a => a.Equals("--shred", StringComparison.OrdinalIgnoreCase)) && e.Args.Length > 1)
        {
            var path = string.Join(" ", e.Args.Skip(1));
            if (window.DataContext is ViewModels.MainViewModel vm)
            {
                vm.ShredPath = path;
                vm.CurrentPage = "Shred";
            }
        }
        else if (e.Args.Any(a => a.Equals("--unlock", StringComparison.OrdinalIgnoreCase)) && e.Args.Length > 1)
        {
            var path = string.Join(" ", e.Args.Skip(1));
            if (window.DataContext is ViewModels.MainViewModel vm)
            {
                vm.UnlockPath = path;
                vm.CurrentPage = "Unlock";
                vm.UnlockCommand.Execute(null);
            }
        }
    }

    private void HandleForwardedCommand()
    {
        try
        {
            var path = Path.Combine(Path.GetTempPath(), "JingJieToolbox", "pending-command.txt");
            if (!File.Exists(path)) return;
            var command = File.ReadAllText(path).Trim();
            File.Delete(path);
            if (MainWindow is not Views.MainWindow window || window.DataContext is not ViewModels.MainViewModel vm) return;
            window.RestoreFromExternal();
            if (command.StartsWith("--shred ", StringComparison.OrdinalIgnoreCase))
            {
                vm.ShredPath = command["--shred ".Length..].Trim().Trim('"');
                vm.CurrentPage = "Shred";
            }
            else if (command.StartsWith("--unlock ", StringComparison.OrdinalIgnoreCase))
            {
                vm.UnlockPath = command["--unlock ".Length..].Trim().Trim('"');
                vm.CurrentPage = "Unlock";
                vm.UnlockCommand.Execute(null);
            }
        }
        catch (Exception ex)
        {
            AppLogger.Warn("处理转发命令失败: " + ex.Message);
        }
    }

    private static void SignalExistingInstance()
    {
        try
        {
            if (EventWaitHandle.TryOpenExisting(@"Local\JingJieToolbox.ShowWindow", out var handle))
            {
                using (handle) handle.Set();
            }
        }
        catch (Exception ex)
        {
            AppLogger.Warn("唤醒已有实例失败: " + ex.Message);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        (MainWindow?.DataContext as ViewModels.MainViewModel)?.Shutdown();
        _showWait?.Unregister(null);
        _commandWait?.Unregister(null);
        _showEvent?.Dispose();
        _commandEvent?.Dispose();
        _singleInstanceMutex?.Dispose();
        base.OnExit(e);
    }
}

