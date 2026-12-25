using AwAUI.Controls;
using AwAUI.UI;
using KeyDeck.Core.Scripts;

namespace KeyDeck.UI.Scripts;

/// <summary>Scrollable built-in function and syntax reference for AutoHotkeySharp scripts.</summary>
public sealed class ScriptHelpView : Component
{
    protected override string? GlobalStyleSheet => ScriptHelpStyles.Css;

    protected override Node Build()
    {
        var root = new Div { Class = "help-root" };
        root.Children.Add(new Div
        {
            Class = "help-header",
            Children =
            [
                new Text(ScriptReference.DocumentTitle) { Class = "help-title" },
                new Text("AutoHotkeySharp 常用语法、内置变量与函数速查；脚本参数在执行时通过 A_Args 传入。")
                {
                    Class = "help-subtitle",
                },
            ],
        });

        var body = new Div { Class = "help-body" };
        foreach (ScriptReferenceSection section in ScriptReference.Sections)
        {
            var card = new Div { Class = "help-section" };
            card.Children.Add(new Text(section.Title) { Class = "help-section-title" });
            foreach (ScriptReferenceEntry entry in section.Entries)
            {
                card.Children.Add(new Div
                {
                    Class = "help-entry",
                    Children =
                    [
                        new Text(entry.Title) { Class = "help-entry-title" },
                        new Text(entry.Text) { Class = "help-entry-text" },
                    ],
                });
            }
            body.Children.Add(card);
        }

        root.Children.Add(new ScrollViewer
        {
            Class = "help-scroll",
            VerticalScroll = true,
            HorizontalScroll = false,
            Content = body,
        });
        return root;
    }
}
