namespace KeyDeck.UI.Scripts;

internal static class ScriptHelpStyles
{
    public const string Css = """
        :root {
            color: #f2f4f8;
            font-family: "Segoe UI Variable Text", "Microsoft YaHei UI", "Segoe UI", sans-serif;
            font-size: 13px;
        }

        .help-root {
            display: flex;
            flex-direction: column;
            width: 100%;
            height: 100%;
            min-width: 0;
            min-height: 0;
            gap: 12px;
            padding: 16px 18px;
            background-color: rgba(22, 24, 31, 0.92);
            color: #f2f4f8;
            box-sizing: border-box;
        }

        .help-header {
            display: flex;
            flex-direction: column;
            gap: 4px;
            flex-shrink: 0;
        }

        .help-title {
            color: #f7f9fd;
            font-size: 18px;
            font-weight: 700;
        }

        .help-subtitle {
            color: #9aa4b8;
            font-size: 12px;
            line-height: 1.45;
        }

        .help-scroll {
            display: block;
            flex: 1;
            min-height: 0;
            min-width: 0;
            width: 100%;
        }

        .help-body {
            display: flex;
            flex-direction: column;
            gap: 10px;
            width: 100%;
            min-width: 0;
            padding-right: 6px;
            box-sizing: border-box;
        }

        .help-section {
            display: flex;
            flex-direction: column;
            gap: 7px;
            padding: 10px 12px;
            border: 1px solid rgba(255, 255, 255, 0.10);
            border-radius: 10px;
            background-color: rgba(255, 255, 255, 0.04);
            box-sizing: border-box;
            min-width: 0;
        }

        .help-section-title {
            color: #f4f7fd;
            font-size: 14px;
            font-weight: 700;
        }

        .help-entry {
            display: flex;
            flex-direction: column;
            gap: 2px;
            min-width: 0;
        }

        .help-entry-title {
            color: #a9c6ff;
            font-size: 12px;
            font-weight: 600;
        }

        .help-entry-text {
            color: #cfd6e4;
            font-size: 12px;
            line-height: 1.6;
            word-break: break-word;
        }
        """;
}
