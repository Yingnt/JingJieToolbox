using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Input;
using JingJie.Core.Infrastructure;
using JingJie.Core.Models;
using JingJie.Core.Services;

namespace JingJie.App.ViewModels;

public sealed class MainViewModel : ViewModelBase
{
    private readonly SettingsService _settings;
    private readonly PopupProtectionService _popup;
    private readonly ContextMenuService _contextMenu;
    private readonly RestartManagerService _restartManager;
    private readonly ShredderService _shredder;
    private readonly AutoStartService _autoStart;

    private string _currentPage = "Popup";
    private string _statusText = "就绪";
    private string _selectedScene = "文件和文件夹";
    private bool _popupEnabled;
    private bool _popupSmart;
    private bool _startWithWindows;
    private bool _startMinimized;
    private bool _closeToTray;
    private bool _shredMenuEnabled = true;
    private bool _unlockMenuEnabled = true;
    private bool _autoUnlock;
    private bool _notifications;
    private string _theme = "Dark";
    private string _newRuleName = "";
    private string _newRuleProcess = "";
    private string _newRuleTitle = "";
    private string _newRuleClass = "";
    private bool _newRuleExact;
    private Guid _editingRuleId = Guid.Empty;
    private int _shredPasses = 1;
    private PopupRule? _selectedRule;
    private PopupBlockRecord? _selectedRecord;
    private ContextMenuItemInfo? _selectedContextItem;
    private Dialogs.PopupPickerWindow? _pickerWindow;
    private PopupWindowInfo? _pendingPick;
    private string _pickRuleName = "";
    private bool _pickUseProcess = true;
    private bool _pickUseTitle = true;
    private bool _pickUseClass;
    private string _shredPath = "";
    private string _unlockPath = "";
    private double _shredProgress;
    private string _shredStage = "等待选择文件";
    private string _shredDetail = "";
    private bool _shredRunning;
    private bool _unlockRunning;
    private string _unlockSummary = "";
    private int _mergedCount;
    private int _desktopCount;
    private bool _isLightTheme;
    private int _blockedToday;

    public MainViewModel()
    {
        _settings = new SettingsService();
        _popup = new PopupProtectionService(_settings);
        _contextMenu = new ContextMenuService();
        _restartManager = new RestartManagerService();
        _shredder = new ShredderService();
        _autoStart = new AutoStartService();

        _popup.PopupBlocked += (_, record) =>
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                Records.Insert(0, record);
                while (Records.Count > 200) Records.RemoveAt(Records.Count - 1);

                _settings.Current.PopupBlockRecords.Insert(0, record);
                while (_settings.Current.PopupBlockRecords.Count > 200)
                    _settings.Current.PopupBlockRecords.RemoveAt(_settings.Current.PopupBlockRecords.Count - 1);

                BlockedToday = Records.Count(r => r.Time.Date == DateTime.Today);
                if (Notifications) StatusText = $"已拦截：{record.ProcessName}";
                _ = _settings.SaveAsync();
            });
        };

        LoadSettingsToUi();
        foreach (var record in _settings.Current.PopupBlockRecords.Take(200))
            Records.Add(record);
        BlockedToday = Records.Count(r => r.Time.Date == DateTime.Today);

        _popup.ApplySettings();
        _contextMenu.EnsureIntegration(_settings.Current.ShredContextMenuEnabled, _settings.Current.UnlockContextMenuEnabled);
        _autoStart.EnsurePathUpToDate();
        RefreshContextMenu();
        StatusText = _popup.IsRunning ? "防护运行中" : "防护未开启";
        if (!File.Exists(AppPaths.SettingsFile)) _ = _settings.SaveAsync();

        NavigateCommand = new RelayCommand<string>(page =>
        {
            if (string.IsNullOrWhiteSpace(page)) return;
            CurrentPage = page;
            StatusText = page switch
            {
                "Popup" => _popup.IsRunning ? "防护运行中" : "防护未开启",
                "PopupRules" => $"共 {Rules.Count} 条拦截规则",
                "Shred" => ShredStage,
                "Unlock" => string.IsNullOrWhiteSpace(UnlockSummary) ? "选择目标后查询占用" : UnlockSummary,
                "ContextMenu" => ContextSummary,
                "Settings" => "设置",
                _ => "就绪"
            };
        });
        ToggleThemeCommand = new RelayCommand(ToggleTheme);
        BrowseShredCommand = new RelayCommand(BrowseShred);
        BrowseShredFolderCommand = new RelayCommand(BrowseShredFolder);
        BrowseUnlockCommand = new RelayCommand(BrowseUnlock);
        BrowseUnlockFolderCommand = new RelayCommand(BrowseUnlockFolder);
        ShredCommand = new AsyncRelayCommand(ShredAsync, () => !ShredRunning);
        UnlockCommand = new AsyncRelayCommand(UnlockAsync, () => !UnlockRunning);
        AddRuleCommand = new RelayCommand(AddRule);
        DeleteRuleCommand = new RelayCommand(DeleteRule, () => SelectedRule != null);
        EditRuleCommand = new RelayCommand(EditRule, () => SelectedRule != null);
        ToggleRuleCommand = new RelayCommand(ToggleRule, () => SelectedRule != null);
        CaptureRuleCommand = new RelayCommand<string>(CaptureRuleFromWindow);
        PickWindowCommand = new RelayCommand(PickWindow);
        AddPickedRuleCommand = new RelayCommand(AddPickedRule);
        CancelPickedRuleCommand = new RelayCommand(CancelPickedRule);
        RefreshContextCommand = new RelayCommand(RefreshContextMenu);
        ToggleContextItemCommand = new AsyncRelayCommand(
            ToggleContextItemAsync,
            parameter => parameter is ContextMenuItemInfo || SelectedContextItem != null);
        ClearRecordsCommand = new RelayCommand(ClearRecords);
        SaveSettingsCommand = new AsyncRelayCommand(SaveSettingsAsync);
        AllowProcessCommand = new RelayCommand(AllowSelectedProcess, () => SelectedRecord != null);
        AddRuleFromRecordCommand = new RelayCommand(AddRuleFromRecord, () => SelectedRecord != null);
        RemoveAllowProcessCommand = new RelayCommand(RemoveAllowSelectedProcess, () => SelectedRecord != null);
        ShredRecordCommand = new RelayCommand<string>(path => { ShredPath = path ?? ""; CurrentPage = "Shred"; });
        UnlockRecordCommand = new RelayCommand<string>(path => { UnlockPath = path ?? ""; CurrentPage = "Unlock"; });
    }

    public ObservableCollection<PopupBlockRecord> Records { get; } = new();
    public ObservableCollection<PopupRule> Rules { get; } = new();
    public ObservableCollection<ContextMenuItemInfo> ContextItems { get; } = new();
    public ObservableCollection<LockingProcessInfo> LockingProcesses { get; } = new();
    public ObservableCollection<string> AllowList { get; } = new();

    public ICommand NavigateCommand { get; }
    public ICommand ToggleThemeCommand { get; }
    public ICommand BrowseShredCommand { get; }
    public ICommand BrowseShredFolderCommand { get; }
    public ICommand BrowseUnlockCommand { get; }
    public ICommand BrowseUnlockFolderCommand { get; }
    public ICommand ShredCommand { get; }
    public ICommand UnlockCommand { get; }
    public ICommand AddRuleCommand { get; }
    public ICommand DeleteRuleCommand { get; }
    public ICommand EditRuleCommand { get; }
    public ICommand ToggleRuleCommand { get; }
    public ICommand CaptureRuleCommand { get; }
    public ICommand PickWindowCommand { get; }
    public ICommand AddPickedRuleCommand { get; }
    public ICommand CancelPickedRuleCommand { get; }
    public ICommand RefreshContextCommand { get; }
    public ICommand ToggleContextItemCommand { get; }
    public ICommand ClearRecordsCommand { get; }
    public ICommand SaveSettingsCommand { get; }
    public ICommand AllowProcessCommand { get; }
    public ICommand AddRuleFromRecordCommand { get; }
    public ICommand RemoveAllowProcessCommand { get; }
    public ICommand ShredRecordCommand { get; }
    public ICommand UnlockRecordCommand { get; }

    public string CurrentPage { get => _currentPage; set => Set(ref _currentPage, value); }
    public string StatusText { get => _statusText; set => Set(ref _statusText, value); }

    public string SelectedScene
    {
        get => _selectedScene;
        set
        {
            if (!Set(ref _selectedScene, value)) return;
            OnPropertyChanged(nameof(IsMergedSceneSelected));
            OnPropertyChanged(nameof(IsDesktopSceneSelected));
            RefreshContextMenu();
        }
    }

    public bool IsMergedSceneSelected
    {
        get => SelectedScene == "文件和文件夹";
        set { if (value && SelectedScene != "文件和文件夹") SelectedScene = "文件和文件夹"; }
    }

    public bool IsDesktopSceneSelected
    {
        get => SelectedScene == "桌面";
        set { if (value && SelectedScene != "桌面") SelectedScene = "桌面"; }
    }

    public int MergedCount
    {
        get => _mergedCount;
        private set { if (Set(ref _mergedCount, value)) OnPropertyChanged(nameof(MergedSceneText)); }
    }

    public int DesktopCount
    {
        get => _desktopCount;
        private set { if (Set(ref _desktopCount, value)) OnPropertyChanged(nameof(DesktopSceneText)); }
    }

    public string MergedSceneText => $"文件和文件夹 ({MergedCount})";
    public string DesktopSceneText => $"桌面 ({DesktopCount})";
    public string ContextSummary => $"{ContextItems.Count} 个菜单项 · {ContextItems.Count(x => x.IsVisible)} 项显示";
    public string DataDirectoryText => AppPaths.IsPortable ? "程序目录\\data" : "%LOCALAPPDATA%\\JingJieToolbox";    public bool PopupEnabled
    {
        get => _popupEnabled;
        set
        {
            if (!Set(ref _popupEnabled, value)) return;
            _settings.Current.PopupProtectionEnabled = value;
            _popup.ApplySettings();
            StatusText = value ? "防护运行中" : "防护已暂停";
            _ = _settings.SaveAsync();
        }
    }

    public bool PopupSmart
    {
        get => _popupSmart;
        set { if (Set(ref _popupSmart, value)) { _settings.Current.PopupSmartDetection = value; _ = _settings.SaveAsync(); } }
    }

    public bool StartWithWindows
    {
        get => _startWithWindows;
        set
        {
            if (!Set(ref _startWithWindows, value)) return;
            _settings.Current.StartWithWindows = value;
            try { _autoStart.SetEnabled(value); }
            catch (Exception ex) { AppLogger.Warn("设置开机启动失败: " + ex.Message); }
            _ = _settings.SaveAsync();
        }
    }

    public bool StartMinimized
    {
        get => _startMinimized;
        set { if (Set(ref _startMinimized, value)) { _settings.Current.StartMinimized = value; _ = _settings.SaveAsync(); } }
    }

    public bool CloseToTray
    {
        get => _closeToTray;
        set { if (Set(ref _closeToTray, value)) { _settings.Current.CloseToTray = value; _ = _settings.SaveAsync(); } }
    }

    public bool Notifications
    {
        get => _notifications;
        set { if (Set(ref _notifications, value)) { _settings.Current.ShowNotifications = value; _ = _settings.SaveAsync(); } }
    }

    public bool AutoUnlock
    {
        get => _autoUnlock;
        set { if (Set(ref _autoUnlock, value)) { _settings.Current.AutoUnlockBeforeShred = value; _ = _settings.SaveAsync(); } }
    }

    public bool ShredMenuEnabled
    {
        get => _shredMenuEnabled;
        set
        {
            if (!Set(ref _shredMenuEnabled, value)) return;
            _settings.Current.ShredContextMenuEnabled = value;
            _settings.Current.ContextMenuIntegrationEnabled = _shredMenuEnabled || _unlockMenuEnabled;
            _ = _settings.SaveAsync();
            _ = ApplyIntegrationAsync();
        }
    }

    public bool UnlockMenuEnabled
    {
        get => _unlockMenuEnabled;
        set
        {
            if (!Set(ref _unlockMenuEnabled, value)) return;
            _settings.Current.UnlockContextMenuEnabled = value;
            _settings.Current.ContextMenuIntegrationEnabled = _shredMenuEnabled || _unlockMenuEnabled;
            _ = _settings.SaveAsync();
            _ = ApplyIntegrationAsync();
        }
    }

    public string Theme
    {
        get => _theme;
        set
        {
            if (Set(ref _theme, value))
            {
                _settings.Current.Theme = value;
                _ = _settings.SaveAsync();
                ThemeChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    public event EventHandler? ThemeChanged;
    public bool IsLightTheme { get => _isLightTheme; set => Set(ref _isLightTheme, value); }
    public int BlockedToday { get => _blockedToday; set => Set(ref _blockedToday, value); }

    public string NewRuleName { get => _newRuleName; set => Set(ref _newRuleName, value); }
    public string NewRuleProcess { get => _newRuleProcess; set => Set(ref _newRuleProcess, value); }
    public string NewRuleTitle { get => _newRuleTitle; set => Set(ref _newRuleTitle, value); }
    public string NewRuleClass { get => _newRuleClass; set => Set(ref _newRuleClass, value); }
    public bool NewRuleExact { get => _newRuleExact; set => Set(ref _newRuleExact, value); }

    public IReadOnlyList<int> ShredPassOptions { get; } = new[] { 1, 3, 7 };
    public int ShredPasses { get => _shredPasses; set { if (Set(ref _shredPasses, value)) { _settings.Current.ShredPasses = value; _ = _settings.SaveAsync(); } } }

    public PopupRule? SelectedRule
    {
        get => _selectedRule;
        set
        {
            Set(ref _selectedRule, value);
            (DeleteRuleCommand as RelayCommand)?.RaiseCanExecuteChanged();
            (ToggleRuleCommand as RelayCommand)?.RaiseCanExecuteChanged();
            (EditRuleCommand as RelayCommand)?.RaiseCanExecuteChanged();
        }
    }

    public PopupBlockRecord? SelectedRecord
    {
        get => _selectedRecord;
        set
        {
            Set(ref _selectedRecord, value);
            (AllowProcessCommand as RelayCommand)?.RaiseCanExecuteChanged();
            (AddRuleFromRecordCommand as RelayCommand)?.RaiseCanExecuteChanged();
            (RemoveAllowProcessCommand as RelayCommand)?.RaiseCanExecuteChanged();
        }
    }

    public ContextMenuItemInfo? SelectedContextItem
    {
        get => _selectedContextItem;
        set
        {
            Set(ref _selectedContextItem, value);
            (ToggleContextItemCommand as AsyncRelayCommand)?.RaiseCanExecuteChanged();
        }
    }

    /// <summary>The window picked from the screen, kept on the popup page so the
    /// user can confirm which conditions to match before the rule is created.</summary>
    public PopupWindowInfo? PendingPick
    {
        get => _pendingPick;
        set
        {
            if (Set(ref _pendingPick, value)) OnPropertyChanged(nameof(HasPendingPick));
        }
    }

    public bool HasPendingPick => _pendingPick != null;
    public string PickRuleName { get => _pickRuleName; set => Set(ref _pickRuleName, value); }
    public bool PickUseProcess { get => _pickUseProcess; set => Set(ref _pickUseProcess, value); }
    public bool PickUseTitle { get => _pickUseTitle; set => Set(ref _pickUseTitle, value); }
    public bool PickUseClass { get => _pickUseClass; set => Set(ref _pickUseClass, value); }

    public string ShredPath
    {
        get => _shredPath;
        set
        {
            if (!Set(ref _shredPath, value)) return;
            OnPropertyChanged(nameof(ShredTargetSummary));
            if (!ShredRunning && !string.IsNullOrWhiteSpace(value))
            {
                ShredStage = "已选择目标";
                ShredDetail = "确认后开始粉碎";
            }
        }
    }

    public string ShredTargetSummary
    {
        get
        {
            var count = ParsePaths(ShredPath).Count;
            return count == 0 ? "未选择目标" : $"{count} 个目标 · 文件与文件夹均可";
        }
    }

    public string UnlockPath { get => _unlockPath; set => Set(ref _unlockPath, value); }
    public double ShredProgress { get => _shredProgress; set => Set(ref _shredProgress, value); }
    public string ShredStage { get => _shredStage; set => Set(ref _shredStage, value); }
    public string ShredDetail { get => _shredDetail; set => Set(ref _shredDetail, value); }

    public bool ShredRunning
    {
        get => _shredRunning;
        set { if (Set(ref _shredRunning, value)) (ShredCommand as AsyncRelayCommand)?.RaiseCanExecuteChanged(); }
    }

    public bool UnlockRunning
    {
        get => _unlockRunning;
        set { if (Set(ref _unlockRunning, value)) (UnlockCommand as AsyncRelayCommand)?.RaiseCanExecuteChanged(); }
    }

    public string UnlockSummary { get => _unlockSummary; set => Set(ref _unlockSummary, value); }
    public PopupProtectionService PopupService => _popup;
    public SettingsService SettingsService => _settings;

    private void LoadSettingsToUi()
    {
        var s = _settings.Current;
        _popupEnabled = s.PopupProtectionEnabled;
        _popupSmart = s.PopupSmartDetection;
        if (s.StartWithWindows)
        {
            try { _autoStart.SetEnabled(true); } catch { }
            _startWithWindows = true;
        }
        else _startWithWindows = _autoStart.IsEnabled();
        _startMinimized = s.StartMinimized;
        _closeToTray = s.CloseToTray;
        _notifications = s.ShowNotifications;
        _autoUnlock = s.AutoUnlockBeforeShred;
        _shredPasses = s.ShredPasses;
        _shredMenuEnabled = s.ShredContextMenuEnabled;
        _unlockMenuEnabled = s.UnlockContextMenuEnabled;
        _theme = s.Theme;
        _isLightTheme = string.Equals(s.Theme, "Light", StringComparison.OrdinalIgnoreCase);
        foreach (var rule in s.PopupRules) Rules.Add(rule);
        foreach (var allow in s.PopupAllowList) AllowList.Add(allow);
    }

    private void ToggleTheme()
    {
        Theme = IsLightTheme ? "Dark" : "Light";
        IsLightTheme = !IsLightTheme;
        StatusText = IsLightTheme ? "已切换浅色模式" : "已切换深色模式";
    }

    private void BrowseShred()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            CheckFileExists = true,
            Multiselect = true,
            Title = "选择要粉碎的文件"
        };
        if (dialog.ShowDialog() == true) ShredPath = string.Join(";", dialog.FileNames);
    }

    private void BrowseShredFolder()
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog
        {
            Multiselect = true,
            Title = "选择要粉碎的文件夹"
        };
        if (dialog.ShowDialog() == true) ShredPath = string.Join(";", dialog.FolderNames);
    }

    private void BrowseUnlock()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog { CheckFileExists = true, Title = "选择被占用的文件" };
        if (dialog.ShowDialog() == true) UnlockPath = dialog.FileName;
    }

    private void BrowseUnlockFolder()
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog { Title = "选择被占用的文件夹" };
        if (dialog.ShowDialog() == true) UnlockPath = dialog.FolderName;
    }
    private async Task ShredAsync()
    {
        var paths = ParsePaths(ShredPath);
        if (paths.Count == 0) { ShredStage = "请先选择文件或文件夹"; return; }

        var unsafePath = paths.FirstOrDefault(IsUnsafeTarget);
        if (unsafePath != null)
        {
            ShredStage = "为安全起见，不能直接粉碎磁盘根目录";
            ShredDetail = unsafePath;
            return;
        }

        if (!ConfirmShred(paths))
        {
            ShredStage = "已取消";
            ShredDetail = "未对任何文件执行覆写";
            return;
        }

        ShredRunning = true;
        ShredProgress = 0;
        ShredStage = "正在准备";
        ShredDetail = "";

        try
        {
            if (AutoUnlock)
            {
                try
                {
                    ShredStage = "正在检查文件占用";
                    var lockers = await Task.Run(() => _restartManager.FindLockingProcesses(paths));
                    if (lockers.Count > 0)
                    {
                        var names = string.Join("、", lockers.Select(p => p.Name).Distinct().Take(8));
                        if (!ShowQuestion(
                                $"检测到 {lockers.Count} 个进程正在占用目标：\n{names}\n\n需要先关闭这些程序才能继续粉碎。是否现在解除占用？",
                                "确认解除占用"))
                        {
                            ShredStage = "已取消";
                            ShredDetail = "目标仍被占用，未执行粉碎";
                            return;
                        }

                        ShredStage = $"正在解除 {lockers.Count} 个占用进程";
                        var pids = lockers.Where(p => !p.IsCritical && !p.IsSystem).Select(p => p.ProcessId).ToList();
                        await Task.Run(() => _restartManager.TerminateProcesses(pids));
                    }
                }
                catch (Exception ex)
                {
                    AppLogger.Warn("粉碎前解除占用失败: " + ex.Message);
                }
            }

            var progress = new Progress<ShredProgress>(p =>
            {
                ShredProgress = p.Percent;
                ShredStage = p.Stage;
                ShredDetail = p.TotalFiles > 0
                    ? $"{p.ProcessedFiles}/{p.TotalFiles} 个文件 · {FormatBytes(p.ProcessedBytes)} / {FormatBytes(p.TotalBytes)}"
                    : "";
            });

            var options = new ShredOptions { Passes = ShredPasses, AutoUnlock = AutoUnlock };
            var result = await _shredder.ShredAsync(paths, options, progress);

            if (!result.Success && !ElevatedHelper.IsElevated())
            {
                ShredStage = "权限不足，正在以管理员身份重试";
                var elevated = new ElevatedRequest
                {
                    Operation = "shred",
                    Paths = paths.ToList(),
                    Passes = ShredPasses,
                    AutoUnlock = AutoUnlock
                };

                if (ElevatedHelper.RunElevated(elevated, out var elevatedError))
                {
                    result = new ShredResult
                    {
                        Path = string.Join("; ", paths),
                        Success = true
                    };
                    ShredDetail = "已通过管理员权限完成";
                }
                else if (!string.IsNullOrWhiteSpace(elevatedError))
                {
                    result = new ShredResult
                    {
                        Path = string.Join("; ", paths),
                        Success = false,
                        Error = elevatedError
                    };
                }
            }

            if (result.Success)
            {
                ShredProgress = 100;
                ShredStage = "粉碎完成";
                if (result.ProcessedFiles > 0)
                    ShredDetail = $"{result.ProcessedFiles} 个文件 · {FormatBytes(result.ProcessedBytes)}";
                else if (string.IsNullOrWhiteSpace(ShredDetail))
                    ShredDetail = "目标已处理";
                StatusText = "文件已安全粉碎";
            }
            else
            {
                ShredStage = "粉碎失败";
                ShredDetail = result.Error ?? "未知错误";
                StatusText = "粉碎失败：" + result.Error;
            }
        }
        catch (Exception ex)
        {
            ShredStage = "粉碎失败";
            ShredDetail = ex.Message;
            StatusText = "粉碎失败：" + ex.Message;
            AppLogger.Error("粉碎失败", ex);
        }
        finally
        {
            ShredRunning = false;
        }
    }

    private async Task UnlockAsync()
    {
        var paths = ParsePaths(UnlockPath);
        if (paths.Count == 0) { UnlockSummary = "请先选择文件或文件夹"; return; }

        UnlockRunning = true;
        LockingProcesses.Clear();
        UnlockSummary = "正在查询占用进程…";
        try
        {
            var lockers = await Task.Run(() => _restartManager.FindLockingProcesses(paths));
            foreach (var item in lockers) LockingProcesses.Add(item);
            UnlockSummary = lockers.Count == 0 ? "没有发现占用此目标的程序" : $"发现 {lockers.Count} 个占用程序";
            StatusText = UnlockSummary;
        }
        catch (Exception ex)
        {
            UnlockSummary = "查询失败：" + ex.Message;
            StatusText = UnlockSummary;
        }
        finally
        {
            UnlockRunning = false;
        }
    }

    public async Task UnlockSelectedAsync()
    {
        var targets = LockingProcesses.Where(p => !p.IsSystem).ToList();
        var pids = targets.Select(p => p.ProcessId).ToList();
        if (pids.Count == 0) { UnlockSummary = "没有可结束的普通占用程序"; return; }

        var names = string.Join("、", targets.Select(p => p.Name).Distinct().Take(8));
        if (!ShowQuestion(
                $"将先请求正常关闭，再结束以下 {pids.Count} 个程序：\n{names}\n\n未保存的编辑内容可能丢失，是否继续？",
                "确认解除占用"))
        {
            UnlockSummary = "已取消解除占用";
            return;
        }

        UnlockRunning = true;
        try
        {
            var messages = await Task.Run(() => _restartManager.TerminateProcesses(pids));
            var accessDenied = messages.Any(IsAccessDeniedMessage);
            if (accessDenied && !ElevatedHelper.IsElevated())
            {
                var request = new ElevatedRequest
                {
                    Operation = "unlock",
                    Pids = pids,
                    Paths = ParsePaths(UnlockPath).ToList()
                };
                var elevated = ElevatedHelper.RunElevated(request, out var error);
                messages = messages.Concat(new[]
                {
                    elevated ? "已通过管理员权限重试结束进程" : "管理员重试失败：" + (error ?? "未知错误")
                }).ToList();
            }

            UnlockSummary = string.Join("；", messages);
            StatusText = "解除占用操作已执行";
            await UnlockAsync();
        }
        catch (Exception ex)
        {
            UnlockSummary = "解除失败：" + ex.Message;
            StatusText = UnlockSummary;
        }
        finally
        {
            UnlockRunning = false;
        }
    }
    private void AddRule()
    {
        if (string.IsNullOrWhiteSpace(NewRuleName) &&
            string.IsNullOrWhiteSpace(NewRuleProcess) &&
            string.IsNullOrWhiteSpace(NewRuleTitle))
        {
            StatusText = "请至少填写规则名称、程序名或标题";
            return;
        }

        var isEditing = _editingRuleId != Guid.Empty;
        var rule = isEditing ? Rules.FirstOrDefault(r => r.Id == _editingRuleId) : null;
        if (rule == null)
        {
            rule = new PopupRule();
            Rules.Add(rule);
            _settings.Current.PopupRules.Add(rule);
        }

        rule.Name = string.IsNullOrWhiteSpace(NewRuleName) ? "自定义规则" : NewRuleName.Trim();
        rule.ProcessName = string.IsNullOrWhiteSpace(NewRuleProcess) ? null : NewRuleProcess.Trim();
        rule.TitleContains = string.IsNullOrWhiteSpace(NewRuleTitle) ? null : NewRuleTitle.Trim();
        rule.ClassName = string.IsNullOrWhiteSpace(NewRuleClass) ? null : NewRuleClass.Trim();
        rule.MatchTitleExactly = NewRuleExact;

        if (isEditing)
        {
            var index = Rules.IndexOf(rule);
            if (index >= 0)
            {
                Rules.RemoveAt(index);
                Rules.Insert(index, rule);
            }
        }

        NewRuleName = "";
        NewRuleProcess = "";
        NewRuleTitle = "";
        NewRuleClass = "";
        NewRuleExact = false;
        _editingRuleId = Guid.Empty;
        _ = _settings.SaveAsync();
        StatusText = isEditing ? "拦截规则已更新" : "已添加拦截规则";
    }

    private void DeleteRule()
    {
        if (SelectedRule == null) return;
        _settings.Current.PopupRules.RemoveAll(r => r.Id == SelectedRule.Id);
        Rules.Remove(SelectedRule);
        SelectedRule = null;
        _editingRuleId = Guid.Empty;
        _ = _settings.SaveAsync();
        StatusText = "规则已删除";
    }

    private void ToggleRule()
    {
        if (SelectedRule == null) return;
        SelectedRule.Enabled = !SelectedRule.Enabled;
        OnPropertyChanged(nameof(SelectedRule));
        _ = _settings.SaveAsync();
        StatusText = SelectedRule.Enabled ? "规则已启用" : "规则已停用";
    }

    private void EditRule()
    {
        if (SelectedRule == null) return;
        _editingRuleId = SelectedRule.Id;
        NewRuleName = SelectedRule.Name;
        NewRuleProcess = SelectedRule.ProcessName ?? "";
        NewRuleTitle = SelectedRule.TitleContains ?? "";
        NewRuleClass = SelectedRule.ClassName ?? "";
        NewRuleExact = SelectedRule.MatchTitleExactly;
        CurrentPage = "PopupRules";
        StatusText = "已载入规则，修改后点击添加保存";
    }

    private void PickWindow()
    {
        // Shown non-modally: the picker hides the dialog (and this window) while
        // the user targets a popup, and hiding a ShowDialog window would end the
        // modal loop before anything is picked.
        if (_pickerWindow != null)
        {
            _pickerWindow.Activate();
            return;
        }

        var owner = Application.Current.MainWindow;
        var dialog = new Dialogs.PopupPickerWindow(_popup) { Owner = owner };
        _pickerWindow = dialog;
        dialog.Closed += (_, _) =>
        {
            _pickerWindow = null;
            var w = dialog.SelectedWindow;
            if (w == null) return;
            BeginPickConfirmation(w);
        };
        dialog.Show();
    }

    private void BeginPickConfirmation(PopupWindowInfo window)
    {
        PendingPick = window;
        PickRuleName = window.ProcessName + " 弹窗";
        PickUseProcess = !string.IsNullOrWhiteSpace(window.ProcessName);
        PickUseTitle = !string.IsNullOrWhiteSpace(window.Title);
        PickUseClass = false;
        CurrentPage = "Popup";
        StatusText = "已选取窗口，请在下方确认拦截条件";
    }

    private void AddPickedRule()
    {
        var window = PendingPick;
        if (window == null) return;
        if (!PickUseProcess && !PickUseTitle && !PickUseClass)
        {
            StatusText = "请至少选择一个匹配条件";
            return;
        }

        var rule = new PopupRule
        {
            Name = string.IsNullOrWhiteSpace(PickRuleName) ? window.ProcessName + " 弹窗" : PickRuleName.Trim(),
            ProcessName = PickUseProcess && !string.IsNullOrWhiteSpace(window.ProcessName) ? window.ProcessName : null,
            TitleContains = PickUseTitle && !string.IsNullOrWhiteSpace(window.Title) ? window.Title : null,
            ClassName = PickUseClass && !string.IsNullOrWhiteSpace(window.ClassName) ? window.ClassName : null,
            MatchTitleExactly = false
        };

        Rules.Add(rule);
        _settings.Current.PopupRules.Add(rule);
        _ = _settings.SaveAsync();
        PendingPick = null;
        StatusText = "已添加拦截规则";
    }

    private void CancelPickedRule()
    {
        if (PendingPick == null) return;
        PendingPick = null;
        StatusText = "已取消添加规则";
    }

    private void CaptureRuleFromWindow(string? process)
    {
        if (string.IsNullOrWhiteSpace(process)) return;
        NewRuleProcess = process;
        NewRuleName = process + " 弹窗";
        StatusText = "已从弹窗选取进程，可继续补充标题条件";
        CurrentPage = "PopupRules";
    }

    private void AddRuleFromRecord()
    {
        if (SelectedRecord == null) return;
        NewRuleName = SelectedRecord.ProcessName + " 弹窗";
        NewRuleProcess = SelectedRecord.ProcessName;
        NewRuleTitle = SelectedRecord.Title;
        NewRuleClass = SelectedRecord.ClassName;
        StatusText = "已按拦截记录填入规则，请确认";
        CurrentPage = "PopupRules";
    }

    private void AllowSelectedProcess()
    {
        if (SelectedRecord == null) return;
        var process = SelectedRecord.ProcessName;
        if (string.IsNullOrWhiteSpace(process)) return;
        if (!AllowList.Any(p => string.Equals(p, process, StringComparison.OrdinalIgnoreCase)))
        {
            AllowList.Add(process);
            _settings.Current.PopupAllowList.Add(process);
            _ = _settings.SaveAsync();
        }
        StatusText = $"已放行 {process}";
    }

    private void RemoveAllowSelectedProcess()
    {
        if (SelectedRecord == null) return;
        var process = SelectedRecord.ProcessName;
        if (string.IsNullOrWhiteSpace(process)) return;

        var removed = AllowList.Where(x => string.Equals(x, process, StringComparison.OrdinalIgnoreCase)).ToList();
        foreach (var item in removed) AllowList.Remove(item);
        _settings.Current.PopupAllowList.RemoveAll(x => string.Equals(x, process, StringComparison.OrdinalIgnoreCase));
        _ = _settings.SaveAsync();
        StatusText = removed.Count > 0 ? $"已移出放行：{process}" : $"未在放行列表中找到：{process}";
    }

    private void ClearRecords()
    {
        Records.Clear();
        _settings.Current.PopupBlockRecords.Clear();
        BlockedToday = 0;
        _ = _settings.SaveAsync();
        StatusText = "拦截记录已清空";
    }

    public void RefreshContextMenu()
    {
        try
        {
            var mergedItems = _contextMenu.LoadMergedFilesAndFolders();
            var desktopItems = _contextMenu.LoadScene(ContextMenuScene.Desktop);

            MergedCount = mergedItems.Count;
            DesktopCount = desktopItems.Count;

            var items = SelectedScene == "桌面" ? desktopItems : mergedItems;

            ContextItems.Clear();
            foreach (var item in items) ContextItems.Add(item);
            OnPropertyChanged(nameof(ContextSummary));
            // StatusText is deliberately left alone: this runs after every toggle and
            // would otherwise erase the "已隐藏：xxx" feedback the user just triggered.
        }
        catch (Exception ex)
        {
            StatusText = "加载右键菜单失败：" + ex.Message;
        }
    }

    private async Task ToggleContextItemAsync(object? parameter)
    {
        var item = parameter as ContextMenuItemInfo ?? SelectedContextItem;
        if (item == null) return;

        var targetVisible = !item.IsVisible;
        try
        {
            _contextMenu.SetVisible(item, targetVisible);
            StatusText = targetVisible ? $"已启用：{item.DisplayName}" : $"已隐藏：{item.DisplayName}";
        }
        catch (UnauthorizedAccessException)
        {
            var members = item.Members.Count > 0 ? item.Members : new[] { item };
            var payload = "items:" + System.Text.Json.JsonSerializer.Serialize(
                members.Select(m => new { kind = (int)m.Kind, path = m.RegistryPath, guid = m.Guid }));
            var request = new ElevatedRequest
            {
                Operation = "contextmenu",
                Payload = payload,
                AutoUnlock = targetVisible
            };

            if (ElevatedHelper.RunElevated(request, out var error))
                StatusText = targetVisible ? $"已启用：{item.DisplayName}" : $"已隐藏：{item.DisplayName}";
            else
                StatusText = "需要管理员权限：" + (error ?? "操作已取消");
        }
        catch (Exception ex)
        {
            StatusText = "修改失败：" + ex.Message;
        }

        RefreshContextMenu();
        await Task.CompletedTask;
    }

    private async Task ApplyIntegrationAsync()
    {
        try
        {
            _contextMenu.EnableShredMenu(_shredMenuEnabled);
            _contextMenu.EnableUnlockMenu(_unlockMenuEnabled);
            StatusText = "右键入口已更新";
        }
        catch (Exception ex)
        {
            StatusText = "右键入口设置失败：" + ex.Message;
        }

        await Task.CompletedTask;
    }

    private async Task SaveSettingsAsync()
    {
        await _settings.SaveAsync();
        StatusText = "设置已保存";
    }

    private bool ConfirmShred(IReadOnlyList<string> paths)
    {
        var preview = string.Join(Environment.NewLine, paths.Take(6).Select(ShortenPath));
        if (paths.Count > 6) preview += Environment.NewLine + $"... 以及其他 {paths.Count - 6} 个目标";
        return ShowQuestion(
            $"即将彻底粉碎 {paths.Count} 个目标：\n{preview}\n\n" +
            "文件会被随机数据覆写后删除，无法恢复。\n" +
            "SSD 开启 TRIM 时，覆写不能保证物理闪存单元被擦除。\n\n确认继续？",
            "确认粉碎");
    }

    private static bool ShowQuestion(string message, string caption)
    {
        var owner = Application.Current.MainWindow;
        var result = owner == null
            ? MessageBox.Show(message, "净界工具箱 · " + caption, MessageBoxButton.YesNo,
                MessageBoxImage.Warning, MessageBoxResult.No)
            : MessageBox.Show(owner, message, "净界工具箱 · " + caption, MessageBoxButton.YesNo,
                MessageBoxImage.Warning, MessageBoxResult.No);
        return result == MessageBoxResult.Yes;
    }

    private static string ShortenPath(string path)
    {
        const int max = 96;
        return path.Length <= max ? path : path[..42] + " ... " + path[^42..];
    }

    private static bool IsUnsafeTarget(string path)
    {
        try
        {
            var full = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var root = Path.GetPathRoot(Path.GetFullPath(path))?.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (!string.IsNullOrWhiteSpace(root) && string.Equals(full, root, StringComparison.OrdinalIgnoreCase))
                return true;
            return false;
        }
        catch { return true; }
    }

    private static bool IsAccessDeniedMessage(string message) =>
        message.Contains("拒绝访问", StringComparison.OrdinalIgnoreCase) ||
        message.Contains("Access is denied", StringComparison.OrdinalIgnoreCase);

    private static List<string> ParsePaths(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return new List<string>();
        return text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(p => p.Trim().Trim('"'))
            .Where(p => File.Exists(p) || Directory.Exists(p))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static string FormatBytes(long bytes)
    {
        string[] units = { "B", "KB", "MB", "GB", "TB" };
        double value = bytes;
        var unit = 0;
        while (value >= 1024 && unit < units.Length - 1) { value /= 1024; unit++; }
        return $"{value:0.#} {units[unit]}";
    }

    public void Shutdown()
    {
        _popup.Dispose();
        try { _settings.SaveAsync().Wait(1500); } catch { }
    }
}
