using System.Windows;
using System.Windows.Input;

namespace JingJie.App.Controls;

public static class UiBehaviors
{
    public static readonly DependencyProperty DoubleClickCommandProperty =
        DependencyProperty.RegisterAttached("DoubleClickCommand", typeof(ICommand), typeof(UiBehaviors),
            new PropertyMetadata(null, OnDoubleClickCommandChanged));

    public static ICommand? GetDoubleClickCommand(DependencyObject obj) => (ICommand?)obj.GetValue(DoubleClickCommandProperty);
    public static void SetDoubleClickCommand(DependencyObject obj, ICommand? value) => obj.SetValue(DoubleClickCommandProperty, value);

    private static void OnDoubleClickCommandChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not UIElement element) return;
        element.MouseLeftButtonDown -= OnMouseLeftButtonDown;
        if (e.NewValue is ICommand) element.MouseLeftButtonDown += OnMouseLeftButtonDown;
    }

    private static void OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount != 2 || sender is not DependencyObject d) return;
        var command = GetDoubleClickCommand(d);
        if (command?.CanExecute(null) == true) command.Execute(null);
    }
}
