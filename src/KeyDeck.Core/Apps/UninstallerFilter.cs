namespace KeyDeck.Core.Apps;

/// <summary>
/// Filters uninstaller shortcuts/executables using the same naming conventions as Flow Launcher.
/// </summary>
public static class UninstallerFilter
{
    static readonly HashSet<string> s_exactExecutableNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "uninst.exe",
        "unins000.exe",
        "uninst000.exe",
        "uninstall.exe",
    };

    static readonly string[] s_prefixes =
    [
        "uninstall", // en
        "卸载",      // zh-cn
        "卸載",      // zh-tw
        "видалити",  // uk-UA
        "удалить",   // ru
        "désinstaller", // fr
        "アンインストール", // ja
        "deïnstalleren", // nl
        "odinstaluj", // pl
        "afinstallere", // da
        "deinstallieren", // de
        "삭제",      // ko
        "деинсталирај", // sr
        "desinstalar", // pt/pt-br/es
        "disinstallare", // it
        "avinstallere", // nb-NO
        "odinštalovať", // sk
        "kaldır",    // tr
        "odinstalovat", // cs
        "إلغاء التثبيت", // ar
        "gỡ bỏ",     // vi-vn
        "הסרה",      // he
    ];

    public static bool IsUninstaller(string? pathOrFileName)
    {
        if (string.IsNullOrWhiteSpace(pathOrFileName)) return false;

        string fileName = Path.GetFileName(pathOrFileName);
        if (string.IsNullOrEmpty(fileName)) return false;

        string extension = Path.GetExtension(fileName);
        if (extension.Equals(".exe", StringComparison.OrdinalIgnoreCase))
        {
            if (s_exactExecutableNames.Contains(fileName)) return true;
            return HasUninstallerPrefix(fileName);
        }

        if (extension.Equals(".lnk", StringComparison.OrdinalIgnoreCase))
            return HasUninstallerPrefix(fileName);

        return false;
    }

    static bool HasUninstallerPrefix(string fileName)
    {
        foreach (string prefix in s_prefixes)
        {
            if (fileName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }
}
