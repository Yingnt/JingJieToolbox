using JingJie.Core.Models;

namespace JingJie.Core.Infrastructure;

public sealed class SettingsService
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private AppSettings _current;

    public SettingsService()
    {
        AppPaths.EnsureCreated();
        _current = Load();
    }

    public AppSettings Current => _current;

    public event EventHandler? Changed;

    private static AppSettings Load()
    {
        try
        {
            if (File.Exists(AppPaths.SettingsFile))
            {
                var json = File.ReadAllText(AppPaths.SettingsFile);
                var settings = JsonDefaults.Deserialize<AppSettings>(json);
                if (settings != null)
                {
                    MigrateContextMenuFlags(json, settings);
                    settings.PopupRules ??= new();
                    settings.PopupAllowList ??= new();
                    settings.PopupBlockRecords ??= new();
                    return settings;
                }
            }
        }
        catch (Exception ex)
        {
            AppLogger.Error("读取设置失败，使用默认设置", ex);
        }
        return new AppSettings();
    }

    /// <summary>
    /// 1.0.0 stored a single "context menu integration" switch. Upgrading must not
    /// silently re-enable the entries a user had turned off, so the two new
    /// per-entry flags inherit the old value when they are absent from the file.
    /// </summary>
    private static void MigrateContextMenuFlags(string json, AppSettings settings)
    {
        using var document = System.Text.Json.JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind != System.Text.Json.JsonValueKind.Object) return;
        var hasShred = root.TryGetProperty("shredContextMenuEnabled", out _);
        var hasUnlock = root.TryGetProperty("unlockContextMenuEnabled", out _);
        if (hasShred && hasUnlock) return;
        if (!root.TryGetProperty("contextMenuIntegrationEnabled", out var legacy) ||
            legacy.ValueKind is not (System.Text.Json.JsonValueKind.True or System.Text.Json.JsonValueKind.False))
            return;
        var enabled = legacy.GetBoolean();
        if (!hasShred) settings.ShredContextMenuEnabled = enabled;
        if (!hasUnlock) settings.UnlockContextMenuEnabled = enabled;
        AppLogger.Info($"设置已迁移：右键入口 = {(enabled ? "启用" : "停用")}");
    }

    public async Task SaveAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            AppPaths.EnsureCreated();
            var json = JsonDefaults.Serialize(_current);
            var tmp = AppPaths.SettingsFile + ".tmp";
            await File.WriteAllTextAsync(tmp, json).ConfigureAwait(false);
            File.Move(tmp, AppPaths.SettingsFile, true);
            Changed?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            AppLogger.Error("保存设置失败", ex);
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Replace(AppSettings settings)
    {
        _current = settings;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
