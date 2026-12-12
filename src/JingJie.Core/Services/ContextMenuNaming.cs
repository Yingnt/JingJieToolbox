using System.Text.RegularExpressions;
using JingJie.Core.Native;

namespace JingJie.Core.Services;

/// <summary>
/// Turns raw shell menu strings into the text a Chinese user expects.
/// Two layers, in this order:
/// 1. Resolve indirect resource strings ("@shell32.dll,-8506") through the shell
///    API, which returns the localized name Windows itself displays.
/// 2. Translate the remaining English names with a built-in dictionary, the same
///    idea as 火绒's context-menu manager, because many third-party handlers only
///    register English class names.
/// </summary>
internal static class ContextMenuNaming
{
    private static readonly Regex AcceleratorTail = new(@"\s*\(&\w\)\s*$", RegexOptions.Compiled);
    private static readonly Regex ExtraWhitespace = new(@"\s+", RegexOptions.Compiled);

    /// <summary>English display names and their Chinese counterparts.</summary>
    private static readonly Dictionary<string, string> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        // Shell built-ins.
        ["Open"] = "打开",
        ["explore"] = "浏览",
        ["Open with"] = "打开方式",
        ["Open With"] = "打开方式",
        ["Open With Context Menu Handler"] = "打开方式",
        ["Open With EncryptionMenu"] = "加密",
        ["Encryption Context Menu"] = "加密",
        ["Edit"] = "编辑",
        ["Play"] = "播放",
        ["Print"] = "打印",
        ["Share"] = "共享",
        ["Sharing"] = "共享",
        ["ModernSharing"] = "共享",
        ["Modern Sharing"] = "共享",
        ["Ribbon Modern Share Verb"] = "共享",
        ["Shell extensions for sharing"] = "共享",
        ["Taskband Pin"] = "固定到任务栏",
        ["Taskband Unpin"] = "从任务栏取消固定",
        ["Start Menu Pin"] = "固定到“开始”屏幕",
        ["Start Menu Unpin"] = "从“开始”屏幕取消固定",
        ["Offline Files"] = "脱机文件",
        ["客户端缓存 UI"] = "脱机文件",
        ["Previous Versions Property Page"] = "以前的版本",
        ["SlideshowContextMenu"] = "幻灯片放映",
        ["Desktop Slideshow"] = "桌面幻灯片",
        ["Restore previous versions"] = "还原以前的版本",
        ["Give access to"] = "授予访问权限",
        ["Include in library"] = "包含到库中",
        ["Send to"] = "发送到",
        ["Cut"] = "剪切",
        ["Copy"] = "复制",
        ["Paste"] = "粘贴",
        ["Create shortcut"] = "创建快捷方式",
        ["Delete"] = "删除",
        ["Rename"] = "重命名",
        ["Properties"] = "属性",
        ["Troubleshoot compatibility"] = "兼容性疑难解答",
        ["Scan with Microsoft Defender"] = "使用 Microsoft Defender 扫描",
        ["Cast to Device"] = "投射到设备",
        ["Rotate right"] = "向右旋转",
        ["Rotate left"] = "向左旋转",
        ["Set as desktop background"] = "设置为桌面背景",
        ["Edit with Paint"] = "使用“画图”编辑",
        ["Edit with Photos"] = "使用“照片”编辑",
        ["Create new"] = "新建",
        ["Add to archive"] = "添加到压缩文件",
        ["Extract Here"] = "解压到当前位置",
        ["Extract to"] = "解压到文件夹",
        ["Open in Windows Terminal"] = "在 Windows 终端中打开",
        ["Open Git GUI here"] = "在此处打开 Git GUI",
        ["Open Git Bash here"] = "在此处打开 Git Bash",
        ["Git GUI Here"] = "在此处打开 Git GUI",
        ["Git Bash Here"] = "在此处打开 Git Bash",
        ["Library Location"] = "包含到库中",
        ["Include in library"] = "包含到库中",
        ["Open in Terminal"] = "在终端中打开",
        ["Terminal"] = "终端",
        ["Pin to taskbar"] = "固定到任务栏",
        ["Pin to Start"] = "固定到“开始”屏幕",
        ["Unpin from taskbar"] = "从任务栏取消固定",
        ["Unpin from Start"] = "从“开始”屏幕取消固定",
        ["Add to Favorites"] = "添加到收藏夹",
        ["Ask Copilot"] = "询问 Copilot",
        ["Scan for hardware changes"] = "扫描检测硬件改动",
        ["Advanced security settings"] = "高级安全设置",
        ["removeproperties"] = "删除属性",
        ["find"] = "查找",
        ["Open With..."] = "打开方式",
        ["Give access to..."] = "授予访问权限",
        ["Restore previous versions..."] = "还原以前的版本",
        ["Send to..."] = "发送到",
    };

    /// <summary>Product fragments: handler class names rarely translate well on their own.</summary>
    private static readonly (string Token, string Label)[] Products =
    {
        ("baidunetdisk", "百度网盘"),
        ("yunshell", "百度网盘"),
        ("yun shell", "百度网盘"),
        ("bandiview", "BandiView"),
        ("bvshell", "BandiView"),
        ("bandizip", "Bandizip"),
        ("bdzshl", "Bandizip"),
        ("aabdzctx", "Bandizip"),
        ("quarkclouddrive", "夸克网盘"),
        ("kaspersky", "卡巴斯基"),
        ("cloudmusic", "网易云音乐"),
        ("netease", "网易云音乐"),
        ("wetype", "微信输入法"),
        ("lightningvine", "闪电藤"),
        ("hikbox", "HikBox"),
        ("ntqq", "QQ"),
        ("qq_shell", "QQ"),
        ("potplayer", "PotPlayer"),
        ("winrar", "WinRAR"),
        ("7-zip", "7-Zip"),
        ("everything", "Everything"),
        ("notepad", "记事本"),
        ("powershell", "PowerShell"),
    };

    /// <summary>
    /// Well-known handler classes whose registry name is missing or generic
    /// (Windows' own handlers often only carry a DLL description). Same idea as
    /// 火绒's GUID dictionary.
    /// </summary>
    private static readonly Dictionary<Guid, string> KnownHandlers = new()
    {
        [new Guid("D969A300-E7FF-11d0-A93B-00A0C90F2719")] = "新建",
        [new Guid("3D1975AF-48C6-4f8e-A182-BE0E08FA86A9")] = "NVIDIA 控制面板",
        [new Guid("09799AFB-AD67-11d1-ABCD-00C04FC30936")] = "打开方式",
        [new Guid("A470F8CF-A1E8-4f65-8335-227475AA5C46")] = "加密",
        [new Guid("e2bf9676-5f8f-435c-97eb-11607a5bedf7")] = "共享",
        [new Guid("f81e9010-6ea4-11ce-a7ff-00aa003ca9f6")] = "共享",
        [new Guid("474C98EE-CF3D-41f5-80E3-4AAB0AB04301")] = "脱机文件",
        [new Guid("90AA3A4E-1CBA-4233-B8BB-535773D48449")] = "固定到任务栏",
        [new Guid("a2a9545d-a0c2-42b4-9708-a0b2badd77c8")] = "固定到“开始”屏幕",
        [new Guid("596AB062-B4D2-4215-9F74-E9109B0A8153")] = "以前的版本",
        [new Guid("0bf754aa-c967-445c-ab3d-d8fda9bae7ef")] = "幻灯片放映",
        [new Guid("5B69A6B4-393B-459C-8EBB-214237A9E7AC")] = "Bandizip",
        [new Guid("470C0EBD-5D73-4D58-9CED-E91E22E23282")] = "固定到“开始”屏幕",
        [new Guid("F3D06E7C-1E45-4A26-847E-F9FCDEE59BE0")] = "复制文件路径",
        [new Guid("7BA4C740-9E81-11CF-99D3-00AA004AE837")] = "发送到",
        [new Guid("BB4CB47C-6258-4502-AC4C-AFA73AFB4319")] = "QQ",
    };

    public static string? KnownHandlerName(Guid guid) =>
        KnownHandlers.TryGetValue(guid, out var name) ? name : null;

    private static readonly string[] HandlerSuffixes =
    {
        " Context Menu Handler",
        " shell menu dll",
        " Shell Extension",
        " Shell Extensions",
        " ShellExt",
        " ContextMenu",
        " Handler",
        " Class",
    };

    /// <summary>Resolves "@dll,-id" references and returns the plain display text.</summary>
    public static string Clean(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "";
        var text = raw.Trim();
        if (text.StartsWith("@", StringComparison.Ordinal))
        {
            var resolved = NativeMethods.LoadIndirectString(text);
            if (resolved.Length == 0) return "";
            text = resolved;
        }

        text = text.Replace("\r", " ").Replace("\n", " ");
        var tab = text.IndexOf('\t');
        if (tab > 0) text = text[..tab];
        text = AcceleratorTail.Replace(text, "");
        // "Open Git Ba&sh here" is rendered without the ampersand by the shell;
        // "&&" is the escaped literal ampersand and must survive.
        if (text.Contains('&'))
        {
            const string placeholder = "\u0001";
            text = text.Replace("&&", placeholder).Replace("&", "").Replace(placeholder, "&");
        }
        text = ExtraWhitespace.Replace(text, " ").Trim();
        if (text.EndsWith("...", StringComparison.Ordinal)) text = text[..^3].TrimEnd();
        if (text.EndsWith("。", StringComparison.Ordinal) || text.EndsWith(".", StringComparison.Ordinal))
            text = text[..^1].TrimEnd();
        return text;
    }

    /// <summary>Maps a cleaned English name to Chinese; unknown names pass through.</summary>
    public static string Translate(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "";
        var text = Clean(name);
        if (text.Length == 0) return "";
        if (Names.TryGetValue(text, out var direct)) return direct;

        var stripped = StripHandlerSuffix(text);
        if (!string.Equals(stripped, text, StringComparison.Ordinal) &&
            Names.TryGetValue(stripped, out var suffixHit))
            return suffixHit;

        // Names Windows already localized often embed English brand words
        // ("在此处打开 Powershell 窗口"); leave those intact.
        if (ContainsCjk(text)) return text;

        foreach (var (token, label) in Products)
        {
            if (text.Contains(token, StringComparison.OrdinalIgnoreCase) ||
                stripped.Contains(token, StringComparison.OrdinalIgnoreCase))
                return label;
        }

        return text;
    }

    /// <summary>
    /// Picks the best of the handler's own name and its module description.
    /// A dictionary hit always wins; otherwise a Chinese description is
    /// preferred over an English class name (Windows' own DLLs often carry
    /// localized descriptions while their CLSID name stays English).
    /// </summary>
    public static string Choose(string? primary, string? description)
    {
        var main = Clean(primary);
        var desc = Clean(description);
        var translated = Translate(main);
        if (translated.Length > 0 && !string.Equals(translated, main, StringComparison.OrdinalIgnoreCase))
            return translated;
        if (ContainsCjk(main)) return main;
        var translatedDesc = Translate(desc);
        if (translatedDesc.Length > 0 && !string.Equals(translatedDesc, desc, StringComparison.OrdinalIgnoreCase))
            return translatedDesc;
        if (ContainsCjk(desc)) return desc;
        if (main.Length > 0) return main;
        return translatedDesc.Length > 0 ? translatedDesc : desc;
    }

    public static bool ContainsCjk(string? text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        foreach (var c in text)
        {
            if (c >= '\u2E80' && c <= '\u9FFF') return true;
            if (c >= '\uF900' && c <= '\uFAFF') return true;
            if (c >= '\u3000' && c <= '\u303F') return true;
            if (c >= '\uFF00' && c <= '\uFFEF') return true;
        }
        return false;
    }

    private static string StripHandlerSuffix(string text)
    {
        foreach (var suffix in HandlerSuffixes)
        {
            if (text.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                return text[..^suffix.Length].Trim();
        }
        return text;
    }
}