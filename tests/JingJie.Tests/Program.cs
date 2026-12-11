using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using JingJie.Core.Infrastructure;
using JingJie.Core.Models;
using JingJie.Core.Services;

var failures = new List<string>();
void Check(bool condition, string name)
{
    Console.WriteLine((condition ? "[PASS] " : "[FAIL] ") + name);
    if (!condition) failures.Add(name);
}

Console.WriteLine("== 净界工具箱核心冒烟测试 ==");
Console.WriteLine($"数据目录: {AppPaths.DataDirectory}");

var settings = new SettingsService();
Check(settings.Current != null, "设置加载");
Check(settings.Current.PopupBlockRecords != null, "弹窗拦截记录可持久化");
using (var popupService = new PopupProtectionService(settings))
{
    popupService.Start();
    Check(popupService.IsRunning, "弹窗防护服务可启动");
    Check(popupService.ActiveHookCount >= 2, "WinEvent 实时钩子已安装");
}
var rule = new PopupRule { Name = "test", ProcessName = "demo.exe", TitleContains = "活动" };
Check(rule.Matches(new PopupWindowInfo { ProcessName = "DEMO.EXE", Title = "限时活动" }), "弹窗规则匹配（大小写不敏感）");
Check(!rule.Matches(new PopupWindowInfo { ProcessName = "other.exe", Title = "限时活动" }), "弹窗规则拒绝错误进程");

var ctx = new ContextMenuService();
var fileItems = ctx.LoadScene(ContextMenuScene.File);
Console.WriteLine($"文件右键菜单项数量: {fileItems.Count}");
Check(fileItems.Count > 0, "文件右键菜单可枚举");

// A synthetic per-user verb verifies hide/restore without touching another
// application's real context-menu entry.
const string TestVerb = "ZZJingJieSmokeTestVerb";
const string TestVerbPath = @"Software\Classes\*\shell\" + TestVerb;
try {
    Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(TestVerbPath, false);
    using (var testKey = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(TestVerbPath, true))
    {
        testKey.SetValue("", "净界测试菜单");
        using var testCommand = testKey.CreateSubKey("command");
        testCommand.SetValue("", "notepad.exe");
    }
    var testItem = ctx.LoadScene(ContextMenuScene.File).FirstOrDefault(x => x.KeyName == TestVerb);
    Check(testItem != null, "测试右键菜单项可枚举");
    if (testItem != null)
    {
        ctx.SetVisible(testItem, false);
        using (var hidden = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(TestVerbPath))
            Check(hidden?.GetValue("LegacyDisable") != null, "右键菜单项可隐藏");
        var hiddenItem = ctx.LoadScene(ContextMenuScene.File).FirstOrDefault(x => x.KeyName == TestVerb);
        Check(hiddenItem != null && !hiddenItem.IsVisible, "隐藏状态可读回");
        if (hiddenItem != null) ctx.SetVisible(hiddenItem, true);
        using (var restored = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(TestVerbPath))
        {
            Check(restored?.GetValue("LegacyDisable") == null, "右键菜单项可恢复");
            Check(restored?.OpenSubKey("command") != null, "恢复时保留用户原有命令");
        }
    }
}
finally
{
    Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(TestVerbPath, false);
}
var folderItems = ctx.LoadScene(ContextMenuScene.Folder);
Console.WriteLine($"文件夹右键菜单项数量: {folderItems.Count}");
Check(folderItems.Count > 0, "文件夹右键菜单可枚举");

var tempDir = Path.Combine(AppPaths.TempDirectory, "test-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(tempDir);
var target = Path.Combine(tempDir, "locked.bin");
await File.WriteAllBytesAsync(target, Enumerable.Range(0, 1024 * 256).Select(i => (byte)(i % 251)).ToArray());

var rm = new RestartManagerService();
var lockers = rm.FindLockingProcesses(new[] { target });
Console.WriteLine($"占用进程数量: {lockers.Count}");

var shredder = new ShredderService();
var progressCount = 0;
var progress = new Progress<ShredProgress>(_ => Interlocked.Increment(ref progressCount));
var result = await shredder.ShredAsync(new[] { target }, new ShredOptions { Passes = 1 }, progress);
Check(result.Success, "单文件粉碎成功");
Check(!File.Exists(target), "粉碎后文件已删除");
Check(result.ProcessedFiles == 1, "粉碎结果包含文件数量");
Check(result.ProcessedBytes > 0, "粉碎结果包含处理字节数");

var folder = Path.Combine(tempDir, "folder");
Directory.CreateDirectory(folder);
for (var i = 0; i < 4; i++) await File.WriteAllTextAsync(Path.Combine(folder, $"f{i}.txt"), new string('x', 5000));
var folderResult = await shredder.ShredAsync(new[] { folder }, new ShredOptions { Passes = 1 });
Check(folderResult.Success && !Directory.Exists(folder), "文件夹递归粉碎成功");

var heldPath = Path.Combine(tempDir, "held.txt");
await File.WriteAllTextAsync(heldPath, "locked content");
using (var holder = new FileStream(heldPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
{
    var held = rm.FindLockingProcesses(new[] { heldPath });
    Check(held.Any(p => p.ProcessId == Environment.ProcessId), "Restart Manager 识别占用进程");
}

// Terminating an ordinary helper process is the last stage of the unlock flow.
using (var victim = Process.Start(new ProcessStartInfo
{
    FileName = "powershell.exe",
    Arguments = "-NoProfile -WindowStyle Hidden -Command \"Start-Sleep -Seconds 30\"",
    UseShellExecute = false,
    CreateNoWindow = true
}))
{
    Check(victim != null && !victim.HasExited, "可启动占用测试进程");
    if (victim != null)
    {
        var terminateMessages = rm.TerminateProcesses(new[] { victim.Id });
        Check(victim.WaitForExit(3000), "普通占用进程可结束");
        Check(terminateMessages.Count > 0, "结束进程返回结果说明");
    }
}

Console.WriteLine();
if (failures.Count == 0)
{
    Console.WriteLine("ALL TESTS PASSED");
    return 0;
}
Console.WriteLine("FAILED: " + string.Join(", ", failures));
return 1;
