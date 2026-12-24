namespace KeyDeck.Core.Configuration;

public sealed class PanelTab
{
    public string Name { get; set; } = string.Empty;

    public List<ShortcutItem> Items { get; set; } = [];

    public void Normalize()
    {
        Name = string.IsNullOrWhiteSpace(Name) ? "未命名" : Name.Trim();
        if (Items is null)
            Items = [];
        else
            Items.RemoveAll(item => item is null);
        foreach (ShortcutItem item in Items)
        {
            if (!Enum.IsDefined(item.Kind))
                item.Kind = PanelItemKind.App;

            item.TargetPath = (item.TargetPath ?? string.Empty).Trim();
            item.TargetId = string.IsNullOrWhiteSpace(item.TargetId) ? null : item.TargetId.Trim();
            if (string.IsNullOrWhiteSpace(item.Arguments)) item.Arguments = null;
            if (string.IsNullOrWhiteSpace(item.WorkingDirectory)) item.WorkingDirectory = null;
            if (string.IsNullOrWhiteSpace(item.ToolTip)) item.ToolTip = null;
            else item.ToolTip = item.ToolTip.Trim();
            if (string.IsNullOrWhiteSpace(item.IconLocation)) item.IconLocation = null;
            else item.IconLocation = item.IconLocation.Trim();
            if (!Enum.IsDefined(item.WindowState)) item.WindowState = PanelWindowState.Normal;

            if (item.Kind == PanelItemKind.App)
            {
                item.TargetId = null;
                item.Name = string.IsNullOrWhiteSpace(item.Name)
                    ? ShortcutItemFactory.NameFromPath(item.TargetPath, Directory.Exists(item.TargetPath))
                    : item.Name.Trim();
            }
            else
            {
                item.Name = (item.Name ?? string.Empty).Trim();
                item.Arguments = null;
                item.WorkingDirectory = null;
                item.RunAsAdmin = false;
                item.WindowState = PanelWindowState.Normal;
                item.ToolTip = null;
                item.IconLocation = null;
            }
        }
    }
}

public sealed class PanelConfig
{
    public const int DefaultColumns = 5;
    public const int DefaultRows = 4;
    public const int MinColumns = 1;
    public const int MaxColumns = 9;
    public const int MinRows = 1;
    public const int MaxRows = 6;

    public int Columns { get; set; } = DefaultColumns;

    public int Rows { get; set; } = DefaultRows;

    public int ActiveTabIndex { get; set; }

    public List<PanelTab> Tabs { get; set; } = CreateDefaultTabs();

    [System.Text.Json.Serialization.JsonIgnore]
    public int ClampedColumns => Math.Clamp(Columns, MinColumns, MaxColumns);

    [System.Text.Json.Serialization.JsonIgnore]
    public int ClampedRows => Math.Clamp(Rows, MinRows, MaxRows);

    [System.Text.Json.Serialization.JsonIgnore]
    public int Capacity => ClampedColumns * ClampedRows;

    [System.Text.Json.Serialization.JsonIgnore]
    public int ActiveIndex => Tabs.Count == 0 ? 0 : Math.Clamp(ActiveTabIndex, 0, Tabs.Count - 1);

    [System.Text.Json.Serialization.JsonIgnore]
    public PanelTab? ActiveTab => Tabs.Count == 0 ? null : Tabs[ActiveIndex];

    public static List<PanelTab> CreateDefaultTabs() =>
    [
        new() { Name = "编程" },
        new() { Name = "办公" },
        new() { Name = "系统" },
        new() { Name = "网络" },
        new() { Name = "娱乐" },
        new() { Name = "游戏" },
    ];

    public void Normalize()
    {
        Columns = ClampedColumns;
        Rows = ClampedRows;
        if (Tabs is null)
        {
            Tabs = CreateDefaultTabs();
        }
        else
        {
            Tabs.RemoveAll(tab => tab is null);
            if (Tabs.Count == 0)
                Tabs.Add(new PanelTab { Name = "默认" });
            foreach (PanelTab tab in Tabs)
                tab.Normalize();
        }
        ActiveTabIndex = ActiveIndex;
    }

    public void SelectTab(int index)
    {
        if (Tabs.Count == 0)
        {
            ActiveTabIndex = 0;
            return;
        }
        ActiveTabIndex = Math.Clamp(index, 0, Tabs.Count - 1);
    }

    public int CycleTab(int delta)
    {
        int count = Tabs.Count;
        if (count == 0) return 0;
        int next = ((ActiveIndex + delta) % count + count) % count;
        ActiveTabIndex = next;
        return next;
    }

    public PanelTab AddTab(string? name = null)
    {
        string fallback = Tabs.Count == 0 ? "默认" : $"分组 {Tabs.Count + 1}";
        string tabName = string.IsNullOrWhiteSpace(name) ? fallback : name.Trim();
        var tab = new PanelTab { Name = tabName };
        Tabs.Add(tab);
        ActiveTabIndex = Tabs.Count - 1;
        return tab;
    }

    public bool RenameTab(int index, string? name)
    {
        if (index < 0 || index >= Tabs.Count || string.IsNullOrWhiteSpace(name)) return false;
        Tabs[index].Name = name.Trim();
        return true;
    }

    public bool RemoveTab(int index)
    {
        if (Tabs.Count <= 1 || index < 0 || index >= Tabs.Count) return false;
        int current = ActiveIndex;
        Tabs.RemoveAt(index);
        int next = index < current ? current - 1 : current;
        ActiveTabIndex = Math.Clamp(next, 0, Tabs.Count - 1);
        return true;
    }

    public bool TryAddItem(ShortcutItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        PanelTab? tab = ActiveTab;
        if (tab is null || tab.Items.Count >= Capacity) return false;
        tab.Items.Add(item);
        return true;
    }

    public bool ReplaceItem(int index, ShortcutItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        PanelTab? tab = ActiveTab;
        if (tab is null || index < 0 || index >= tab.Items.Count) return false;
        tab.Items[index] = item;
        return true;
    }

    public bool RemoveItem(int index)
    {
        PanelTab? tab = ActiveTab;
        if (tab is null || index < 0 || index >= tab.Items.Count) return false;
        tab.Items.RemoveAt(index);
        return true;
    }
}
