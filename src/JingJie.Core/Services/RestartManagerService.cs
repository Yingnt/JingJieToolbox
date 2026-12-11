using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using JingJie.Core.Infrastructure;
using JingJie.Core.Models;
using JingJie.Core.Native;

namespace JingJie.Core.Services;

public sealed class RestartManagerService
{
    private const int ERROR_MORE_DATA = 234;
    private const int ERROR_SUCCESS = 0;
    private const int CCH_RM_SESSION_KEY = 32;

    public IReadOnlyList<LockingProcessInfo> FindLockingProcesses(IEnumerable<string> paths)
    {
        var files = ExpandFiles(paths).ToArray();
        if (files.Length == 0) return Array.Empty<LockingProcessInfo>();

        uint session = 0;
        var key = new StringBuilder(CCH_RM_SESSION_KEY + 1);
        var result = new List<LockingProcessInfo>();
        try
        {
            var rv = NativeMethods.RmStartSession(out session, 0, key);
            if (rv != ERROR_SUCCESS) throw new InvalidOperationException($"无法启动 Restart Manager 会话（错误 {rv}）");

            rv = NativeMethods.RmRegisterResources(session, (uint)files.Length, files, 0, null, 0, null);
            if (rv != ERROR_SUCCESS) throw new InvalidOperationException($"无法注册文件资源（错误 {rv}）");

            uint needed = 0, count = 0, reasons = 0;
            rv = NativeMethods.RmGetList(session, out needed, ref count, null, out reasons);
            if (rv == ERROR_MORE_DATA)
            {
                count = needed;
                var infos = new NativeMethods.RM_PROCESS_INFO[count];
                rv = NativeMethods.RmGetList(session, out needed, ref count, infos, out reasons);
                if (rv == ERROR_SUCCESS)
                {
                    for (var i = 0; i < count; i++)
                    {
                        var info = ToInfo(infos[i]);
                        if (info != null) result.Add(info);
                    }
                }
            }
            else if (rv != ERROR_SUCCESS)
            {
                throw new InvalidOperationException($"无法读取占用进程（错误 {rv}）");
            }
        }
        catch (Exception ex)
        {
            AppLogger.Warn("Restart Manager 查询失败: " + ex.Message);
            throw;
        }
        finally
        {
            if (session != 0) NativeMethods.RmEndSession(session);
        }

        return result
            .GroupBy(x => x.ProcessId)
            .Select(g => g.First())
            .OrderByDescending(x => x.IsCritical)
            .ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public IReadOnlyList<string> TerminateProcesses(IEnumerable<int> pids, bool includeServices = false)
    {
        var messages = new List<string>();
        foreach (var pid in pids.Distinct())
        {
            if (pid <= 4 || pid == Environment.ProcessId)
            {
                messages.Add($"PID {pid}：系统或自身进程，已跳过");
                continue;
            }

            try
            {
                using var process = Process.GetProcessById(pid);
                var name = process.ProcessName;
                if (!process.CloseMainWindow())
                {
                    process.Kill(entireProcessTree: true);
                    if (!process.WaitForExit(2500)) messages.Add($"{name}（PID {pid}）：已请求结束");
                    else messages.Add($"{name}（PID {pid}）：已结束");
                }
                else
                {
                    if (!process.WaitForExit(2500))
                    {
                        process.Kill(entireProcessTree: true);
                        messages.Add($"{name}（PID {pid}）：未响应关闭请求，已强制结束");
                    }
                    else messages.Add($"{name}（PID {pid}）：已关闭");
                }
            }
            catch (Exception ex)
            {
                messages.Add($"PID {pid}：结束失败 - {ex.Message}");
            }
        }
        return messages;
    }

    private static LockingProcessInfo? ToInfo(NativeMethods.RM_PROCESS_INFO raw)
    {
        var pid = raw.Process.dwProcessId;
        if (pid <= 0) return null;

        string name = raw.strAppName ?? "";
        string path = "";
        string description = "";
        try
        {
            using var process = Process.GetProcessById(pid);
            if (string.IsNullOrWhiteSpace(name)) name = process.ProcessName;
            try { path = process.MainModule?.FileName ?? ""; } catch { }
            if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
            {
                try { description = FileVersionInfo.GetVersionInfo(path).FileDescription ?? ""; } catch { }
            }
        }
        catch { }

        var isCritical = raw.ApplicationType == NativeMethods.RM_APP_TYPE.RmCritical;
        var isSystem = isCritical || raw.ApplicationType is NativeMethods.RM_APP_TYPE.RmService or NativeMethods.RM_APP_TYPE.RmExplorer || pid <= 4;
        return new LockingProcessInfo
        {
            ProcessId = pid,
            Name = string.IsNullOrWhiteSpace(name) ? $"进程 {pid}" : name,
            Path = path,
            Description = description,
            Restartable = raw.bRestartable,
            IsCritical = isCritical,
            IsSystem = isSystem
        };
    }

    private static IEnumerable<string> ExpandFiles(IEnumerable<string> paths)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in paths.Where(p => !string.IsNullOrWhiteSpace(p)))
        {
            if (File.Exists(path))
            {
                var full = Path.GetFullPath(path);
                if (seen.Add(full)) yield return full;
            }
            else if (Directory.Exists(path))
            {
                IEnumerable<string> files;
                try
                {
                    files = Directory.EnumerateFiles(path, "*", new EnumerationOptions
                    {
                        RecurseSubdirectories = true,
                        IgnoreInaccessible = true,
                        AttributesToSkip = FileAttributes.ReparsePoint
                    });
                }
                catch
                {
                    files = Array.Empty<string>();
                }
                foreach (var file in files)
                {
                    var full = Path.GetFullPath(file);
                    if (seen.Add(full)) yield return full;
                }
            }
        }
    }
}
