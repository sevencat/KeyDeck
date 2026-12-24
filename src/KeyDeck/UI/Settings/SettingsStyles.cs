namespace KeyDeck.UI.Settings;

internal static class SettingsStyles
{
    public const string Css = """
        :root {
            color: #f2f4f8;
            font-family: "Segoe UI Variable Text", "Microsoft YaHei UI", "Segoe UI", sans-serif;
            font-size: 13px;
        }

        .settings-root {
            display: flex;
            flex-direction: column;
            width: 100%;
            height: 100%;
            min-width: 0;
            min-height: 0;
            gap: 12px;
            padding: 16px 18px;
            background-color: rgba(22, 24, 31, 0.90);
            color: #f2f4f8;
            box-sizing: border-box;
        }

        .settings-header {
            display: flex;
            flex-direction: column;
            gap: 4px;
            flex-shrink: 0;
        }

        .settings-title {
            color: #f7f9fd;
            font-size: 18px;
            font-weight: 700;
        }

        .settings-subtitle {
            color: #9aa4b8;
            font-size: 12px;
            line-height: 1.45;
        }

        .settings-scroll {
            flex: 1;
            min-height: 0;
            display: block;
        }

        .settings-list {
            display: flex;
            flex-direction: column;
            gap: 10px;
            padding-right: 4px;
        }

        .settings-group {
            margin: 0;
        }

        .settings-group-body {
            display: flex;
            flex-direction: row;
            align-items: center;
            justify-content: space-between;
            gap: 12px;
            padding: 2px 2px 6px;
        }

        .settings-group-meta {
            display: flex;
            flex-direction: column;
            gap: 3px;
            min-width: 0;
        }

        .settings-group-desc {
            color: #c4cad9;
            font-size: 12px;
            line-height: 1.4;
        }

        .settings-group-status {
            color: #8e97ab;
            font-size: 11px;
        }

        .settings-toggle {
            flex: 0 0 auto;
        }

        .settings-toggle-text {
            color: #cfd6e4;
            font-size: 11px;
        }

        .settings-error {
            padding: 6px 10px;
            border: 1px solid rgba(255, 120, 130, 0.4);
            border-radius: 8px;
            background-color: rgba(112, 28, 38, 0.9);
            flex-shrink: 0;
        }

        .settings-error-text {
            color: #ffe1e4;
            font-size: 12px;
        }
        """;
}
