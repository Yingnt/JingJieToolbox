using System.Text.Json.Serialization;

namespace JingJie.Core.Models;

public sealed class AppSettings
{
    public string Theme { get; set; } = "Dark";
    public bool StartWithWindows { get; set; }
    public bool StartMinimized { get; set; } = true;
    public bool CloseToTray { get; set; } = true;
    public bool PopupProtectionEnabled { get; set; } = true;
    public bool PopupSmartDetection { get; set; } = true;
    public bool ShowNotifications { get; set; } = true;
    public bool AutoUnlockBeforeShred { get; set; } = true;
    public int ShredPasses { get; set; } = 1;
    public bool ContextMenuIntegrationEnabled { get; set; } = true;
    public bool ShredContextMenuEnabled { get; set; } = true;
    public bool UnlockContextMenuEnabled { get; set; } = true;
    public List<PopupRule> PopupRules { get; set; } = new();
    public List<string> PopupAllowList { get; set; } = new();
    public List<PopupBlockRecord> PopupBlockRecords { get; set; } = new();
}

public sealed class PopupRule
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public bool Enabled { get; set; } = true;
    public bool IsBlock { get; set; } = true;
    public string? ProcessName { get; set; }
    public string? TitleContains { get; set; }
    public string? ClassName { get; set; }
    public bool MatchTitleExactly { get; set; }

    public bool Matches(PopupWindowInfo window)
    {
        if (!Enabled) return false;
        if (!string.IsNullOrWhiteSpace(ProcessName) &&
            !string.Equals(ProcessName.Trim(), window.ProcessName, StringComparison.OrdinalIgnoreCase))
            return false;
        if (!string.IsNullOrWhiteSpace(ClassName) &&
            !string.Equals(ClassName.Trim(), window.ClassName, StringComparison.OrdinalIgnoreCase))
            return false;
        if (!string.IsNullOrWhiteSpace(TitleContains))
        {
            var title = window.Title ?? "";
            if (MatchTitleExactly)
            {
                if (!string.Equals(TitleContains.Trim(), title, StringComparison.OrdinalIgnoreCase)) return false;
            }
            else if (!title.Contains(TitleContains.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }
        return !string.IsNullOrWhiteSpace(ProcessName) || !string.IsNullOrWhiteSpace(TitleContains) || !string.IsNullOrWhiteSpace(ClassName);
    }

    public string Summary
    {
        get
        {
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(ProcessName)) parts.Add("程序=" + ProcessName);
            if (!string.IsNullOrWhiteSpace(ClassName)) parts.Add("类名=" + ClassName);
            if (!string.IsNullOrWhiteSpace(TitleContains)) parts.Add("标题" + (MatchTitleExactly ? "=" : "包含") + "“" + TitleContains + "”");
            return parts.Count == 0 ? "未设置匹配条件" : string.Join(" · ", parts);
        }
    }
}

public sealed class PopupWindowInfo
{
    public IntPtr Handle { get; init; }
    public int ProcessId { get; init; }
    public string ProcessName { get; init; } = "";
    public string ProcessPath { get; init; } = "";
    public string Title { get; init; } = "";
    public string ClassName { get; init; } = "";
    public bool HasOwner { get; init; }
    public bool IsMainWindow { get; init; }
    public bool IsVisible { get; init; }
    public bool IsTopMost { get; init; }
    public bool IsToolWindow { get; init; }
    public int Width { get; init; }
    public int Height { get; init; }
    public DateTime SeenAt { get; init; } = DateTime.Now;

    public string DisplayTitle => string.IsNullOrWhiteSpace(Title) ? "(无标题窗口)" : Title;
}

public sealed class PopupBlockRecord
{
    public DateTime Time { get; init; } = DateTime.Now;
    public string ProcessName { get; init; } = "";
    public string Title { get; init; } = "";
    public string ClassName { get; init; } = "";
    public string Reason { get; init; } = "";
    public bool Blocked { get; init; }
}

public sealed class LockingProcessInfo
{
    public int ProcessId { get; init; }
    public string Name { get; init; } = "";
    public string Path { get; init; } = "";
    public string Description { get; init; } = "";
    public bool Restartable { get; init; }
    public bool IsSystem { get; init; }
    public bool IsCritical { get; init; }
    public string TypeText => IsSystem ? "系统进程" : "普通程序";
    public string DetailText =>
        !string.IsNullOrWhiteSpace(Description) &&
        !string.Equals(Description, Name, StringComparison.OrdinalIgnoreCase)
            ? Description
            : (Restartable ? "可重启" : "占用中");
}

public sealed class ShredOptions
{
    public int Passes { get; set; } = 1;
    public bool AutoUnlock { get; set; } = true;
    public bool Recursive { get; set; } = true;
}

public sealed class ShredProgress
{
    public long TotalBytes { get; init; }
    public long ProcessedBytes { get; init; }
    public int TotalFiles { get; init; }
    public int ProcessedFiles { get; init; }
    public string CurrentPath { get; init; } = "";
    public int CurrentPass { get; init; }
    public int TotalPasses { get; init; } = 1;
    public string Stage { get; init; } = "";
    public double Percent => TotalBytes <= 0 ? 0 : Math.Clamp(ProcessedBytes * 100.0 / TotalBytes, 0, 100);
}

public sealed class ShredResult
{
    public string Path { get; init; } = "";
    public bool Success { get; init; }
    public string? Error { get; init; }
    public int ProcessedFiles { get; init; }
    public long ProcessedBytes { get; init; }
}

public enum ContextMenuScene
{
    File,
    Folder,
    Desktop
}

public enum ContextMenuItemKind
{
    Verb,
    ShellExtension
}

public sealed class ContextMenuItemInfo
{
    public string Id { get; init; } = "";
    public ContextMenuScene Scene { get; init; }
    public ContextMenuItemKind Kind { get; init; }
    public string RegistryPath { get; init; } = "";
    public string KeyName { get; init; } = "";
    public string DisplayName { get; init; } = "";
    public string Command { get; init; } = "";
    public string? Guid { get; init; }
    /// <summary>File the shell uses to draw this item's icon; null when none can be found.</summary>
    public string? IconPath { get; init; }
    public int IconIndex { get; init; }
    public bool IsVisible { get; init; }
    public bool IsSystem { get; init; }
    public bool IsOurIntegration { get; init; }
    /// <summary>
    /// When several class roots register the same visible entry (file and folder),
    /// this holds every underlying registration; toggling applies to all of them.
    /// </summary>
    public IReadOnlyList<ContextMenuItemInfo> Members { get; init; } = Array.Empty<ContextMenuItemInfo>();
    public string SourceText => IsSystem ? "系统" : "用户";
    public string KindText => Kind == ContextMenuItemKind.Verb ? "菜单命令" : "扩展处理程序";
    public string SceneText => Scene switch
    {
        ContextMenuScene.File => "文件",
        ContextMenuScene.Folder => "文件夹",
        _ => "桌面"
    };
}

public sealed class ElevatedRequest
{
    public string Operation { get; set; } = "";
    public string? Path { get; set; }
    public List<string>? Paths { get; set; }
    public List<int>? Pids { get; set; }
    public bool AutoUnlock { get; set; } = true;
    public int Passes { get; set; } = 1;
    public string? Payload { get; set; }
    public string? ProgressFile { get; set; }
    public string? ResultFile { get; set; }
}

public sealed class ElevatedResult
{
    public bool Success { get; set; }
    public string? Message { get; set; }
    public string? Data { get; set; }
}



