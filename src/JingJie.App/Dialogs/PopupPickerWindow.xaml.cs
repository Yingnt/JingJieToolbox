using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using JingJie.App.ViewModels;
using JingJie.Core.Models;
using JingJie.Core.Services;

namespace JingJie.App.Dialogs;

public partial class PopupPickerWindow : Window
{
    private readonly PopupProtectionService _popup;
    private readonly PopupPickerService _picker;
    private readonly PopupPickerViewModel _vm = new();

    private PickOverlayWindow? _overlay;
    private Window? _owner;
    private bool _ownerWasVisible;
    private DispatcherTimer? _escapeWatcher;
    private bool _picking;

    public PopupWindowInfo? SelectedWindow { get; private set; }

    public PopupPickerWindow(PopupProtectionService popup)
    {
        InitializeComponent();
        _popup = popup;
        _picker = new PopupPickerService(popup);
        DataContext = _vm;
        Loaded += (_, _) => RefreshWindows();
    }

    private void RefreshWindows()
    {
        _vm.Load(_popup.EnumerateSelectableWindows());
    }

    private void Refresh_Click(object sender, RoutedEventArgs e) => RefreshWindows();

    private void StartPick_Click(object sender, RoutedEventArgs e)
    {
        if (_picking) return;
        _picking = true;

        // Hide both the dialog and its owner: leaving the main window on screen
        // covers the very popups the user is trying to point at.
        _owner = Owner;
        _ownerWasVisible = _owner?.IsVisible == true;
        if (_owner != null) _owner.Hide();
        Hide();

        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(220) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            ShowOverlay();
            _picker.Start(info => Dispatcher.Invoke(() => FinishPick(info)));
            StartEscapeWatcher();
        };
        timer.Start();
    }

    private void ShowOverlay()
    {
        _overlay = new PickOverlayWindow();
        _overlay.CancelRequested += (_, _) => _picker.Cancel();
        _overlay.Show();
    }

    private void StartEscapeWatcher()
    {
        _escapeWatcher = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
        _escapeWatcher.Tick += (_, _) =>
        {
            if ((GetAsyncKeyState(VK_ESCAPE) & 0x8000) != 0) _picker.Cancel();
        };
        _escapeWatcher.Start();
    }

    private void StopEscapeWatcher()
    {
        _escapeWatcher?.Stop();
        _escapeWatcher = null;
    }

    private void FinishPick(PopupWindowInfo? info)
    {
        _picking = false;
        StopEscapeWatcher();

        _overlay?.Close();
        _overlay = null;

        if (_owner != null && _ownerWasVisible) _owner.Show();

        Show();
        Activate();

        // Cancelled (right click / Esc / the hint bar): just return to the dialog.
        if (info == null) return;

        SelectedWindow = info;
        Close();
    }

    private void List_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (_vm.Selected != null) UseSelected_Click(sender, e);
    }

    private void UseSelected_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.Selected == null)
        {
            MessageBox.Show(this, "请先在列表中选择一个窗口。", "净界工具箱", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        SelectedWindow = _vm.Selected;
        Close();
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed) DragMove();
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        _picker.Cancel();
        _overlay?.Close();
        _overlay = null;
        if (_owner != null && _ownerWasVisible) _owner.Show();
        Close();
    }

    protected override void OnClosed(EventArgs e)
    {
        StopEscapeWatcher();
        _picker.Dispose();
        _overlay?.Close();
        _overlay = null;
        // Closed by Alt+F4 or any path that skips Close_Click: the owner was hidden
        // for picking and would otherwise stay invisible behind a tray icon.
        if (_owner != null && _ownerWasVisible && !_owner.IsVisible) _owner.Show();
        base.OnClosed(e);
    }

    private const int VK_ESCAPE = 0x1B;

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);
}