using Microsoft.Win32;
using System.Globalization;
using JingJie.Core.Infrastructure;
using JingJie.Core.Models;
using JingJie.Core.Native;

namespace JingJie.Core.Services;

/// <summary>
/// Manages the "files", "folders" and "desktop background" context-menu scenes.
/// Hiding a normal verb is done with per-user LegacyDisable/ProgrammaticAccessOnly
/// values, so the original menu item is never deleted. Shell extensions are moved
/// to the -ContextMenuHandlers sibling key, which is the conventional reversible
/// way to hide them.
/// </summary>
public sealed class ContextMenuService
{
    private const string FileVerbName = "JingJieShred";
    private const string FolderVerbName = "JingJieShredFolder";
    private const string UnlockVerbName = "JingJieUnlock";

    private readonly string _exePath;
    private readonly string _iconPath;

    public ContextMenuService()
    {
        _exePath = AppPaths.ExecutablePath;
        var icon = Path.Combine(AppContext.BaseDirectory, "Assets", "app.ico");
        _iconPath = File.Exists(icon) ? icon : _exePath;
    }

    public bool IsIntegrationEnabled()
    {
        try
        {
            using var user = Registry.CurrentUser.OpenSubKey($@"Software\Classes\*\shell\{FileVerbName}");
            if (user != null) return true;
            using var machine = Registry.ClassesRoot.OpenSubKey($@"*\shell\{FileVerbName}");
            return machine != null;
        }
        catch { return false; }
    }

    /// <summary>
    /// Rewrites the four own menu entries on every launch. This is intentionally
    /// idempotent: if the portable/installed executable moved, the command paths
    /// are corrected without requiring the user to toggle the feature.
    /// </summary>
    public void EnsureIntegration(bool shredEnabled, bool unlockEnabled)
    {
        try
        {
            CleanupStaleEntries();
            EnableShredMenu(shredEnabled);
            EnableUnlockMenu(unlockEnabled);
            // Remove a legacy desktop-background entry written by earlier builds.
            DeleteUserTree($@"Software\Classes\DesktopBackground\shell\{FileVerbName}");
        }
        catch (Exception ex)
        {
            AppLogger.Warn("初始化右键菜单失败: " + ex.Message);
        }
    }

    /// <summary>
    /// Shell roots that can hold one of our verbs. The desktop view merges the
    /// background roots, so a verb may legitimately appear in several of them.
    /// </summary>
    private static readonly string[] OwnVerbRoots =
    {
        @"*\shell",
        @"Directory\shell",
        @"Directory\Background\shell",
        @"DesktopBackground\shell",
        @"Folder\shell",
        @"AllFilesystemObjects\shell"
    };

    /// <summary>
    /// Deletes our own menu entries when the executable they point at is gone.
    /// A portable copy that was moved or deleted leaves such entries behind, and
    /// the shell would keep showing a dead item forever because nothing else ever
    /// touches those keys.
    /// </summary>
    public int CleanupStaleEntries()
    {
        var removed = 0;
        foreach (var root in OwnVerbRoots)
        {
            removed += CleanupStaleUnder(Registry.CurrentUser, $@"Software\Classes\{root}");
            try { removed += CleanupStaleUnder(Registry.ClassesRoot, root); }
            catch (UnauthorizedAccessException) { }
        }
        if (removed > 0) AppLogger.Info($"已清理 {removed} 个失效的右键入口");
        return removed;
    }

    private static int CleanupStaleUnder(RegistryKey root, string shellPath)
    {
        var removed = 0;
        try
        {
            using var shell = root.OpenSubKey(shellPath);
            if (shell == null) return 0;
            foreach (var keyName in shell.GetSubKeyNames())
            {
                if (!keyName.StartsWith("JingJie", StringComparison.OrdinalIgnoreCase)) continue;
                using var key = shell.OpenSubKey(keyName);
                if (key == null) continue;
                using var commandKey = key.OpenSubKey("command");
                var command = commandKey?.GetValue("")?.ToString();
                // No command means the entry is a container written by something
                // else; only judge entries we can actually verify.
                if (string.IsNullOrWhiteSpace(command)) continue;
                if (File.Exists(ExtractExecutablePath(command) ?? "")) continue;

                try
                {
                    using var writable = root.OpenSubKey(shellPath, writable: true);
                    writable?.DeleteSubKeyTree(keyName, throwOnMissingSubKey: false);
                    removed++;
                    AppLogger.Info($"清理失效右键入口: {shellPath}\\{keyName}");
                }
                catch (UnauthorizedAccessException) { }
            }
        }
        catch (Exception ex)
        {
            AppLogger.Warn($"检查失效右键入口失败 {shellPath}: {ex.Message}");
        }
        return removed;
    }

    public void EnableShredMenu(bool enabled)
    {
        if (enabled)
        {
            WriteUserVerb(@"*\shell", FileVerbName, "净界粉碎", "安全粉碎此文件", $"\"{_exePath}\" --shred \"%1\"");
            WriteUserVerb(@"Directory\shell", FolderVerbName, "净界粉碎", "安全粉碎此文件夹", $"\"{_exePath}\" --shred \"%1\"");
        }
        else
        {
            DeleteUserTree($@"Software\Classes\*\shell\{FileVerbName}");
            DeleteUserTree($@"Software\Classes\Directory\shell\{FolderVerbName}");
            DeleteMachineTree($@"*\shell\{FileVerbName}");
            DeleteMachineTree($@"Directory\shell\{FolderVerbName}");
        }
        AppLogger.Info($"净界粉碎右键入口{(enabled ? "已启用" : "已移除")}");
    }

    public void EnableUnlockMenu(bool enabled)
    {
        if (enabled)
        {
            WriteUserVerb(@"*\shell", UnlockVerbName, "净界解除占用", "查看并解除占用此文件的程序", $"\"{_exePath}\" --unlock \"%1\"");
            WriteUserVerb(@"Directory\shell", UnlockVerbName, "净界解除占用", "查看并解除占用此文件夹的程序", $"\"{_exePath}\" --unlock \"%1\"");
        }
        else
        {
            DeleteUserTree($@"Software\Classes\*\shell\{UnlockVerbName}");
            DeleteUserTree($@"Software\Classes\Directory\shell\{UnlockVerbName}");
            DeleteMachineTree($@"*\shell\{UnlockVerbName}");
            DeleteMachineTree($@"Directory\shell\{UnlockVerbName}");
        }
        AppLogger.Info($"净界解除占用右键入口{(enabled ? "已启用" : "已移除")}");
    }

    public void EnableIntegration()
    {
        EnableShredMenu(true);
        EnableUnlockMenu(true);
        DeleteUserTree($@"Software\Classes\DesktopBackground\shell\{FileVerbName}");
    }

    public void DisableIntegration()
    {
        EnableShredMenu(false);
        EnableUnlockMenu(false);
        DeleteUserTree($@"Software\Classes\DesktopBackground\shell\{FileVerbName}");
        DeleteMachineTree($@"DesktopBackground\shell\{FileVerbName}");
        AppLogger.Info("右键菜单已移除");
    }

    public IReadOnlyList<ContextMenuItemInfo> LoadScene(ContextMenuScene scene)
    {
        // The desktop background menu is composed of two registry roots: the
        // DesktopBackground menu (设置/个性化/显示设置) and the folder-background
        // menu that the desktop view also uses (新建/粘贴/第三方项).
        var sources = scene switch
        {
            ContextMenuScene.File => new[]
            {
                (@"HKEY_CLASSES_ROOT\*\shell", @"HKEY_CLASSES_ROOT\*\ShellEx"),
                // Handlers registered for every filesystem object also show up on files.
                (@"HKEY_CLASSES_ROOT\AllFilesystemObjects\shell", @"HKEY_CLASSES_ROOT\AllFilesystemObjects\ShellEx")
            },
            ContextMenuScene.Folder => new[]
            {
                (@"HKEY_CLASSES_ROOT\Directory\shell", @"HKEY_CLASSES_ROOT\Directory\ShellEx"),
                // Folder-like namespace items merge the Folder class as well.
                (@"HKEY_CLASSES_ROOT\Folder\shell", @"HKEY_CLASSES_ROOT\Folder\ShellEx")
            },
            _ => new[]
            {
                (@"HKEY_CLASSES_ROOT\DesktopBackground\shell", @"HKEY_CLASSES_ROOT\DesktopBackground\ShellEx"),
                (@"HKEY_CLASSES_ROOT\Directory\Background\shell", @"HKEY_CLASSES_ROOT\Directory\Background\ShellEx")
            }
        };

        var result = new List<ContextMenuItemInfo>();
        foreach (var (shellPath, shellExPath) in sources)
        {
            LoadVerbs(shellPath, scene, result);
            LoadShellExtensions(shellExPath, scene, result);
        }
        // The shell merges several class roots into one menu; the same handler
        // can be registered in more than one of them and is only shown once.
        return result
            .GroupBy(MenuIdentity, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            // Obsolete and current handlers can register the same visible label;
            // the shell only shows one entry, so the manager should too.
            .OrderBy(x => IsLegacyHandler(x.Guid) ? 1 : 0)
            .GroupBy(x => $"{x.Kind}|{x.DisplayName}", StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .OrderBy(x => x.DisplayName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    /// <summary>Obsolete handlers that Explorer no longer draws but still registers.</summary>
    private static bool IsLegacyHandler(string? guid) =>
        string.Equals(guid, "{470C0EBD-5D73-4D58-9CED-E91E22E23282}", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// File and folder entries are managed as one list (the way 火绒 presents
    /// them). Items registered for both classes collapse into a single entry
    /// whose switch applies to every underlying registration.
    /// </summary>
    public IReadOnlyList<ContextMenuItemInfo> LoadMergedFilesAndFolders()
    {
        return LoadScene(ContextMenuScene.File)
            .Concat(LoadScene(ContextMenuScene.Folder))
            .GroupBy(MenuIdentity, StringComparer.OrdinalIgnoreCase)
            .Select(MergeGroup)
            .GroupBy(x => $"{x.Kind}|{x.DisplayName}", StringComparer.OrdinalIgnoreCase)
            .Select(MergeGroup)
            .OrderBy(x => x.DisplayName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    private static ContextMenuItemInfo MergeGroup(IEnumerable<ContextMenuItemInfo> group)
    {
        var members = group
            .SelectMany(x => x.Members.Count > 0 ? x.Members : new[] { x })
            .ToList();
        if (members.Count == 1) return members[0];

        var first = members[0];
        return new ContextMenuItemInfo
        {
            Id = first.Id,
            Scene = first.Scene,
            Kind = first.Kind,
            RegistryPath = first.RegistryPath,
            KeyName = first.KeyName,
            DisplayName = first.DisplayName,
            Command = first.Command,
            Guid = first.Guid,
            IconPath = first.IconPath,
            IconIndex = first.IconIndex,
            IsVisible = members.Any(m => m.IsVisible),
            IsSystem = members.Any(m => m.IsSystem),
            IsOurIntegration = members.Any(m => m.IsOurIntegration),
            Members = members
        };
    }

    private static string MenuIdentity(ContextMenuItemInfo item) => item.Kind switch
    {
        ContextMenuItemKind.ShellExtension when !string.IsNullOrWhiteSpace(item.Guid) => $"guid:{item.Guid}",
        ContextMenuItemKind.ShellExtension => $"shellname:{item.KeyName}",
        _ => $"verb:{item.KeyName}"
    };

    private static void LoadVerbs(string shellPath, ContextMenuScene scene, List<ContextMenuItemInfo> result)
    {
        try
        {
            using var shell = Registry.ClassesRoot.OpenSubKey(StripHkcr(shellPath));
            if (shell == null) return;
            foreach (var keyName in shell.GetSubKeyNames())
            {
                using var key = shell.OpenSubKey(keyName);
                if (key == null) continue;
                using var commandKey = key.OpenSubKey("command");
                var command = commandKey?.GetValue("")?.ToString() ?? "";
                var (iconPath, iconIndex) = ResolveVerbIcon(key, commandKey, keyName);
                result.Add(new ContextMenuItemInfo
                {
                    Id = $"{scene}:verb:{shellPath}\\{keyName}",
                    Scene = scene,
                    Kind = ContextMenuItemKind.Verb,
                    RegistryPath = $@"{shellPath}\{keyName}",
                    KeyName = keyName,
                    DisplayName = GetVerbDisplayName(key, keyName),
                    Command = command,
                    IconPath = iconPath,
                    IconIndex = iconIndex,
                    IsVisible = IsVerbVisible(key),
                    IsSystem = IsMachineEntry($@"{shellPath}\{keyName}"),
                    IsOurIntegration = keyName.StartsWith("JingJie", StringComparison.OrdinalIgnoreCase)
                });
            }
        }
        catch (Exception ex)
        {
            AppLogger.Warn($"枚举右键菜单失败 {shellPath}: {ex.Message}");
        }
    }

    private static void LoadShellExtensions(string shellExPath, ContextMenuScene scene, List<ContextMenuItemInfo> result)
    {
        try
        {
            using var shellEx = Registry.ClassesRoot.OpenSubKey(StripHkcr(shellExPath));
            if (shellEx == null) return;

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var containerName in new[] { "ContextMenuHandlers", "-ContextMenuHandlers" })
            {
                using var container = shellEx.OpenSubKey(containerName);
                if (container == null) continue;
                foreach (var keyName in container.GetSubKeyNames())
                {
                    // If a handler is visible and also present in the hidden
                    // container, the visible copy wins.
                    if (containerName == "-ContextMenuHandlers" && seen.Contains(keyName)) continue;
                    if (containerName == "ContextMenuHandlers") seen.Add(keyName);

                    using var key = container.OpenSubKey(keyName);
                    if (key == null) continue;
                    var guidText = key.GetValue("")?.ToString() ?? keyName;
                    if (!TryParseHandlerGuid(guidText, out var guid)) TryParseHandlerGuid(keyName, out guid);
                    var (iconPath, iconIndex) = GetHandlerIcon(guid, keyName);
                    result.Add(new ContextMenuItemInfo
                    {
                        Id = $"{scene}:shell:{shellExPath}\\{containerName}\\{keyName}",
                        Scene = scene,
                        Kind = ContextMenuItemKind.ShellExtension,
                        RegistryPath = $@"{shellExPath}\{containerName}\{keyName}",
                        KeyName = keyName,
                        DisplayName = GetHandlerDisplayName(guid, keyName),
                        Command = guid == Guid.Empty ? keyName : guid.ToString("B"),
                        Guid = guid == Guid.Empty ? null : guid.ToString("B"),
                        IconPath = iconPath,
                        IconIndex = iconIndex,
                        IsVisible = containerName == "ContextMenuHandlers",
                        IsSystem = IsMachineEntry($@"{shellExPath}\{containerName}\{keyName}")
                    });
                }
            }
        }
        catch (Exception ex)
        {
            AppLogger.Warn($"枚举右键扩展失败 {shellExPath}: {ex.Message}");
        }
    }

    public void SetVisible(ContextMenuItemInfo item, bool visible)
    {
        UnauthorizedAccessException? denied = null;
        foreach (var member in MembersOf(item))
        {
            try { SetVisibleSingle(member, visible); }
            catch (UnauthorizedAccessException ex) { denied = ex; }
        }
        if (denied != null) throw denied;
    }

    private void SetVisibleSingle(ContextMenuItemInfo item, bool visible)
    {
        if (item.Kind == ContextMenuItemKind.Verb)
        {
            if (item.IsOurIntegration)
            {
                if (IsShredVerb(item.KeyName)) EnableShredMenu(visible);
                else EnableUnlockMenu(visible);
                return;
            }

            if (!visible)
            {
                SetUserVerbHidden(item, true);
                return;
            }

            RestoreUserVerb(item);
            return;
        }

        // Shell extensions live in the machine-wide classes hive. When this
        // process already has admin rights (user launched it elevated) just do
        // it; otherwise the caller retries through the elevated helper.
        if (ElevatedHelper.IsElevated())
        {
            SetShellExtensionMachine(item, visible);
            return;
        }
        throw new UnauthorizedAccessException("修改扩展处理程序需要管理员权限");
    }

    public void SetVisibleMachine(ContextMenuItemInfo item, bool visible)
    {
        var members = MembersOf(item);
        foreach (var member in members)
        {
            if (string.IsNullOrWhiteSpace(member.RegistryPath) || member.RegistryPath.IndexOf('\\') < 0)
                throw new InvalidOperationException("菜单项路径为空，无法修改");
        }
        foreach (var member in members)
        {
            if (member.Kind == ContextMenuItemKind.Verb) SetVerbMachine(member, visible);
            else SetShellExtensionMachine(member, visible);
        }
    }

    private static IReadOnlyList<ContextMenuItemInfo> MembersOf(ContextMenuItemInfo item) =>
        item.Members.Count > 0 ? item.Members : new[] { item };

    private static bool IsShredVerb(string keyName) =>
        keyName.StartsWith("JingJieShred", StringComparison.OrdinalIgnoreCase);

    private static void SetVerbMachine(ContextMenuItemInfo item, bool visible)
    {
        using var key = Registry.ClassesRoot.CreateSubKey(StripHkcr(item.RegistryPath), true);
        if (key == null) throw new UnauthorizedAccessException("无法写入注册表");
        if (visible)
        {
            key.DeleteValue("LegacyDisable", false);
            key.DeleteValue("ProgrammaticAccessOnly", false);
            key.DeleteValue("HideBasedOnVelocityId", false);
            if (key.GetValue("CommandFlags") is int flags && flags % 16 >= 8) key.DeleteValue("CommandFlags", false);
        }
        else
        {
            key.SetValue("LegacyDisable", "", RegistryValueKind.String);
            key.SetValue("ProgrammaticAccessOnly", "", RegistryValueKind.String);
        }
    }

    private static void SetUserVerbHidden(ContextMenuItemInfo item, bool hidden)
    {
        var relative = StripHkcr(item.RegistryPath);
        var userPath = $@"Software\Classes\{relative}";
        if (hidden)
        {
            using var key = Registry.CurrentUser.CreateSubKey(userPath, true);
            if (key == null) throw new UnauthorizedAccessException("无法写入用户注册表");
            key.SetValue("LegacyDisable", "", RegistryValueKind.String);
            key.SetValue("ProgrammaticAccessOnly", "", RegistryValueKind.String);
        }
        else
        {
            RestoreUserVerb(item);
        }
    }

    private static void RestoreUserVerb(ContextMenuItemInfo item)
    {
        var relative = StripHkcr(item.RegistryPath);
        var userPath = $@"Software\Classes\{relative}";

        try
        {
            using (var key = Registry.CurrentUser.OpenSubKey(userPath, true))
            {
                if (key != null)
                {
                    key.DeleteValue("LegacyDisable", false);
                    key.DeleteValue("ProgrammaticAccessOnly", false);
                    key.DeleteValue("HideBasedOnVelocityId", false);
                    if (key.GetValue("CommandFlags") is int flags && flags % 16 >= 8)
                        key.DeleteValue("CommandFlags", false);
                }
            }

            // If the per-user key was only an override created by this app,
            // remove the now-empty key so the merged view falls back to HKLM.
            using (var key = Registry.CurrentUser.OpenSubKey(userPath))
            {
                if (key != null && key.SubKeyCount == 0 && key.ValueCount == 0)
                    Registry.CurrentUser.DeleteSubKeyTree(userPath, false);
            }

            if (MachineVerbHasHideValues(item))
                throw new UnauthorizedAccessException("该菜单项被系统级隐藏，需要管理员权限才能恢复");
        }
        catch (UnauthorizedAccessException) { throw; }
        catch (Exception ex)
        {
            throw new UnauthorizedAccessException("恢复菜单项失败：" + ex.Message, ex);
        }
    }

    private static bool MachineVerbHasHideValues(ContextMenuItemInfo item)
    {
        try
        {
            using var key = Registry.ClassesRoot.OpenSubKey(StripHkcr(item.RegistryPath));
            return key?.GetValue("LegacyDisable") != null || key?.GetValue("ProgrammaticAccessOnly") != null;
        }
        catch { return false; }
    }

    private static void SetShellExtensionMachine(ContextMenuItemInfo item, bool visible)
    {
        var parent = Path.GetDirectoryName(item.RegistryPath)?.Replace("HKEY_CLASSES_ROOT\\", "") ?? "";
        var keyName = item.KeyName;
        var container = Path.GetFileName(parent);
        var targetContainer = visible ? "ContextMenuHandlers" : "-ContextMenuHandlers";

        // Already in the requested container (e.g. a handler registered in both
        // visible and hidden form): nothing to move, and doing the naive string
        // replace would create a bogus "--ContextMenuHandlers" key.
        if (string.Equals(container, targetContainer, StringComparison.OrdinalIgnoreCase)) return;

        var parentRoot = Path.GetDirectoryName(parent) ?? "";
        var targetParent = string.IsNullOrEmpty(parentRoot) ? targetContainer : $@"{parentRoot}\{targetContainer}";

        using var source = Registry.ClassesRoot.OpenSubKey(StripHkcr(item.RegistryPath));
        if (source == null) return;
        var value = source.GetValue("")?.ToString() ?? item.Guid ?? keyName;
        using var target = Registry.ClassesRoot.CreateSubKey(StripHkcr($@"{targetParent}\{keyName}"), true);
        if (target == null) throw new UnauthorizedAccessException("无法写入注册表");
        target.SetValue("", value);
        Registry.ClassesRoot.DeleteSubKeyTree(StripHkcr(item.RegistryPath), false);
    }

    public void DeleteItem(ContextMenuItemInfo item)
    {
        try { Registry.ClassesRoot.DeleteSubKeyTree(StripHkcr(item.RegistryPath), false); }
        catch (UnauthorizedAccessException) { throw; }
        catch (Exception ex) { AppLogger.Warn("删除注册表项失败: " + ex.Message); }
    }

    private void WriteUserVerb(string shellPath, string verb, string title, string description, string command)
    {
        using var key = Registry.CurrentUser.CreateSubKey($@"Software\Classes\{shellPath}\{verb}", true);
        if (key == null) throw new UnauthorizedAccessException("无法写入用户右键菜单");
        key.SetValue("", title);
        key.SetValue("MUIVerb", title);
        key.SetValue("InfoTip", description);
        key.SetValue("Icon", _iconPath);
        key.SetValue("HasLUAShield", "");
        using var cmd = key.CreateSubKey("command");
        cmd?.SetValue("", command);
    }

    private static bool TryParseHandlerGuid(string? text, out Guid guid)
    {
        guid = Guid.Empty;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var value = text.Trim();
        if (Guid.TryParse(value, out guid)) return true;
        // A few installers write a stray dash before the closing brace ("{...-}"),
        // which Guid.TryParse rejects.
        return Guid.TryParse(value.Replace("-}", "}", StringComparison.Ordinal), out guid);
    }

    private static string GetVerbDisplayName(RegistryKey key, string keyName)
    {
        foreach (var valueName in new[] { "MUIVerb", "" })
        {
            var candidate = ContextMenuNaming.Clean(key.GetValue(valueName)?.ToString());
            if (candidate.Length > 0) return ContextMenuNaming.Translate(candidate);
        }

        // Win10/11 ExplorerCommandHandler verbs keep their caption inside the
        // handler class, so fall back to the class name and its module description.
        var handlerText = key.GetValue("ExplorerCommandHandler")?.ToString();
        if (TryParseHandlerGuid(handlerText, out var handlerGuid))
        {
            var name = GetHandlerDisplayName(handlerGuid, "");
            if (name.Length > 0) return name;
        }

        return ContextMenuNaming.Translate(keyName);
    }

    private static bool IsVerbVisible(RegistryKey key)
    {
        if (key.GetValue("LegacyDisable") != null) return false;
        if (key.GetValue("ProgrammaticAccessOnly") != null) return false;
        if (key.GetValue("HideBasedOnVelocityId") is int hide && hide == 0x639bc8) return false;
        if (key.GetValue("CommandFlags") is int flags && flags % 16 >= 8) return false;
        return true;
    }

    private static string GetHandlerDisplayName(Guid guid, string fallbackKeyName)
    {
        if (guid != Guid.Empty)
        {
            var known = ContextMenuNaming.KnownHandlerName(guid);
            if (known != null) return known;
        }

        // A registry key name that the dictionary knows beats a generic module
        // description such as "Windows Shell 公用 DLL".
        var fromKeyName = ContextMenuNaming.Translate(fallbackKeyName);
        if (ContextMenuNaming.ContainsCjk(fromKeyName) &&
            !string.Equals(fromKeyName, fallbackKeyName, StringComparison.Ordinal))
            return fromKeyName;

        if (guid != Guid.Empty)
        {
            try
            {
                using var key = OpenClsidKey(guid);
                if (key != null)
                {
                    var primary = key.GetValue("LocalizedString")?.ToString();
                    if (string.IsNullOrWhiteSpace(primary)) primary = key.GetValue("InfoTip")?.ToString();
                    if (string.IsNullOrWhiteSpace(primary)) primary = key.GetValue("")?.ToString();

                    var description = GetFileDescription(GetModulePath(key));
                    var chosen = ContextMenuNaming.Choose(primary, description);
                    if (chosen.Length > 0)
                    {
                        // A Chinese key name (some vendors name their handler after
                        // the product) beats a generic English description.
                        if (!ContextMenuNaming.ContainsCjk(chosen) &&
                            ContextMenuNaming.ContainsCjk(fallbackKeyName))
                            return ContextMenuNaming.Translate(fallbackKeyName);
                        return chosen;
                    }
                }
            }
            catch { }
        }
        return ContextMenuNaming.Translate(fallbackKeyName);
    }

    private static RegistryKey? OpenClsidKey(Guid guid)
    {
        try { var key = Registry.ClassesRoot.OpenSubKey($@"CLSID\{guid:B}"); if (key != null) return key; } catch { }
        try { var key = Registry.LocalMachine.OpenSubKey($@"SOFTWARE\WOW6432Node\Classes\CLSID\{guid:B}"); if (key != null) return key; } catch { }
        try { return Registry.CurrentUser.OpenSubKey($@"Software\Classes\CLSID\{guid:B}"); } catch { return null; }
    }

    private static string? GetModulePath(RegistryKey clsidKey)
    {
        foreach (var subName in new[] { "InprocServer32", "InProcServer32", "LocalServer32" })
        {
            using var sub = clsidKey.OpenSubKey(subName);
            if (sub == null) continue;
            foreach (var valueName in new[] { "CodeBase", "" })
            {
                var path = NormalizeModulePath(sub.GetValue(valueName)?.ToString());
                if (path != null) return path;
            }
        }
        return null;
    }

    private static string? NormalizeModulePath(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var text = Environment.ExpandEnvironmentVariables(raw.Trim());
        if (text.StartsWith("file:///", StringComparison.OrdinalIgnoreCase))
        {
            try { text = new Uri(text).LocalPath; } catch { }
        }
        if (text.StartsWith("\"", StringComparison.Ordinal))
        {
            var end = text.IndexOf('"', 1);
            if (end > 1) text = text[1..end];
        }
        var dllIndex = text.IndexOf(".dll", StringComparison.OrdinalIgnoreCase);
        if (dllIndex > 0) text = text[..(dllIndex + 4)];
        else
        {
            var exeIndex = text.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            if (exeIndex > 0) text = text[..(exeIndex + 4)];
        }
        text = text.Trim().Trim('"');
        return File.Exists(text) ? text : null;
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> DescriptionCache =
        new(StringComparer.OrdinalIgnoreCase);

    private static string GetFileDescription(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return "";
        if (DescriptionCache.TryGetValue(path, out var cached)) return cached;
        var description = "";
        try
        {
            if (File.Exists(path))
                description = System.Diagnostics.FileVersionInfo.GetVersionInfo(path).FileDescription ?? "";
        }
        catch { }
        DescriptionCache.TryAdd(path, description);
        return description;
    }

    private static (string? Path, int Index) ResolveVerbIcon(RegistryKey key, RegistryKey? commandKey, string keyName)
    {
        var icon = ParseIconLocation(key.GetValue("Icon")?.ToString());
        if (icon.Path != null) return icon;

        // Win10/11 ExplorerCommandHandler verbs keep the icon in the handler class.
        var handlerText = key.GetValue("ExplorerCommandHandler")?.ToString();
        if (TryParseHandlerGuid(handlerText, out var handlerGuid))
        {
            var handlerIcon = GetHandlerIcon(handlerGuid, keyName);
            if (handlerIcon.Path != null) return handlerIcon;
        }

        var executable = ExtractExecutablePath(commandKey?.GetValue("")?.ToString());
        if (executable != null) return (executable, 0);

        return (null, 0);
    }

    /// <summary>Parses shell icon locations such as "imageres.dll,-5304" or "C:\app.exe,0".</summary>
    private static (string? Path, int Index) ParseIconLocation(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return (null, 0);
        var text = raw.Trim().Trim('"');
        if (text.StartsWith("@", StringComparison.Ordinal)) text = text[1..].Trim().Trim('"');

        var index = 0;
        var comma = text.LastIndexOf(',');
        if (comma > 0 &&
            int.TryParse(text[(comma + 1)..].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
        {
            index = parsed;
            text = text[..comma].Trim().Trim('"');
        }

        text = Environment.ExpandEnvironmentVariables(text);
        if (text.Length == 0) return (null, index);
        if (File.Exists(text)) return (text, index);

        // Bare names like "imageres.dll" live in System32; the shell accepts them.
        var fileName = Path.GetFileName(text);
        if (fileName.Length > 0 && text.IndexOf('\\') < 0 && text.IndexOf('/') < 0)
        {
            foreach (var folder in new[] { Environment.SpecialFolder.System, Environment.SpecialFolder.SystemX86 })
            {
                var directory = Environment.GetFolderPath(folder);
                if (string.IsNullOrWhiteSpace(directory)) continue;
                var candidate = Path.Combine(directory, fileName);
                if (File.Exists(candidate)) return (candidate, index);
            }
            var onPath = FindOnPath(fileName);
            if (onPath != null) return (onPath, index);
        }
        return (null, index);
    }

    private static string? FindOnPath(string fileName)
    {
        var pathVariable = Environment.GetEnvironmentVariable("PATH") ?? "";
        foreach (var directory in pathVariable.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                var expanded = Environment.ExpandEnvironmentVariables(directory.Trim().Trim('"'));
                if (string.IsNullOrWhiteSpace(expanded)) continue;
                var candidate = Path.Combine(expanded, fileName);
                if (File.Exists(candidate)) return candidate;
            }
            catch { }
        }
        return null;
    }

    private static (string? Path, int Index) GetHandlerIcon(Guid guid, string fallbackKeyName)
    {
        if (guid != Guid.Empty)
        {
            try
            {
                using var key = OpenClsidKey(guid);
                if (key != null)
                {
                    var direct = ParseIconLocation(key.GetValue("DefaultIcon")?.ToString());
                    if (direct.Path != null) return direct;

                    var module = GetModulePath(key);
                    if (module != null)
                    {
                        // Shell extension DLLs often carry no icon resources; the product's
                        // main executable next to them does, and that is what the shell shows.
                        // Do not do this for system components: whichever EXE happens to sit
                        // in System32 (e.g. nvidia-pcc.exe) is unrelated to the handler.
                        if (NativeMethods.CountIcons(module) > 0) return (module, 0);
                        if (!IsSystemModule(module))
                        {
                            var nearby = FindNearbyExecutable(module);
                            if (nearby != null) return (nearby, 0);
                        }
                        return (module, 0);
                    }
                }
            }
            catch { }
        }

        // Handlers whose CLSID was never registered (leftovers from an uninstall)
        // still appear in the registry. Their product usually registers an App Paths
        // entry, which gives us the right icon where the class does not.
        var product = FindAppPathExecutable(fallbackKeyName);
        if (product != null) return (product, 0);

        return (null, 0);
    }

    private static readonly Lazy<Dictionary<string, string>> AppPathExecutables = new(LoadAppPathExecutables);

    private static Dictionary<string, string> LoadAppPathExecutables()
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var roots = new (RegistryKey Root, string Path)[]
        {
            (Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths"),
            (Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\App Paths"),
            (Registry.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths")
        };

        foreach (var (root, path) in roots)
        {
            try
            {
                using var key = root.OpenSubKey(path);
                if (key == null) continue;
                foreach (var name in key.GetSubKeyNames())
                {
                    try
                    {
                        using var entry = key.OpenSubKey(name);
                        var raw = entry?.GetValue("")?.ToString();
                        var executable = ExtractExecutablePath(raw);
                        if (executable == null) continue;
                        result.TryAdd(Path.GetFileNameWithoutExtension(name), executable);
                    }
                    catch { }
                }
            }
            catch { }
        }
        return result;
    }

    private static readonly HashSet<string> GenericHandlerTokens = new(StringComparer.OrdinalIgnoreCase)
    {
        "context", "menu", "handler", "handlers", "shell", "shellex", "shellx", "ext", "class", "dll",
        "com", "net", "tool", "tools", "helper"
    };

    private static string? FindAppPathExecutable(string keyName)
    {
        if (string.IsNullOrWhiteSpace(keyName)) return null;

        var tokens = new List<string>();
        var current = new System.Text.StringBuilder();
        foreach (var c in keyName)
        {
            if (char.IsLetterOrDigit(c)) current.Append(c);
            else if (current.Length > 0)
            {
                tokens.Add(current.ToString());
                current.Clear();
            }
        }
        if (current.Length > 0) tokens.Add(current.ToString());
        tokens.RemoveAll(t => t.Length < 4 || GenericHandlerTokens.Contains(t));
        if (tokens.Count == 0) return null;

        var executables = AppPathExecutables.Value;
        foreach (var token in tokens)
        {
            if (executables.TryGetValue(token, out var exact)) return exact;
        }
        foreach (var token in tokens)
        {
            if (token.Length < 5) continue;
            foreach (var (baseName, executable) in executables)
            {
                if (baseName.Contains(token, StringComparison.OrdinalIgnoreCase)) return executable;
            }
        }
        return null;
    }

    private static bool IsSystemModule(string modulePath)
    {
        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        return !string.IsNullOrWhiteSpace(windows) &&
               modulePath.StartsWith(windows, StringComparison.OrdinalIgnoreCase);
    }

    private static readonly Dictionary<string, string?> NearbyExecutableCache = new(StringComparer.OrdinalIgnoreCase);

    private static string? FindNearbyExecutable(string modulePath)
    {
        var start = Path.GetDirectoryName(modulePath);
        if (string.IsNullOrEmpty(start)) return null;
        if (NearbyExecutableCache.TryGetValue(start, out var cached)) return cached;

        string? best = null;
        long bestSize = -1;
        var directory = start;
        for (var depth = 0; depth < 3 && !string.IsNullOrEmpty(directory); depth++, directory = Path.GetDirectoryName(directory))
        {
            foreach (var candidate in EnumerateCandidateExecutables(directory!))
            {
                long size;
                try { size = new FileInfo(candidate).Length; }
                catch { continue; }
                if (size <= bestSize) continue;
                bestSize = size;
                best = candidate;
            }
        }

        NearbyExecutableCache[start] = best;
        return best;
    }

    private static readonly string[] HelperExecutableMarkers =
    {
        "unins", "setup", "install", "update", "patch", "regpackage", "registration",
        "crash", "report", "helper", "service", "autorun"
    };

    private static IEnumerable<string> EnumerateCandidateExecutables(string directory)
    {
        string[] files;
        try { files = Directory.GetFiles(directory, "*.exe", SearchOption.TopDirectoryOnly); }
        catch { yield break; }

        foreach (var file in files)
        {
            var name = Path.GetFileNameWithoutExtension(file);
            if (HelperExecutableMarkers.Any(marker => name.Contains(marker, StringComparison.OrdinalIgnoreCase)))
                continue;
            yield return file;
        }
    }

    private static string? ExtractExecutablePath(string? command)
    {
        if (string.IsNullOrWhiteSpace(command)) return null;
        var text = Environment.ExpandEnvironmentVariables(command.Trim());
        string path;
        if (text.StartsWith("\"", StringComparison.Ordinal))
        {
            var end = text.IndexOf('"', 1);
            if (end < 0) return null;
            path = text[1..end];
        }
        else
        {
            var end = text.IndexOfAny(new[] { ' ', ',' });
            path = end < 0 ? text : text[..end];
        }

        path = path.Trim().Trim('"');
        if (path.Length == 0) return null;
        if (File.Exists(path)) return path;
        if (path.IndexOf('\\') < 0 && path.IndexOf('/') < 0)
        {
            var candidate = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), path);
            if (File.Exists(candidate)) return candidate;
            return FindOnPath(path);
        }
        return null;
    }

    private static bool IsMachineEntry(string hkcrPath)
    {
        try
        {
            var relative = StripHkcr(hkcrPath);
            using var key = Registry.LocalMachine.OpenSubKey($@"Software\Classes\{relative}");
            return key != null;
        }
        catch { return false; }
    }

    private static string StripHkcr(string path) =>
        path.StartsWith("HKEY_CLASSES_ROOT\\", StringComparison.OrdinalIgnoreCase)
            ? path["HKEY_CLASSES_ROOT\\".Length..]
            : path;

    private static void DeleteUserTree(string path)
    {
        try { Registry.CurrentUser.DeleteSubKeyTree(path, false); }
        catch (Exception ex) { AppLogger.Warn($"删除用户注册表项失败 {path}: {ex.Message}"); }
    }

    private static void DeleteMachineTree(string path)
    {
        try { Registry.ClassesRoot.DeleteSubKeyTree(StripHkcr(path), false); }
        catch (Exception ex) { AppLogger.Warn($"删除系统注册表项失败 {path}: {ex.Message}"); }
    }
}