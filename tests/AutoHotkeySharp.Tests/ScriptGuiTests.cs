using AHK;
using Xunit;

namespace AutoHotkeySharp.Tests;

public sealed class ScriptGuiTests
{
    [Fact]
    public void Gui_BuildsDeclarativeModelFromControlsAndOptions()
    {
        const string source = """
            g := Gui("+Resize", "示例窗口")
            g.AddText("w240", "姓名：")
            edit := g.AddEdit("w240 vUserName", "初始")
            btn := g.AddButton("w90", "确定")
            chk := g.AddCheckBox("vAgree Checked", "同意")
            g.AddRadio("vMode", "选项A")
            ddl := g.AddDropDownList("vCity Choose2", ["北京", "上海"])
            combo := g.AddComboBox("vCombo", "")
            list := g.AddListBox("vList w200 h120", "")
            list.Add(["甲", "乙"])
            list.Choose(2)
            progress := g.AddProgress("w200 Range0-50")
            progress.Value := 20
            group := g.AddGroupBox("w300", "分组")
            g.AddEdit("w200", "组内")
            g.Title := "改名"
            g.Show("w400 h300")
            g.Hide()
            return edit.Name . "|" . edit.Value . "|" . chk.Value . "|" . progress.Value . "|" . ddl.Value . "|" . list.Value
            """;

        var host = new FakeGuiHost();
        string result = ScriptTest.RunString(source, new ScriptOptions { GuiHost = host });

        Assert.Equal("UserName|初始|1|20|上海|乙", result);
        Assert.Equal(["gui1"], host.HiddenIds);
        Assert.Equal(["gui1"], host.ClosedIds);

        ScriptUiWindowModel shown = Assert.Single(host.ShownWindows);
        Assert.Equal("gui1", shown.Id);
        Assert.Equal("改名", shown.Title);
        Assert.True(shown.Resizable);
        Assert.False(shown.AlwaysOnTop);
        Assert.Equal(400, shown.Width);
        Assert.Equal(300, shown.Height);

        ScriptUiControlModel text = shown.Controls[0];
        Assert.Equal("Text1", text.Id);
        Assert.Equal(ScriptUiControlTypes.Text, text.Type);
        Assert.Equal("姓名：", text.Text);
        Assert.Equal(240, text.Width);

        ScriptUiControlModel edit = shown.Controls[1];
        Assert.Equal("Edit1", edit.Id);
        Assert.Equal("UserName", edit.Name);
        Assert.Equal("初始", edit.Text);
        Assert.Equal("w240 vUserName", edit.Options);

        ScriptUiControlModel button = shown.Controls[2];
        Assert.Equal("Button1", button.Id);
        Assert.Equal("确定", button.Text);
        Assert.Equal(90, button.Width);

        ScriptUiControlModel check = shown.Controls[3];
        Assert.Equal("CheckBox1", check.Id);
        Assert.Equal("同意", check.Text);
        Assert.True(check.Checked);

        ScriptUiControlModel radio = shown.Controls[4];
        Assert.Equal("Radio1", radio.Id);
        Assert.Equal("选项A", radio.Text);

        ScriptUiControlModel ddl = shown.Controls[5];
        Assert.Equal("DropDownList1", ddl.Id);
        Assert.Equal(["北京", "上海"], ddl.Items);
        Assert.Equal(1, ddl.SelectedIndex);

        ScriptUiControlModel list = shown.Controls[7];
        Assert.Equal("ListBox1", list.Id);
        Assert.Equal(["甲", "乙"], list.Items);
        Assert.Equal(1, list.SelectedIndex);
        Assert.Equal(200, list.Width);
        Assert.Equal(120, list.Height);

        ScriptUiControlModel progress = shown.Controls[8];
        Assert.Equal("Progress1", progress.Id);
        Assert.Equal(0, progress.Min);
        Assert.Equal(50, progress.Max);
        Assert.Equal(20, progress.Position);

        ScriptUiControlModel group = shown.Controls[9];
        Assert.Equal("GroupBox1", group.Id);
        Assert.Equal("分组", group.Text);
    }

    [Fact]
    public async Task Gui_SubmitAndUpdateControlsFromEventCallbacks()
    {
        const string source = """
            g := Gui("+Resize", "交互测试")
            g.AddText("w300", "请输入名字：")
            g.AddEdit("w300 vUserName", "")
            btn := g.AddButton("w100", "提交")
            g.AddText("w300 vResult", "")
            btn.OnEvent("Click", OnSubmit)
            g.OnEvent("Close", OnClose)
            g.Show()
            return "started"

            OnSubmit(ctrl, info) {
                global g
                data := g.Submit()
                g["Result"].Value := "你好，" . data["UserName"] . "|" . ctrl.Text . "|" . info
            }

            OnClose(*) {
                return 0
            }
            """;

        var host = new FakeGuiHost();
        var engine = new ScriptEngine();
        Task<ScriptResult> task = engine.RunAsync(source, new ScriptOptions { GuiHost = host });

        WaitUntil(() => host.TryGetEventSink("gui1", out _), "window to be shown");

        host.Post(new ScriptUiEvent
        {
            WindowId = "gui1",
            ControlId = "Edit1",
            EventName = "Change",
            Value = "KeyDeck",
        });
        host.Post(new ScriptUiEvent
        {
            WindowId = "gui1",
            ControlId = "Button1",
            EventName = "Click",
        });

        WaitUntil(
            () => host.LatestSnapshot?.Controls.Any(control => control.Name == "Result" && control.Text == "你好，KeyDeck|提交|Click") == true,
            "result text to update");

        Assert.False(task.IsCompleted);
        host.Post(new ScriptUiEvent { WindowId = "gui1", EventName = "Close" });

        ScriptResult result = await task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(0, result.ExitCode);
        Assert.Equal("started", result.ReturnValue);
        Assert.Equal(["gui1"], host.ClosedIds);
        Assert.Single(host.ClosedIds);
    }

    [Fact]
    public async Task Gui_CloseCallbackReturningNonZeroPreventsClose()
    {
        const string source = """
            closeCount := 0
            g := Gui("", "关闭测试")
            g.AddText("vStatus", "open")
            g.OnEvent("Close", OnClose)
            g.Show()
            return ""

            OnClose(*) {
                global closeCount, g
                closeCount += 1
                if (closeCount = 1) {
                    g["Status"].Value := "blocked"
                    return 1
                }
                g["Status"].Value := "allowed"
                return 0
            }
            """;

        var host = new FakeGuiHost();
        Task<ScriptResult> task = new ScriptEngine().RunAsync(source, new ScriptOptions { GuiHost = host });
        WaitUntil(() => host.TryGetEventSink("gui1", out _), "window to be shown");

        host.Post(new ScriptUiEvent { WindowId = "gui1", EventName = "Close" });
        WaitUntil(
            () => host.LatestSnapshot?.Controls.Any(control => control.Name == "Status" && control.Text == "blocked") == true,
            "close callback to run");
        Assert.Empty(host.ClosedIds);
        Assert.False(task.IsCompleted);

        host.Post(new ScriptUiEvent { WindowId = "gui1", EventName = "Close" });
        ScriptResult result = await task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(0, result.ExitCode);
        Assert.Equal(["gui1"], host.ClosedIds);
        Assert.Contains(host.LatestSnapshot!.Controls, control => control.Name == "Status" && control.Text == "allowed");
    }

    [Fact]
    public async Task Gui_EscapeCallbackCanExitApp()
    {
        const string source = """
            g := Gui("", "退出测试")
            g.AddText("vState", "shown")
            g.OnEvent("Escape", OnEscape)
            g.Show()
            return ""

            OnEscape(*) {
                ExitApp(7)
            }
            """;

        var host = new FakeGuiHost();
        Task<ScriptResult> task = new ScriptEngine().RunAsync(source, new ScriptOptions { GuiHost = host });
        WaitUntil(() => host.TryGetEventSink("gui1", out _), "window to be shown");

        host.Post(new ScriptUiEvent { WindowId = "gui1", EventName = "Escape" });
        ScriptResult result = await task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(7, result.ExitCode);
        Assert.Equal(["gui1"], host.ClosedIds);
    }

    [Fact]
    public async Task Gui_SleepCheckpointPumpsQueuedEvents()
    {
        const string source = """
            g := Gui("", "Sleep 泵")
            btn := g.AddButton("w100", "点")
            btn.OnEvent("Click", OnClick)
            g.Show()
            Sleep(5000)
            return "after-sleep"

            OnClick(*) {
                ExitApp(5)
            }
            """;

        var host = new FakeGuiHost();
        Task<ScriptResult> task = new ScriptEngine().RunAsync(source, new ScriptOptions { GuiHost = host });
        WaitUntil(() => host.TryGetEventSink("gui1", out _), "window to be shown");

        host.Post(new ScriptUiEvent { WindowId = "gui1", ControlId = "Button1", EventName = "Click" });
        ScriptResult result = await task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(5, result.ExitCode);
    }

    [Fact]
    public async Task Menu_AddShowAndDispatchItemCallback()
    {
        const string source = """
            m := Menu()
            m.Add("打开", OnOpen)
            m.Add()
            m.Add("关闭", OnClose)
            m.Show(10, 20)
            return "menu"

            OnOpen(name, pos, menu) {
                ExitApp(pos * 10 + StrLen(name))
            }

            OnClose(*) {
                ExitApp(4)
            }
            """;

        var host = new FakeGuiHost();
        Task<ScriptResult> task = new ScriptEngine().RunAsync(source, new ScriptOptions { GuiHost = host });
        WaitUntil(() => host.TryGetEventSink("menu1", out _), "menu to be shown");

        ScriptUiMenuModel menu = Assert.Single(host.ShownMenus);
        Assert.Equal("menu1", menu.Id);
        Assert.Equal((10, 20), host.ShownMenuPositions["menu1"]);
        Assert.Equal(3, menu.Items.Count);
        Assert.Equal("打开", menu.Items[0].Text);
        Assert.False(menu.Items[0].IsSeparator);
        Assert.True(menu.Items[1].IsSeparator);
        Assert.Equal("关闭", menu.Items[2].Text);

        string itemId = menu.Items[0].Id;
        host.Post(new ScriptUiEvent
        {
            WindowId = "menu1",
            ControlId = itemId,
            EventName = "Click",
            Value = "打开",
        });

        ScriptResult result = await task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(12, result.ExitCode);
    }

    [Fact]
    public void Gui_CustomControlTypeAndFactoryRegistry()
    {
        const string source = """
            g := Gui("", "自定义")
            m := g.Add("Markdown", "w300", "# 标题")
            m.Value := "**粗体**"
            g.Show()
            g.Hide()
            return m.Type . "|" . m.Value
            """;

        var host = new FakeGuiHost();
        Assert.Equal("Markdown|**粗体**", ScriptTest.RunString(source, new ScriptOptions { GuiHost = host }));
        ScriptUiControlModel custom = Assert.Single(Assert.Single(host.ShownWindows).Controls);
        Assert.Equal("Markdown", custom.Type);
        Assert.Equal("Markdown1", custom.Id);
        Assert.Equal("**粗体**", custom.Text);

        var registry = new ScriptUiControlFactoryRegistry();
        var context = new ScriptUiControlFactoryContext(custom, _ => { });
        Assert.False(registry.IsRegistered("Markdown"));
        Assert.False(registry.TryCreate("Markdown", context, out _));

        registry.Register("Markdown", factoryContext => factoryContext.Model.Text);
        Assert.True(registry.IsRegistered("markdown"));
        Assert.True(registry.TryCreate("Markdown", context, out object? created));
        Assert.Equal("**粗体**", created);
        Assert.True(registry.Unregister("markdown"));
        Assert.False(registry.IsRegistered("Markdown"));
    }

    [Fact]
    public void Gui_ReportsUnsupportedOperationsAndMissingHost()
    {
        var engine = new ScriptEngine();
        AhkException noHost = Assert.Throws<AhkException>(() => engine.Run("g := Gui()\ng.Show()"));
        Assert.Contains("host", noHost.Message, StringComparison.OrdinalIgnoreCase);

        var host = new FakeGuiHost();
        AhkException badEvent = Assert.Throws<AhkException>(() =>
            engine.Run("g := Gui()\ng.OnEvent(\"Bogus\", (*) => 1)", new ScriptOptions { GuiHost = host }));
        Assert.Contains("Bogus", badEvent.Message);

        AhkException badMethod = Assert.Throws<AhkException>(() =>
            engine.Run("g := Gui()\ng.Fly()", new ScriptOptions { GuiHost = host }));
        Assert.Contains("Fly", badMethod.Message);

        AhkException badControl = Assert.Throws<AhkException>(() =>
            engine.Run("g := Gui()\nx := g[\"Missing\"]", new ScriptOptions { GuiHost = host }));
        Assert.Contains("Missing", badControl.Message);

        AhkException badMenuBar = Assert.Throws<AhkException>(() =>
            engine.Run("g := Gui()\ng.MenuBar := Menu()", new ScriptOptions { GuiHost = host }));
        Assert.Contains("MenuBar", badMenuBar.Message);

        AhkException showMenuBar = Assert.Throws<AhkException>(() =>
            engine.Run("bar := MenuBar()\nbar.Add(\"x\")\nbar.Show()", new ScriptOptions { GuiHost = host }));
        Assert.Contains("menu bar", showMenuBar.Message, StringComparison.OrdinalIgnoreCase);

        AhkException badCode = Assert.Throws<AhkException>(() =>
            engine.Run("g := Gui()\ng.OnNotify(\"NoSuchCode\", (*) => 1)", new ScriptOptions { GuiHost = host }));
        Assert.Contains("NoSuchCode", badCode.Message);
    }

    [Fact]
    public void Gui_SelectableTextOptionSerializesToModel()
    {
        const string source = """
            g := Gui("", "只读文本")
            g.AddText("w200 Selectable", "可以选中复制")
            g.AddText("w200", "普通文本")
            g.Show()
            g.Hide()
            return "ok"
            """;

        var host = new FakeGuiHost();
        Assert.Equal("ok", ScriptTest.RunString(source, new ScriptOptions { GuiHost = host }));
        ScriptUiWindowModel shown = Assert.Single(host.ShownWindows);
        Assert.True(shown.Controls[0].Selectable);
        Assert.Equal("可以选中复制", shown.Controls[0].Text);
        Assert.False(shown.Controls[1].Selectable);
    }

    [Fact]
    public void ListView_RowsColumnsAndMutations()
    {
        const string source = """
            g := Gui("", "ListView")
            lv := g.AddListView("w300 h150")
            lv.InsertCol(1, "名称")
            lv.InsertCol(2, "值")
            lv.Add("甲", "1")
            lv.Add("Select", "乙", "2")
            lv.Insert(1, "丙", "0")
            lv.Modify(2, "甲改")
            lv.Delete(3)
            lv.Add("Select", "丁", "4")
            lv.ModifyCol(2, "数量")
            g.Show()
            g.Hide()
            return lv.GetCount() . "|" . lv.GetText(1, 1) . "|" . lv.GetText(1, 2) . "|" . lv.GetText(2, 2) . "|" . lv.Text . "|" . lv.Value . "|" . lv.GetNext(0, "Selected") . "|" . lv.GetNext(1)
            """;

        var host = new FakeGuiHost();
        string result = ScriptTest.RunString(source, new ScriptOptions { GuiHost = host });
        Assert.Equal("3|丙|0|1|丁|丁|3|2", result);

        ScriptUiWindowModel shown = Assert.Single(host.ShownWindows);
        ScriptUiControlModel list = Assert.Single(shown.Controls);
        Assert.Equal(ScriptUiControlTypes.ListView, list.Type);
        Assert.Equal(["名称", "数量"], list.Columns);
        Assert.Equal(3, list.Rows.Count);
        Assert.Equal(["丙", "0"], list.Rows[0].Cells);
        Assert.Equal(["甲改", "1"], list.Rows[1].Cells);
        Assert.Equal(["丁", "4"], list.Rows[2].Cells);
        Assert.Equal(2, list.SelectedIndex);
    }

    [Fact]
    public async Task ListView_DispatchesSelectionActivationAndColumnEvents()
    {
        const string source = """
            g := Gui("", "ListView 事件")
            lv := g.AddListView("w300 h150")
            lv.InsertCol(1, "名称")
            lv.InsertCol(2, "值")
            lv.Add("甲", "1")
            lv.Add("乙", "2")
            g.AddText("vOut", "")
            lv.OnEvent("ItemSelect", OnSelect)
            lv.OnEvent("ItemActivate", OnActivate)
            lv.OnEvent("ColClick", OnColumn)
            g.OnEvent("Close", (*) => 0)
            g.Show()
            return "lv"

            OnSelect(ctrl, info) {
                global g
                g["Out"].Value := "sel:" . info . ":" . ctrl.Text
            }

            OnActivate(ctrl, info) {
                global g
                g["Out"].Value := "act:" . info
            }

            OnColumn(ctrl, info) {
                global g
                g["Out"].Value := "col:" . info
            }
            """;

        var host = new FakeGuiHost();
        Task<ScriptResult> task = new ScriptEngine().RunAsync(source, new ScriptOptions { GuiHost = host });
        WaitUntil(() => host.TryGetEventSink("gui1", out _), "ListView window to be shown");

        host.Post(new ScriptUiEvent
        {
            WindowId = "gui1",
            ControlId = "ListView1",
            EventName = "ItemSelect",
            Index = 1,
            Value = "2",
        });
        WaitUntil(() => OutText(host) == "sel:2:乙", "ItemSelect callback");

        host.Post(new ScriptUiEvent
        {
            WindowId = "gui1",
            ControlId = "ListView1",
            EventName = "ItemActivate",
            Index = 0,
            Value = "1",
        });
        WaitUntil(() => OutText(host) == "act:1", "ItemActivate callback");

        host.Post(new ScriptUiEvent
        {
            WindowId = "gui1",
            ControlId = "ListView1",
            EventName = "ColClick",
            Index = 0,
            Column = 1,
            Value = "2",
        });
        WaitUntil(() => OutText(host) == "col:2", "ColClick callback");

        ScriptUiControlModel list = host.LatestSnapshot!.Controls[0];
        Assert.Equal(1, list.SelectedIndex);

        host.Post(new ScriptUiEvent { WindowId = "gui1", EventName = "Close" });
        ScriptResult result = await task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(0, result.ExitCode);
    }

    [Fact]
    public void TreeView_NodesAndMutations()
    {
        const string source = """
            g := Gui("", "TreeView")
            tv := g.AddTreeView("w240 h180")
            root := tv.Add("根")
            a := tv.Add("子A", root, "Expand")
            b := tv.Add("子B", root)
            tv.Modify(a, "子A改", "Select")
            g.Show()
            g.Hide()
            sel := tv.GetSelection()
            child := tv.GetChild(root, 2)
            parent := tv.GetParent(a)
            text := tv.GetText(a)
            tv.Delete(b)
            return root . "|" . a . "|" . b . "|" . sel . "|" . child . "|" . parent . "|" . text . "|" . tv.GetText(b) . "|" . tv.Text . "|" . tv.Value
            """;

        var host = new FakeGuiHost();
        string result = ScriptTest.RunString(source, new ScriptOptions { GuiHost = host });
        Assert.Equal("1|2|3|2|3|1|子A改||子A改|子A改", result);

        ScriptUiWindowModel shown = Assert.Single(host.ShownWindows);
        ScriptUiControlModel tree = Assert.Single(shown.Controls);
        Assert.Equal(ScriptUiControlTypes.TreeView, tree.Type);
        ScriptUiTreeNodeModel root = Assert.Single(tree.Nodes);
        Assert.Equal("根", root.Text);
        Assert.Equal(2, root.Children.Count);
        Assert.Equal("子A改", root.Children[0].Text);
        Assert.True(root.Children[0].Expanded);
        Assert.Equal("子B", root.Children[1].Text);
        Assert.Equal(2, tree.SelectedNodeId);
    }

    [Fact]
    public async Task TreeView_DispatchesSelectionExpansionAndDoubleClickEvents()
    {
        const string source = """
            g := Gui("", "TreeView 事件")
            tv := g.AddTreeView("w240 h180")
            root := tv.Add("根")
            child := tv.Add("子", root)
            g.AddText("vOut", "")
            tv.OnEvent("ItemSelect", OnSelect)
            tv.OnEvent("ItemExpand", OnExpand)
            tv.OnEvent("ItemCollapse", OnCollapse)
            tv.OnEvent("DoubleClick", OnDoubleClick)
            g.OnEvent("Close", (*) => 0)
            g.Show()
            return "tv"

            OnSelect(ctrl, info) {
                global g
                g["Out"].Value := "sel:" . info . ":" . ctrl.Text
            }

            OnExpand(ctrl, info) {
                global g
                g["Out"].Value := "exp:" . info
            }

            OnCollapse(ctrl, info) {
                global g
                g["Out"].Value := "col:" . info
            }

            OnDoubleClick(ctrl, info) {
                global g
                g["Out"].Value := "dbl:" . info
            }
            """;

        var host = new FakeGuiHost();
        Task<ScriptResult> task = new ScriptEngine().RunAsync(source, new ScriptOptions { GuiHost = host });
        WaitUntil(() => host.TryGetEventSink("gui1", out _), "TreeView window to be shown");

        host.Post(new ScriptUiEvent
        {
            WindowId = "gui1",
            ControlId = "TreeView1",
            EventName = "ItemSelect",
            Index = 2,
            Value = "2",
        });
        WaitUntil(() => OutText(host) == "sel:2:子", "ItemSelect callback");

        host.Post(new ScriptUiEvent
        {
            WindowId = "gui1",
            ControlId = "TreeView1",
            EventName = "ItemExpand",
            Index = 1,
            Value = "1",
        });
        WaitUntil(() => OutText(host) == "exp:1", "ItemExpand callback");
        Assert.True(host.LatestSnapshot!.Controls[0].Nodes[0].Expanded);

        host.Post(new ScriptUiEvent
        {
            WindowId = "gui1",
            ControlId = "TreeView1",
            EventName = "ItemCollapse",
            Index = 1,
            Value = "1",
        });
        WaitUntil(() => OutText(host) == "col:1", "ItemCollapse callback");
        Assert.False(host.LatestSnapshot!.Controls[0].Nodes[0].Expanded);

        host.Post(new ScriptUiEvent
        {
            WindowId = "gui1",
            ControlId = "TreeView1",
            EventName = "DoubleClick",
            Index = 2,
            Value = "2",
        });
        WaitUntil(() => OutText(host) == "dbl:2", "DoubleClick callback");

        host.Post(new ScriptUiEvent { WindowId = "gui1", EventName = "Close" });
        ScriptResult result = await task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(0, result.ExitCode);
    }

    [Fact]
    public async Task Gui_OnCommandAndOnNotifyMapFriendlyNamesAndCodes()
    {
        const string source = """
            g := Gui("", "命令映射")
            btn := g.AddButton("w80", "点我")
            edit := g.AddEdit("w160", "初始")
            lv := g.AddListView("w200", "")
            lv.InsertCol(1, "A")
            lv.Add("一")
            g.OnCommand("Click", OnCommandEvent)
            g.OnNotify("D", OnNotifySelect)
            g.OnNotify("C", OnNotifyColumn)
            g.OnCommand(0x300, OnEditChange)
            g.OnEvent("Close", (*) => 0)
            g.Show()
            return "cmd"

            OnCommandEvent(ctrl, info) {
                global g
                g["Edit1"].Value := "cmd:" . ctrl.Type . ":" . info
            }

            OnNotifySelect(ctrl, info) {
                global g
                g["Edit1"].Value := "sel:" . ctrl.Type . ":" . info
            }

            OnNotifyColumn(ctrl, info) {
                global g
                g["Edit1"].Value := "col:" . ctrl.Type . ":" . info
            }

            OnEditChange(ctrl, info) {
                global g
                g["Edit1"].Value := "edit:" . info
            }
            """;

        var host = new FakeGuiHost();
        Task<ScriptResult> task = new ScriptEngine().RunAsync(source, new ScriptOptions { GuiHost = host });
        WaitUntil(() => host.TryGetEventSink("gui1", out _), "window to be shown");

        host.Post(new ScriptUiEvent { WindowId = "gui1", ControlId = "Edit1", EventName = "Change", Value = "abc" });
        WaitUntil(() => EditText(host) == "edit:abc", "OnCommand(0x300) Change fallback");

        host.Post(new ScriptUiEvent { WindowId = "gui1", ControlId = "Button1", EventName = "Click" });
        WaitUntil(() => EditText(host) == "cmd:Button:Click", "OnCommand('Click') fallback");

        host.Post(new ScriptUiEvent
        {
            WindowId = "gui1",
            ControlId = "ListView1",
            EventName = "ItemSelect",
            Index = 0,
            Value = "1",
        });
        WaitUntil(() => EditText(host) == "sel:ListView:1", "OnNotify('D') ItemSelect fallback");

        host.Post(new ScriptUiEvent
        {
            WindowId = "gui1",
            ControlId = "ListView1",
            EventName = "ColClick",
            Index = 0,
            Column = 1,
            Value = "2",
        });
        WaitUntil(() => EditText(host) == "col:ListView:2", "OnNotify('C') ColClick fallback");

        host.Post(new ScriptUiEvent { WindowId = "gui1", EventName = "Close" });
        ScriptResult result = await task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(0, result.ExitCode);
    }

    [Fact]
    public async Task MenuBar_SubmenuOptionsAndItemCallbacks()
    {
        const string source = """
            bar := MenuBar()
            file := Menu()
            file.Add("打开", OnOpen, "Check")
            file.Add("导出")
            file.Add("禁用项", "", "Disable")
            bar.Add("&文件", file)
            tools := Menu()
            tools.Add("工具一", OnTool)
            bar.Add("&工具", tools)

            g := Gui("", "菜单栏")
            g.AddText("vOut", "")
            g.MenuBar := bar
            g.OnEvent("Close", (*) => 0)
            g.Show()
            return "menubar"

            OnOpen(name, pos, menu) {
                global g, file
                file.Uncheck("打开")
                file.Disable("导出")
                g["Out"].Value := "open:" . name . ":" . pos
            }

            OnTool(name, pos, menu) {
                global g
                g["Out"].Value := "tool:" . name . ":" . pos
            }
            """;

        var host = new FakeGuiHost();
        Task<ScriptResult> task = new ScriptEngine().RunAsync(source, new ScriptOptions { GuiHost = host });
        WaitUntil(() => host.TryGetEventSink("gui1", out _), "window with menu bar to be shown");

        ScriptUiWindowModel shown = Assert.Single(host.ShownWindows);
        ScriptUiMenuModel menuBar = Assert.IsType<ScriptUiMenuModel>(shown.MenuBar);
        Assert.Equal("menubar1", menuBar.Id);
        Assert.Equal(2, menuBar.Items.Count);
        Assert.Equal("&文件", menuBar.Items[0].Text);
        ScriptUiMenuModel fileMenu = Assert.IsType<ScriptUiMenuModel>(menuBar.Items[0].Submenu);
        Assert.Equal(3, fileMenu.Items.Count);
        Assert.True(fileMenu.Items[0].IsChecked);
        Assert.True(fileMenu.Items[0].IsEnabled);
        Assert.False(fileMenu.Items[2].IsEnabled);
        ScriptUiMenuModel toolMenu = Assert.IsType<ScriptUiMenuModel>(menuBar.Items[1].Submenu);
        Assert.Single(toolMenu.Items);

        host.Post(new ScriptUiEvent
        {
            WindowId = menuBar.Id,
            ControlId = fileMenu.Items[0].Id,
            EventName = "Click",
            Value = "打开",
        }, "gui1");
        WaitUntil(() => OutText(host) == "open:打开:1", "menu bar submenu callback");

        ScriptUiMenuModel updated = Assert.IsType<ScriptUiMenuModel>(host.LatestSnapshot!.MenuBar);
        Assert.False(updated.Items[0].Submenu!.Items[0].IsChecked);
        Assert.False(updated.Items[0].Submenu!.Items[1].IsEnabled);

        host.Post(new ScriptUiEvent
        {
            WindowId = menuBar.Id,
            ControlId = toolMenu.Items[0].Id,
            EventName = "Click",
            Value = "工具一",
        }, "gui1");
        WaitUntil(() => OutText(host) == "tool:工具一:1", "second menu bar submenu callback");

        host.Post(new ScriptUiEvent { WindowId = "gui1", EventName = "Close" });
        ScriptResult result = await task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(0, result.ExitCode);
    }

    static string OutText(FakeGuiHost host) =>
        host.LatestSnapshot?.Controls.FirstOrDefault(control => control.Name == "Out")?.Text ?? string.Empty;

    static string EditText(FakeGuiHost host) =>
        host.LatestSnapshot?.Controls.FirstOrDefault(control => control.Name == "Edit1" || control.Id == "Edit1")?.Text ?? string.Empty;

    static void WaitUntil(Func<bool> condition, string what, int timeoutMs = 5000)
    {
        if (!SpinWait.SpinUntil(condition, timeoutMs))
            throw new TimeoutException($"Timed out waiting for {what}.");
    }

    sealed class FakeGuiHost : IScriptGuiHost
    {
        readonly object _sync = new();
        readonly List<ScriptUiWindowModel> _shownWindows = [];
        readonly List<ScriptUiWindowModel> _updates = [];
        readonly List<string> _hiddenIds = [];
        readonly List<string> _closedIds = [];
        readonly List<ScriptUiMenuModel> _shownMenus = [];
        readonly Dictionary<string, (int X, int Y)> _menuPositions = new(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, Action<ScriptUiEvent>> _eventSinks = new(StringComparer.OrdinalIgnoreCase);

        public ScriptUiWindowModel? LatestSnapshot { get; private set; }

        public IReadOnlyList<ScriptUiWindowModel> ShownWindows
        {
            get
            {
                lock (_sync)
                {
                    return _shownWindows.ToArray();
                }
            }
        }

        public IReadOnlyList<ScriptUiWindowModel> Updates
        {
            get
            {
                lock (_sync)
                {
                    return _updates.ToArray();
                }
            }
        }

        public IReadOnlyList<string> HiddenIds
        {
            get
            {
                lock (_sync)
                {
                    return _hiddenIds.ToArray();
                }
            }
        }

        public IReadOnlyList<string> ClosedIds
        {
            get
            {
                lock (_sync)
                {
                    return _closedIds.ToArray();
                }
            }
        }

        public IReadOnlyList<ScriptUiMenuModel> ShownMenus
        {
            get
            {
                lock (_sync)
                {
                    return _shownMenus.ToArray();
                }
            }
        }

        public IReadOnlyDictionary<string, (int X, int Y)> ShownMenuPositions
        {
            get
            {
                lock (_sync)
                {
                    return new Dictionary<string, (int X, int Y)>(_menuPositions, StringComparer.OrdinalIgnoreCase);
                }
            }
        }

        public bool TryGetEventSink(string id, out Action<ScriptUiEvent> sink)
        {
            lock (_sync)
            {
                if (_eventSinks.TryGetValue(id, out Action<ScriptUiEvent>? found))
                {
                    sink = found;
                    return true;
                }
            }
            sink = null!;
            return false;
        }

        public void Post(ScriptUiEvent e, string? sinkId = null)
        {
            Action<ScriptUiEvent>? sink;
            lock (_sync)
            {
                _eventSinks.TryGetValue(sinkId ?? e.WindowId, out sink);
            }
            sink?.Invoke(e);
        }

        public void ShowWindow(ScriptUiWindowModel window, Action<ScriptUiEvent> postEvent)
        {
            lock (_sync)
            {
                _shownWindows.Add(window);
                _eventSinks[window.Id] = postEvent;
                LatestSnapshot = window;
            }
        }

        public void UpdateWindow(ScriptUiWindowModel window)
        {
            lock (_sync)
            {
                _updates.Add(window);
                LatestSnapshot = window;
            }
        }

        public void HideWindow(string windowId)
        {
            lock (_sync)
            {
                _hiddenIds.Add(windowId);
            }
        }

        public void CloseWindow(string windowId)
        {
            lock (_sync)
            {
                _closedIds.Add(windowId);
            }
        }

        public void ShowMenu(ScriptUiMenuModel menu, int x, int y, Action<ScriptUiEvent> postEvent)
        {
            lock (_sync)
            {
                _shownMenus.Add(menu);
                _menuPositions[menu.Id] = (x, y);
                _eventSinks[menu.Id] = postEvent;
            }
        }

        public void CloseMenu(string menuId)
        {
            lock (_sync)
            {
                _eventSinks.Remove(menuId);
            }
        }
    }
}
