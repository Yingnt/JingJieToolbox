using System.Windows;

namespace JingJie.App.Dialogs;

/// <summary>
/// The small always-on-top bar shown while a window is being picked, in the
/// same spirit as 火绒's picker hint. It is not owned by the (hidden) picker
/// dialog so it stays visible, and clicks on it are ignored by the picker.
/// </summary>
public partial class PickOverlayWindow : Window
{
    public event EventHandler? CancelRequested;

    public PickOverlayWindow()
    {
        InitializeComponent();
        Loaded += (_, _) => CenterNearTop();
    }

    private void CenterNearTop()
    {
        var workArea = SystemParameters.WorkArea;
        Left = workArea.Left + (workArea.Width - ActualWidth) / 2;
        Top = workArea.Top + 24;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => CancelRequested?.Invoke(this, EventArgs.Empty);
}