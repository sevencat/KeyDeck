using System.Diagnostics;
using AwAUI.UI;

namespace KeyDeck.UI.About;

/// <summary>Static application metadata shown in the About window.</summary>
public static class AboutInfo
{
    public const string GitHubUrl = "https://github.com/sevencat/KeyDeck";

    public static string Version { get; } = ResolveVersion();

    static string ResolveVersion()
    {
        Version? version = typeof(AboutInfo).Assembly.GetName().Version;
        if (version is null)
            return "0.6.0";
        return version.Revision > 0
            ? $"{version.Major}.{version.Minor}.{version.Build}.{version.Revision}"
            : $"{version.Major}.{version.Minor}.{version.Build}";
    }
}

/// <summary>About page showing version, description and the GitHub repository address.</summary>
public sealed class AboutView : Component
{
    readonly Action? _close;
    readonly State<int> _revision = new(0);
    readonly State<string?> _message = new((string?)null);

    public AboutView(Action? close = null)
    {
        _close = close;
    }

    protected override string? GlobalStyleSheet => AboutStyles.Css;

    protected override Node Build()
    {
        _ = _revision.Value;
        string? message = _message.Value;

        var root = new Div { Class = "about-root" };
        root.Children.Add(new Div
        {
            Class = "about-header",
            Children =
            [
                new Text("KeyDeck") { Class = "about-title" },
                new Text($"版本 {AboutInfo.Version}") { Class = "about-version" },
            ],
        });
        root.Children.Add(new Text("Windows 轻量启动器：应用搜索、CLaunch 面板、AutoHotkeySharp 脚本与内置 AI 问答。")
        {
            Class = "about-desc",
        });
        root.Children.Add(new Div
        {
            Class = "about-card",
            Children =
            [
                new Text("GitHub 地址") { Class = "about-label" },
                new Div
                {
                    Class = "about-link",
                    OnClick = _ => OpenGitHub(),
                    Children = [new Text(AboutInfo.GitHubUrl) { Class = "about-link-text" }],
                },
                new Text("点击地址或「打开 GitHub」可在默认浏览器中访问仓库。") { Class = "about-hint" },
            ],
        });

        if (!string.IsNullOrEmpty(message))
        {
            root.Children.Add(new Div
            {
                Class = "about-message",
                Children = [new Text(message) { Class = "about-message-text" }],
            });
        }

        root.Children.Add(new Div
        {
            Class = "about-actions",
            Children =
            [
                BuildButton("关闭", "about-btn", () => _close?.Invoke()),
                BuildButton("打开 GitHub", "about-btn is-primary", OpenGitHub),
            ],
        });

        return root;
    }

    static Div BuildButton(string label, string cssClass, Action onClick) => new()
    {
        Class = cssClass,
        OnClick = _ => onClick(),
        Children = [new Text(label) { Class = "about-btn-text" }],
    };

    void OpenGitHub()
    {
        try
        {
            Process.Start(new ProcessStartInfo { FileName = AboutInfo.GitHubUrl, UseShellExecute = true });
            _message.Value = null;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _message.Value = $"无法打开浏览器：{ex.Message}";
        }
        _revision.Value++;
    }
}
