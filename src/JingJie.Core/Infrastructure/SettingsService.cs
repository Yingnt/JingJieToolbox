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
