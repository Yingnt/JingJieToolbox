using System.Runtime.InteropServices;
using System.Text;

namespace JingJie.Core.Services;

/// <summary>
/// Forwards command-line actions to the already-running instance, then exits.
/// This keeps right-click actions fast and avoids a second tray icon.
/// </summary>
public static class SingleInstanceBridge
{
    private const string ShowEventName = @"Local\JingJieToolbox.ShowWindow";
    private const string CommandEventName = @"Local\JingJieToolbox.Command";

    public static bool TrySendCommand(string command)
    {
        try
        {
            if (!EventWaitHandle.TryOpenExisting(ShowEventName, out var show)) return false;
            using (show)
            {
                if (!EventWaitHandle.TryOpenExisting(CommandEventName, out var cmd)) return false;
                using (cmd)
                {
                    // The command is stored in a tiny memory-mapped file to keep the event payload simple.
                    var path = Path.Combine(Path.GetTempPath(), "JingJieToolbox", "pending-command.txt");
                    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                    File.WriteAllText(path, command, Encoding.UTF8);
                    cmd.Set();
                    show.Set();
                    return true;
                }
            }
        }
        catch { return false; }
    }
}
