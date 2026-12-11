using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace JingJie.App.ViewModels;

public sealed class PageTitleConverter : IValueConverter
{
    public static readonly PageTitleConverter Instance = new();
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value?.ToString() switch
    {
        "Popup" => "防护 / 弹窗拦截",
        "PopupRules" => "防护 / 拦截规则",
        "Shred" => "文件工具 / 文件粉碎",
        "Unlock" => "文件工具 / 解除占用",
        "ContextMenu" => "系统 / 右键管理",
        "Settings" => "应用 / 设置",
        _ => "净界工具箱"
    };
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}

public sealed class ZeroToVisibilityConverter : IValueConverter
{
    public static readonly ZeroToVisibilityConverter Instance = new();
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var count = value is int i ? i : 0;
        return count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}

public sealed class EnabledTextConverter : IValueConverter
{
    public static readonly EnabledTextConverter Instance = new();
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is bool b && b ? "已启用" : "已停用";
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}
