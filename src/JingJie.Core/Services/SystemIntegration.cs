using System.Diagnostics;
using System.Text;
using System.Text.Json;
using JingJie.Core.Infrastructure;
using JingJie.Core.Models;

namespace JingJie.Core.Services;

public sealed class AutoStartService
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "JingJieToolbox";

    public bool IsEnabled()
    {
        using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(ValueName) != null;
    }

    public void SetEnabled(bool enabled)
    {
        using var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunKey);
        if (key == null) return;
        if (enabled)
            key.SetValue(ValueName, $"\"{AppPaths.ExecutablePath}\" --background");
        else
            key.DeleteValue(ValueName, false);
    }

    /// <summary>
    /// Rewrites the Run value when it points somewhere else. Without this an entry
    /// created by the installer (or by an older copy) keeps a dead path and Windows
    /// shows a "file not found" error at every sign-in.
    /// </summary>
    public bool EnsurePathUpToDate()
    {
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
            if (key?.GetValue(ValueName) is not string current) return false;
            var expected = $"\"{AppPaths.ExecutablePath}\" --background";
            if (string.Equals(current.Trim(), expected, StringComparison.OrdinalIgnoreCase)) return false;
            key.SetValue(ValueName, expected);
            AppLogger.Info("开机启动项路径已修正");
            return true;
        }
        catch (Exception ex)
        {
            AppLogger.Warn("修正开机启动项失败: " + ex.Message);
            return false;
        }
    }
}

public sealed class ElevatedHelper
{
    public static bool IsElevated()
    {
        try
        {
            using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
            var principal = new System.Security.Principal.WindowsPrincipal(identity);
            return principal.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
        }
        catch { return false; }
    }

    public static bool RunElevated(ElevatedRequest request, out string? error)
    {
        error = null;
        try
        {
            var requestFile = Path.Combine(AppPaths.TempDirectory, $"req-{Guid.NewGuid():N}.json");
            var resultFile = Path.Combine(AppPaths.TempDirectory, $"res-{Guid.NewGuid():N}.json");
            request.ResultFile = resultFile;
            File.WriteAllText(requestFile, JsonDefaults.Serialize(request), Encoding.UTF8);

            var psi = new ProcessStartInfo
            {
                FileName = AppPaths.ExecutablePath,
                Arguments = $"--elevated \"{requestFile}\"",
                UseShellExecute = true,
                Verb = "runas",
                WindowStyle = ProcessWindowStyle.Hidden
            };
            using var process = Process.Start(psi);
            if (process == null) { error = "无法启动管理员进程"; return false; }
            process.WaitForExit(120000);
            if (File.Exists(resultFile))
            {
                var result = JsonDefaults.Deserialize<ElevatedResult>(File.ReadAllText(resultFile));
                try { File.Delete(resultFile); File.Delete(requestFile); } catch { }
                if (result == null) { error = "管理员进程未返回结果"; return false; }
                if (!result.Success) error = result.Message ?? "操作失败";
                return result.Success;
            }
            error = "管理员进程未返回结果（可能被取消）";
            return false;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    public static int RunElevatedRequest(string requestFile)
    {
        ElevatedResult result;
        try
        {
            var request = JsonDefaults.Deserialize<ElevatedRequest>(File.ReadAllText(requestFile));
            if (request == null) throw new InvalidOperationException("请求为空");
            result = Execute(request);
        }
        catch (Exception ex)
        {
            result = new ElevatedResult { Success = false, Message = ex.Message };
        }

        try
        {
            var path = requestFile;
            var req = JsonDefaults.Deserialize<ElevatedRequest>(File.ReadAllText(path));
            if (!string.IsNullOrWhiteSpace(req?.ResultFile))
                File.WriteAllText(req.ResultFile, JsonDefaults.Serialize(result), Encoding.UTF8);
        }
        catch { }
        return result.Success ? 0 : 1;
    }

    private static ElevatedResult Execute(ElevatedRequest request)
    {
        try
        {
            switch (request.Operation)
            {
                case "shred":
                {
                    var paths = request.Paths ?? (request.Path != null ? new List<string> { request.Path } : new());
                    var options = new ShredOptions { Passes = request.Passes, AutoUnlock = request.AutoUnlock };
                    var service = new ShredderService();
                    var result = service.ShredAsync(paths, options).GetAwaiter().GetResult();
                    return new ElevatedResult { Success = result.Success, Message = result.Error };
                }
                case "unlock":
                {
                    var paths = request.Paths ?? (request.Path != null ? new List<string> { request.Path } : new());
                    var service = new RestartManagerService();
                    var pids = service.FindLockingProcesses(paths).Select(x => x.ProcessId).ToList();
                    if (request.Pids is { Count: > 0 }) pids = request.Pids;
                    var messages = service.TerminateProcesses(pids);
                    return new ElevatedResult { Success = true, Message = string.Join("；", messages) };
                }
                case "contextmenu":
                {
                    var service = new ContextMenuService();
                    if (request.Payload == "enable") service.EnableIntegration();
                    else if (request.Payload == "disable") service.DisableIntegration();
                    else if (request.Payload == "shred-enable") service.EnableShredMenu(true);
                    else if (request.Payload == "shred-disable") service.EnableShredMenu(false);
                    else if (request.Payload == "unlock-enable") service.EnableUnlockMenu(true);
                    else if (request.Payload == "unlock-disable") service.EnableUnlockMenu(false);
                    else if (request.Payload?.StartsWith("items:", StringComparison.Ordinal) == true)
                    {
                        var payloads = JsonSerializer.Deserialize<List<MenuItemPayload>>(request.Payload["items:".Length..]);
                        if (payloads == null || payloads.Count == 0) throw new InvalidOperationException("参数不完整");
                        foreach (var payload in payloads)
                        {
                            service.SetVisibleMachine(new ContextMenuItemInfo
                            {
                                Kind = payload.Kind == (int)ContextMenuItemKind.ShellExtension
                                    ? ContextMenuItemKind.ShellExtension
                                    : ContextMenuItemKind.Verb,
                                RegistryPath = payload.Path,
                                KeyName = payload.Path.Split('\\').Last(),
                                Guid = payload.Guid
                            }, request.AutoUnlock);
                        }
                    }
                    else if (request.Payload?.StartsWith("visible:") == true)
                    {
                        var parts = request.Payload.Split('|');
                        if (parts.Length < 3) throw new InvalidOperationException("参数不完整");
                        var item = new ContextMenuItemInfo
                        {
                            Kind = parts[1] == "shellextension" ? ContextMenuItemKind.ShellExtension : ContextMenuItemKind.Verb,
                            RegistryPath = parts[2],
                            KeyName = parts[2].Split('\\').Last(),
                            Guid = parts.Length > 3 ? parts[3] : null
                        };
                        service.SetVisibleMachine(item, request.AutoUnlock);
                    }
                    return new ElevatedResult { Success = true };
                }
                default:
                    return new ElevatedResult { Success = false, Message = "未知操作" };
            }
        }
        catch (Exception ex)
        {
            AppLogger.Error("管理员操作失败", ex);
            return new ElevatedResult { Success = false, Message = ex.Message };
        }
    }
}

internal sealed class MenuItemPayload
{
    public int Kind { get; set; }
    public string Path { get; set; } = "";
    public string? Guid { get; set; }
}
