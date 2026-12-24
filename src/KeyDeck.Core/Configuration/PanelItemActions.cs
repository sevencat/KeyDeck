using System.Diagnostics;

namespace KeyDeck.Core.Configuration;

/// <summary>Shell actions offered by the panel cell context menu ("打开所在文件夹").</summary>
public static class PanelItemActions
{
    public static bool TryCreateOpenFolderStartInfo(
        ShortcutItem? item,
        out ProcessStartInfo? startInfo,
        out string? error)
    {
        startInfo = null;
        error = null;
        if (item is null)
        {
            error = "无效的格子";
            return false;
        }
        if (item.Kind != PanelItemKind.App)
        {
            error = "只有应用程序格子可以打开所在文件夹";
            return false;
        }

        string path = (item.TargetPath ?? string.Empty).Trim().Trim('"').Trim();
        if (path.Length == 0)
        {
            error = "未设置文件名";
            return false;
        }

        string? folder;
        bool selectTarget = false;
        if (Directory.Exists(path))
        {
            folder = path;
        }
        else if (File.Exists(path))
        {
            folder = Path.GetDirectoryName(path);
            selectTarget = true;
        }
        else
        {
            folder = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(folder) && !Directory.Exists(folder))
                folder = null;
        }

        if (string.IsNullOrEmpty(folder))
        {
            error = $"文件或文件夹不存在：{path}";
            return false;
        }

        var info = new ProcessStartInfo
        {
            FileName = "explorer.exe",
            UseShellExecute = true,
        };
        info.Arguments = selectTarget
            ? $"/select,\"{path}\""
            : $"\"{folder}\"";
        startInfo = info;
        return true;
    }
}
