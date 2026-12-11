using System.Collections.Concurrent;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Data;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using JingJie.Core.Models;

namespace JingJie.App.Converters;

/// <summary>
/// Draws the icon the shell would show for a context-menu item. The icon
/// location (and index) is resolved in the Core layer; this converter only
/// extracts it, converts the HICON to a frozen WPF bitmap and caches the result.
/// </summary>
public sealed class ContextMenuIconConverter : IValueConverter
{
    private const int IconSize = 32;
    private static readonly ConcurrentDictionary<string, BitmapSource?> Cache = new(StringComparer.OrdinalIgnoreCase);

    public object? Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not ContextMenuItemInfo item) return null;
        if (string.IsNullOrWhiteSpace(item.IconPath)) return null;

        var key = $"{item.IconPath}|{item.IconIndex}";
        if (Cache.TryGetValue(key, out var cached)) return cached;

        var bitmap = Load(item.IconPath!, item.IconIndex);
        Cache[key] = bitmap;
        return bitmap;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;

    private static BitmapSource? Load(string path, int index)
    {
        try
        {
            if (!File.Exists(path)) return null;

            var handles = new IntPtr[1];
            var identifiers = new uint[1];
            var count = PrivateExtractIcons(path, index, IconSize, IconSize, handles, identifiers, 1, 0);
            if (count == 0 || handles[0] == IntPtr.Zero) return null;

            try
            {
                var bitmap = Imaging.CreateBitmapSourceFromHIcon(
                    handles[0], Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                bitmap.Freeze();
                return bitmap;
            }
            finally
            {
                DestroyIcon(handles[0]);
            }
        }
        catch
        {
            return null;
        }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint PrivateExtractIcons(string szFileName, int nIconIndex, int cxIcon, int cyIcon,
        IntPtr[] phicon, uint[] piconid, uint nIcons, uint flags);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);
}