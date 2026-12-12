using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shell;

namespace JingJie.App.Views;

public partial class MainWindow : Window
{
    private System.Windows.Forms.NotifyIcon? _tray;
    private System.Drawing.Icon? _trayIcon;
    private bool _reallyClosing;
    private System.Windows.Forms.ToolStripMenuItem? _protectItem;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = new ViewModels.MainViewModel();
        Services.ThemeManager.Apply((DataContext as ViewModels.MainViewModel)?.Theme ?? "Dark");
        if (DataContext is ViewModels.MainViewModel vm0)
        {
            vm0.ThemeChanged += (_, _) => Services.ThemeManager.Apply(vm0.Theme);
            vm0.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(vm0.PopupEnabled)) UpdateTrayState();
            };
        }
        InitializeTray();
        Loaded += OnLoaded;
        Closing += OnClosing;
        StateChanged += OnStateChanged;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        // Startup-hiding is decided in App.OnStartup before the window is ever
        // shown: hiding here is too late, WPF shows the window right after
        // Loaded and the user sees it flash on every boot.
        AnimateIn();
    }
    private void AnimateIn()
    {
        var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } };
        BeginAnimation(OpacityProperty, fade);
    }

    private void InitializeTray()
    {
        var enabled = (DataContext as ViewModels.MainViewModel)?.PopupEnabled == true;
        _trayIcon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!);
        _tray = new System.Windows.Forms.NotifyIcon
        {
            Text = enabled ? "净界工具箱 · 弹窗防护运行中" : "净界工具箱 · 弹窗防护已暂停",
            Icon = _trayIcon,
            Visible = true
        };
        _tray.DoubleClick += (_, _) => RestoreWindow();
        var menu = new System.Windows.Forms.ContextMenuStrip();
        menu.Items.Add("打开净界工具箱", null, (_, _) => RestoreWindow());
        menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
        _protectItem = new System.Windows.Forms.ToolStripMenuItem("弹窗防护") { Checked = enabled };
        _protectItem.Click += (_, _) => ToggleProtection();
        menu.Items.Add(_protectItem);
        menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
        menu.Items.Add("移除右键入口", null, (_, _) => RemoveContextMenuEntries());
        menu.Items.Add("退出", null, (_, _) => ExitApplication());
        _tray.ContextMenuStrip = menu;
    }

    /// <summary>
    /// One-click cleanup for portable users: drop the shell entries and the
    /// autostart value before the folder is moved or deleted.
    /// </summary>
    private void RemoveContextMenuEntries()
    {
        if (DataContext is not ViewModels.MainViewModel vm) return;
        vm.ShredMenuEnabled = false;
        vm.UnlockMenuEnabled = false;
        var stale = new Core.Services.ContextMenuService().CleanupStaleEntries();
        UpdateTrayState();
        MessageBox.Show(this, stale > 0
                ? "右键入口已移除，并清理了 " + stale + " 个失效项。"
                : "右键入口已移除。",
            "净界工具箱", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void ToggleProtection()
    {
        if (DataContext is not ViewModels.MainViewModel vm) return;
        vm.PopupEnabled = !vm.PopupEnabled;
        UpdateTrayState();
    }

    private void UpdateTrayState()
    {
        if (DataContext is not ViewModels.MainViewModel vm) return;
        if (_tray != null)
            _tray.Text = vm.PopupEnabled ? "净界工具箱 · 弹窗防护运行中" : "净界工具箱 · 弹窗防护已暂停";
        if (_protectItem != null) _protectItem.Checked = vm.PopupEnabled;
    }

    public void RestoreFromExternal() => RestoreWindow();

    private void RestoreWindow()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
        Topmost = true;
        Topmost = false;
        Focus();
    }

    private void ExitApplication()
    {
        _reallyClosing = true;
        if (DataContext is ViewModels.MainViewModel vm) vm.Shutdown();
        _tray?.Dispose();
        _tray = null;
        _trayIcon?.Dispose();
        _trayIcon = null;
        System.Windows.Application.Current.Shutdown();
    }

    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_reallyClosing) return;
        if (DataContext is ViewModels.MainViewModel vm && vm.CloseToTray)
        {
            e.Cancel = true;
            Hide();
            return;
        }
        if (DataContext is ViewModels.MainViewModel vm2) vm2.Shutdown();
        _tray?.Dispose();
        _tray = null;
        _trayIcon?.Dispose();
        _trayIcon = null;
        System.Windows.Application.Current.Shutdown();
    }

    private void OnStateChanged(object? sender, EventArgs e)
    {
        if (WindowState == WindowState.Minimized && DataContext is ViewModels.MainViewModel vm && vm.CloseToTray)
        {
            Hide();
        }
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2) { WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized; return; }
        if (e.LeftButton == MouseButtonState.Pressed) DragMove();
    }

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void Maximize_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void Window_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void Window_Drop(object sender, DragEventArgs e)
    {
        if (DataContext is not ViewModels.MainViewModel vm) return;
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] paths || paths.Length == 0) return;
        var joined = string.Join(";", paths);
        if (vm.CurrentPage == "Unlock")
        {
            vm.UnlockPath = joined;
            vm.UnlockCommand.Execute(null);
        }
        else
        {
            var existing = vm.ShredPath
                .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            vm.ShredPath = string.Join(";", existing.Concat(paths)
                .Distinct(StringComparer.OrdinalIgnoreCase));
            vm.CurrentPage = "Shred";
        }
    }
    private void UnlockSelected_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is ViewModels.MainViewModel vm) _ = vm.UnlockSelectedAsync();
    }
}











