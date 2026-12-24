using System.Globalization;
using System.Text;

namespace KeyDeck.Core.Configuration;

/// <summary>Outcome of importing a CLaunch.ini file into a KeyDeck right-side panel.</summary>
public sealed class CLaunchImportResult
{
    public CLaunchImportResult(
        PanelConfig panel,
        int tabCount,
        int itemCount,
        IReadOnlyList<string> skipped,
        string sourceName)
    {
        Panel = panel ?? throw new ArgumentNullException(nameof(panel));
        TabCount = tabCount;
        ItemCount = itemCount;
        Skipped = skipped ?? [];
        SourceName = string.IsNullOrWhiteSpace(sourceName) ? "CLaunch.ini" : sourceName;
    }

    public PanelConfig Panel { get; }

    public int TabCount { get; }

    public int ItemCount { get; }

    /// <summary>Human-readable descriptions of skipped CLaunch buttons or truncated overflow items.</summary>
    public IReadOnlyList<string> Skipped { get; }

    public string SourceName { get; }

    public string Summary
    {
        get
        {
            string text = $"已从 {SourceName} 导入 {TabCount} 个分组、{ItemCount} 个格子";
            if (Skipped.Count > 0)
            {
                const int shown = 5;
                string detail = string.Join("、", Skipped.Take(shown));
                if (Skipped.Count > shown)
                    detail += $" 等共 {Skipped.Count} 项";
                text += $"；跳过 {Skipped.Count} 项：{detail}";
            }
            return text + "，已覆盖当前面板。";
        }
    }
}

/// <summary>
/// Imports a CLaunch configuration file (CLaunch.ini) into a KeyDeck <see cref="PanelConfig"/>.
/// Pages (<c>[PageNNN]</c>) become tabs and their buttons (<c>[BtnNNN]</c>) become launch cells.
/// </summary>
public static class CLaunchIniImporter
{
    public const string DefaultDirectory = @"D:\system\claunch\Data";
    public const string DefaultFileName = "CLaunch.ini";

    sealed class PageBuilder
    {
        public string Name = string.Empty;
        public List<ButtonBuilder> Buttons = [];
    }

    sealed class ButtonBuilder
    {
        public int Order;
        public Dictionary<string, string> Values = new(StringComparer.OrdinalIgnoreCase);

        public string? Get(string key) =>
            Values.TryGetValue(key, out string? value) && !string.IsNullOrWhiteSpace(value)
                ? value.Trim()
                : null;
    }

    /// <summary>Returns the existing default CLaunch.ini path, or null when none of the well-known locations exists.</summary>
    public static string? FindDefaultIniPath()
    {
        string[] candidates =
        [
            Path.Combine(DefaultDirectory, DefaultFileName),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CLaunch", DefaultFileName),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CLaunch", DefaultFileName),
        ];
        foreach (string candidate in candidates)
        {
            try
            {
                if (File.Exists(candidate))
                    return candidate;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
            }
        }
        return null;
    }

    public static CLaunchImportResult ImportFile(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new ArgumentException("未指定 CLaunch.ini 路径。", nameof(path));

        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(path.Trim().Trim('"').Trim());
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            throw new InvalidDataException($"路径格式无效：{path}", ex);
        }
        if (!File.Exists(fullPath))
            throw new FileNotFoundException($"找不到文件：{fullPath}", fullPath);

        byte[] bytes = File.ReadAllBytes(fullPath);
        return Parse(DecodeText(bytes), fullPath);
    }

    public static CLaunchImportResult Parse(string text, string? iniPath = null)
    {
        ArgumentNullException.ThrowIfNull(text);

        List<PageBuilder> pages = ParsePages(text);
        if (pages.Count == 0)
            throw new InvalidDataException("未在所选文件中找到 CLaunch 页面（[Page000] 等）。");

        string baseDirectory = ResolveBaseDirectory(iniPath);
        string sourceName = string.IsNullOrWhiteSpace(iniPath) ? DefaultFileName : Path.GetFileName(iniPath);

        var skipped = new List<string>();
        var tabItems = new List<List<ShortcutItem>>(pages.Count);
        var pageLabels = new List<string>(pages.Count);
        int maxItems = 0;

        for (int pageIndex = 0; pageIndex < pages.Count; pageIndex++)
        {
            PageBuilder page = pages[pageIndex];
            string pageLabel = string.IsNullOrWhiteSpace(page.Name) ? $"分组 {pageIndex + 1}" : page.Name.Trim();
            pageLabels.Add(pageLabel);
            var items = new List<ShortcutItem>();
            foreach (ButtonBuilder button in OrderButtons(page.Buttons))
            {
                string? name = button.Get("Name");
                string? file = button.Get("File");
                string label = !string.IsNullOrWhiteSpace(name)
                    ? name!
                    : !string.IsNullOrWhiteSpace(file) ? file! : "未命名按钮";

                if (button.Get("SubMenuIdx") is not null)
                {
                    skipped.Add($"{pageLabel}/{label}（子菜单项暂不支持）");
                    continue;
                }

                string unquotedFile = Unquote(file);
                if (unquotedFile.Length == 0)
                {
                    skipped.Add($"{pageLabel}/{label}（无目标路径）");
                    continue;
                }
                if (IsShellTarget(unquotedFile))
                {
                    skipped.Add($"{pageLabel}/{label}（Windows Shell 路径不支持）");
                    continue;
                }

                string targetPath;
                string itemName = name ?? string.Empty;
                if (IsUrl(unquotedFile))
                {
                    targetPath = unquotedFile;
                    if (itemName.Length == 0)
                        itemName = unquotedFile;
                }
                else
                {
                    string? resolved = ResolvePath(unquotedFile, baseDirectory);
                    if (resolved is null)
                    {
                        skipped.Add($"{pageLabel}/{label}（路径无效）");
                        continue;
                    }
                    targetPath = resolved;
                }

                items.Add(new ShortcutItem
                {
                    Kind = PanelItemKind.App,
                    Name = itemName,
                    TargetPath = targetPath,
                    Arguments = button.Get("Parameter"),
                    WorkingDirectory = ResolvePath(button.Get("Directory"), baseDirectory),
                });
            }

            maxItems = Math.Max(maxItems, items.Count);
            tabItems.Add(items);
        }

        int columns = PanelConfig.DefaultColumns;
        int rows = PanelConfig.DefaultRows;
        while (columns * rows < maxItems)
        {
            if (rows < PanelConfig.MaxRows)
                rows++;
            else if (columns < PanelConfig.MaxColumns)
                columns++;
            else
                break;
        }

        int capacity = columns * rows;
        int itemCount = 0;
        var tabs = new List<PanelTab>(pages.Count);
        for (int pageIndex = 0; pageIndex < tabItems.Count; pageIndex++)
        {
            List<ShortcutItem> items = tabItems[pageIndex];
            if (items.Count > capacity)
            {
                int dropped = items.Count - capacity;
                items.RemoveRange(capacity, dropped);
                skipped.Add($"{pageLabels[pageIndex]}（超出网格 {columns}×{rows} 容量，已忽略 {dropped} 个按钮）");
            }
            itemCount += items.Count;
            tabs.Add(new PanelTab
            {
                Name = pageLabels[pageIndex],
                Items = items,
            });
        }

        var panel = new PanelConfig
        {
            Columns = columns,
            Rows = rows,
            ActiveTabIndex = 0,
            Tabs = tabs,
        };
        panel.Normalize();

        return new CLaunchImportResult(panel, panel.Tabs.Count, itemCount, skipped, sourceName);
    }

    static List<PageBuilder> ParsePages(string text)
    {
        var pages = new List<PageBuilder>();
        PageBuilder? currentPage = null;
        ButtonBuilder? currentButton = null;
        int order = 0;

        foreach (string rawLine in SplitLines(text))
        {
            string line = rawLine.Trim();
            if (line.Length == 0 || line[0] == ';' || line[0] == '#')
                continue;

            if (line[0] == '[' && line[^1] == ']')
            {
                string section = line[1..^1].Trim();
                if (TryParseIndexedSection(section, "Page", out _))
                {
                    currentPage = new PageBuilder();
                    pages.Add(currentPage);
                    currentButton = null;
                }
                else if (currentPage is not null && TryParseIndexedSection(section, "Btn", out _))
                {
                    currentButton = new ButtonBuilder { Order = order++ };
                    currentPage.Buttons.Add(currentButton);
                }
                else
                {
                    currentPage = null;
                    currentButton = null;
                }
                continue;
            }

            int equals = line.IndexOf('=');
            if (equals <= 0)
                continue;
            string key = line[..equals].Trim();
            string value = line[(equals + 1)..].Trim();
            if (currentButton is not null)
            {
                currentButton.Values[key] = value;
            }
            else if (currentPage is not null && string.Equals(key, "Name", StringComparison.OrdinalIgnoreCase))
            {
                currentPage.Name = value;
            }
        }

        return pages;
    }

    static IEnumerable<string> SplitLines(string text)
    {
        using var reader = new StringReader(text);
        while (reader.ReadLine() is { } line)
            yield return line;
    }

    static bool TryParseIndexedSection(string section, string prefix, out int index)
    {
        index = 0;
        if (section.Length <= prefix.Length || !section.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return false;
        return int.TryParse(section.AsSpan(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out index);
    }

    static IEnumerable<ButtonBuilder> OrderButtons(List<ButtonBuilder> buttons)
    {
        if (buttons.Count <= 1)
            return buttons;

        var keyed = new List<(ButtonBuilder Button, bool HasPosition, double Key, int Order)>(buttons.Count);
        foreach (ButtonBuilder button in buttons)
        {
            bool hasPosition = false;
            double key = 0;
            string? viewPosition = button.Get("ViewMode1Pos");
            if (viewPosition is not null && TryParsePair(viewPosition, out double x, out double y))
            {
                hasPosition = true;
                key = y * 100000d + x;
            }
            else if (button.Get("Position") is { } positionText &&
                     double.TryParse(positionText, NumberStyles.Float, CultureInfo.InvariantCulture, out double position))
            {
                hasPosition = true;
                key = position;
            }
            keyed.Add((button, hasPosition, key, button.Order));
        }

        if (!keyed.Exists(entry => entry.HasPosition))
            return buttons;

        return keyed
            .OrderBy(entry => entry.HasPosition ? 0 : 1)
            .ThenBy(entry => entry.HasPosition ? entry.Key : 0d)
            .ThenBy(entry => entry.Order)
            .Select(entry => entry.Button);
    }

    static bool TryParsePair(string value, out double x, out double y)
    {
        x = 0;
        y = 0;
        string[] parts = value.Split([',', ';', ' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2)
            return false;
        return double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out x) &&
               double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out y);
    }

    static string ResolveBaseDirectory(string? iniPath)
    {
        if (string.IsNullOrWhiteSpace(iniPath))
            return string.Empty;

        string directory;
        try
        {
            directory = Path.GetDirectoryName(Path.GetFullPath(iniPath)) ?? string.Empty;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return string.Empty;
        }
        if (directory.Length == 0)
            return string.Empty;

        try
        {
            if (File.Exists(Path.Combine(directory, "CLaunch.exe")))
                return directory;

            string? parent = Path.GetDirectoryName(directory);
            if (!string.IsNullOrEmpty(parent) &&
                (File.Exists(Path.Combine(parent, "CLaunch.exe")) ||
                 string.Equals(Path.GetFileName(directory), "Data", StringComparison.OrdinalIgnoreCase)))
            {
                return parent;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
        }

        return directory;
    }

    static string? ResolvePath(string? raw, string baseDirectory)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return null;
        string value = Unquote(raw);
        if (value.Length == 0)
            return null;

        try
        {
            value = Environment.ExpandEnvironmentVariables(value);
            return Path.IsPathRooted(value) || baseDirectory.Length == 0
                ? Path.GetFullPath(value)
                : Path.GetFullPath(Path.Combine(baseDirectory, value));
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException or IOException)
        {
            return null;
        }
    }

    static string Unquote(string? value)
    {
        string text = (value ?? string.Empty).Trim();
        if (text.Length >= 2 && text[0] == '"' && text[^1] == '"')
            text = text[1..^1].Trim();
        return text;
    }

    static bool IsUrl(string value) =>
        value.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
        value.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
        value.StartsWith("ftp://", StringComparison.OrdinalIgnoreCase) ||
        value.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase);

    static bool IsShellTarget(string value) =>
        value.StartsWith("shell:", StringComparison.OrdinalIgnoreCase) ||
        value.StartsWith("::{", StringComparison.Ordinal);

    static string DecodeText(byte[] bytes)
    {
        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
            return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
        if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
            return Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);

        int sample = Math.Min(bytes.Length, 64);
        int evenZeros = 0;
        int oddZeros = 0;
        for (int i = 0; i < sample; i++)
        {
            if (bytes[i] != 0)
                continue;
            if ((i & 1) == 0)
                evenZeros++;
            else
                oddZeros++;
        }
        if (oddZeros > sample / 4 && oddZeros > evenZeros * 2)
            return Encoding.Unicode.GetString(bytes);
        if (evenZeros > sample / 4 && evenZeros > oddZeros * 2)
            return Encoding.BigEndianUnicode.GetString(bytes);
        return Encoding.UTF8.GetString(bytes);
    }
}
