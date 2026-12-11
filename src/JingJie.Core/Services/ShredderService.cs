using System.Diagnostics;
using System.Security.Cryptography;
using JingJie.Core.Infrastructure;
using JingJie.Core.Models;

namespace JingJie.Core.Services;

public sealed class ShredderService
{
    private const int BufferSize = 1024 * 1024;

    public async Task<ShredResult> ShredAsync(IReadOnlyList<string> paths, ShredOptions options,
        IProgress<ShredProgress>? progress = null, CancellationToken cancellationToken = default)
    {
        var files = new List<FileInfo>();
        var directories = new List<DirectoryInfo>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var roots = new List<string>();

        foreach (var raw in paths.Where(p => !string.IsNullOrWhiteSpace(p)))
        {
            var path = Path.GetFullPath(raw.Trim().Trim('"'));
            if (!seen.Add(path)) continue;
            if (File.Exists(path))
            {
                var fi = new FileInfo(path);
                files.Add(fi);
                roots.Add(path);
            }
            else if (Directory.Exists(path))
            {
                roots.Add(path);
                var di = new DirectoryInfo(path);
                directories.Add(di);
                try
                {
                    var entries = di.EnumerateFileSystemInfos("*", new EnumerationOptions
                    {
                        RecurseSubdirectories = true,
                        IgnoreInaccessible = true,
                        AttributesToSkip = FileAttributes.ReparsePoint
                    });
                    foreach (var entry in entries)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        if (entry is FileInfo file)
                        {
                            if (seen.Add(file.FullName)) files.Add(file);
                        }
                        else if (entry is DirectoryInfo dir)
                        {
                            directories.Add(dir);
                        }
                    }
                }
                catch (Exception ex)
                {
                    AppLogger.Warn($"枚举目录失败 {path}: {ex.Message}");
                }
            }
            else
            {
                return new ShredResult { Path = path, Success = false, Error = "文件或文件夹不存在" };
            }
        }

        if (files.Count == 0 && directories.Count == 0)
            return new ShredResult { Success = false, Error = "没有可粉碎的文件" };

        var totalBytes = files.Sum(f => SafeLength(f));
        long processed = 0;
        var processedFiles = 0;
        var lastReport = 0L;
        var totalPasses = Math.Clamp(options.Passes, 1, 7);

        void Report(string stage, string currentPath, int pass)
        {
            progress?.Report(new ShredProgress
            {
                TotalBytes = totalBytes,
                ProcessedBytes = processed,
                TotalFiles = files.Count,
                ProcessedFiles = processedFiles,
                CurrentPath = currentPath,
                CurrentPass = pass,
                TotalPasses = totalPasses,
                Stage = stage
            });
        }

        Report("准备中", "", 1);

        foreach (var file in files)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var path = file.FullName;
            try
            {
                if (!File.Exists(path)) continue;
                var length = SafeLength(file);
                ClearReadOnly(path);

                for (var pass = 1; pass <= totalPasses; pass++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    Report($"覆写第 {pass}/{totalPasses} 遍", path, pass);
                    await OverwriteFileAsync(path, length, pass, bytes =>
                    {
                        processed += bytes;
                        var now = Environment.TickCount64;
                        if (now - lastReport > 120)
                        {
                            lastReport = now;
                            Report($"覆写第 {pass}/{totalPasses} 遍", path, pass);
                        }
                    }, cancellationToken).ConfigureAwait(false);
                }

                var renamed = TryRename(path);
                if (renamed != null && File.Exists(renamed))
                {
                    File.SetAttributes(renamed, FileAttributes.Normal);
                    File.Delete(renamed);
                }
                else
                {
                    File.SetAttributes(path, FileAttributes.Normal);
                    File.Delete(path);
                }
                processedFiles++;
                processed += 0;
                Report("已粉碎", path, totalPasses);
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                AppLogger.Warn($"粉碎失败 {path}: {ex.Message}");
                return new ShredResult { Path = path, Success = false, Error = ex.Message };
            }
        }

        foreach (var dir in directories.OrderByDescending(d => d.FullName.Length))
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                if (dir.Exists) dir.Delete(true);
            }
            catch (Exception ex)
            {
                AppLogger.Warn($"删除目录失败 {dir.FullName}: {ex.Message}");
            }
        }

        Report("完成", "", totalPasses);
        return new ShredResult { Path = string.Join("; ", roots), Success = true, ProcessedFiles = processedFiles, ProcessedBytes = processed };
    }

    private static async Task OverwriteFileAsync(string path, long length, int pass, Action<long> onBytes,
        CancellationToken token)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.None,
            BufferSize, FileOptions.SequentialScan);
        stream.Position = 0;
        var buffer = new byte[BufferSize];
        long remaining = length;
        while (remaining > 0)
        {
            token.ThrowIfCancellationRequested();
            var chunk = (int)Math.Min(buffer.Length, remaining);
            RandomNumberGenerator.Fill(buffer.AsSpan(0, chunk));
            // The final pass leaves a recognizable marker so partially overwritten files are not silently valid.
            if (pass == 1 && remaining <= chunk)
            {
                for (var i = 0; i < Math.Min(16, chunk); i++) buffer[i] = (byte)(0xA5 ^ i);
            }
            await stream.WriteAsync(buffer.AsMemory(0, chunk), token).ConfigureAwait(false);
            remaining -= chunk;
            onBytes(chunk);
        }
        await stream.FlushAsync(token).ConfigureAwait(false);
        stream.Flush(true);
    }

    private static long SafeLength(FileInfo file)
    {
        try { return file.Length; } catch { return 0; }
    }

    private static void ClearReadOnly(string path)
    {
        try
        {
            var attrs = File.GetAttributes(path);
            if ((attrs & FileAttributes.ReadOnly) != 0)
                File.SetAttributes(path, attrs & ~FileAttributes.ReadOnly);
        }
        catch { }
    }

    private static string? TryRename(string path)
    {
        try
        {
            var dir = Path.GetDirectoryName(path);
            if (string.IsNullOrEmpty(dir)) return null;
            var newName = Convert.ToHexString(RandomNumberGenerator.GetBytes(8)).ToLowerInvariant() + ".tmp";
            var target = Path.Combine(dir, newName);
            File.Move(path, target, true);
            return target;
        }
        catch { return null; }
    }
}
