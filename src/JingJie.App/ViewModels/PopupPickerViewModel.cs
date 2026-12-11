using System.Collections.ObjectModel;
using System.Windows.Input;
using JingJie.Core.Models;

namespace JingJie.App.ViewModels;

public sealed class PopupPickerViewModel : ViewModelBase
{
    private string _filter = "";
    private PopupWindowInfo? _selected;

    public ObservableCollection<PopupWindowInfo> Windows { get; } = new();
    public string Filter { get => _filter; set { if (Set(ref _filter, value)) ApplyFilter(); } }
    public PopupWindowInfo? Selected { get => _selected; set => Set(ref _selected, value); }
    public string CountText { get; private set; } = "";

    private readonly List<PopupWindowInfo> _all = new();

    public void Load(IEnumerable<PopupWindowInfo> windows)
    {
        _all.Clear();
        _all.AddRange(windows.OrderByDescending(w => w.SeenAt));
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        Windows.Clear();
        var f = Filter.Trim();
        foreach (var w in _all)
        {
            if (f.Length > 0 &&
                !w.DisplayTitle.Contains(f, StringComparison.OrdinalIgnoreCase) &&
                !w.ProcessName.Contains(f, StringComparison.OrdinalIgnoreCase) &&
                !w.ClassName.Contains(f, StringComparison.OrdinalIgnoreCase))
                continue;
            Windows.Add(w);
        }
        CountText = $"共 {Windows.Count} 个窗口";
        OnPropertyChanged(nameof(CountText));
    }
}
