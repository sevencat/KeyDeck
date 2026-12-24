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

        .settings-import {
            display: flex;
            flex-direction: row;
            align-items: center;
            justify-content: space-between;
            gap: 12px;
            padding: 10px 12px;
            border: 1px solid rgba(255, 255, 255, 0.10);
            border-radius: 10px;
            background-color: rgba(255, 255, 255, 0.04);
        }

        .settings-import-meta {
            display: flex;
            flex-direction: column;
            gap: 3px;
            min-width: 0;
        }

        .settings-import-title {
            color: #f2f5fb;
            font-size: 13px;
            font-weight: 600;
        }

        .settings-import-desc {
            color: #9aa4b8;
            font-size: 12px;
            line-height: 1.4;
        }

        .settings-import-btn {
            flex: 0 0 auto;
            padding: 6px 12px;
            border: 1px solid rgba(126, 166, 255, 0.55);
            border-radius: 8px;
            background-color: rgba(94, 140, 255, 0.34);
        }

        .settings-import-btn:hover {
            background-color: rgba(94, 140, 255, 0.48);
        }

        .settings-import-btn-text {
            color: #ffffff;
            font-size: 12px;
            font-weight: 600;
        }

        .import-root {
            display: flex;
            flex-direction: column;
            width: 100%;
            height: 100%;
            min-width: 0;
            min-height: 0;
            gap: 12px;
            padding: 18px 20px;
            background-color: rgba(22, 24, 31, 0.90);
            color: #f2f4f8;
            box-sizing: border-box;
        }

        .import-title {
            color: #f7f9fd;
            font-size: 18px;
            font-weight: 700;
        }

        .import-desc {
            color: #9aa4b8;
            font-size: 12px;
            line-height: 1.5;
        }

        .import-field {
            display: flex;
            flex-direction: column;
            gap: 5px;
        }

        .import-label {
            color: #cfd6e4;
            font-size: 12px;
        }

        input.import-input {
            display: block;
            width: 100%;
            height: 34px;
            min-width: 0;
            padding: 0 10px;
            border: 1px solid rgba(255, 255, 255, 0.14) !important;
            border-radius: 8px !important;
            background-color: rgba(12, 14, 20, 0.72) !important;
            color: #f2f4f8 !important;
            font-size: 13px;
            outline: none !important;
            box-sizing: border-box;
        }

        input.import-input:focus,
        input.import-input:focus-visible {
            border-color: rgba(126, 166, 255, 0.85) !important;
            background-color: rgba(12, 14, 20, 0.90) !important;
        }

        input.import-input::placeholder {
            color: #6f7a90;
        }

        .import-hint {
            color: #7f8aa0;
            font-size: 11px;
            line-height: 1.45;
        }

        .import-message {
            padding: 8px 10px;
            border: 1px solid rgba(255, 255, 255, 0.12);
            border-radius: 8px;
            background-color: rgba(255, 255, 255, 0.05);
        }

        .import-message.is-error {
            border-color: rgba(255, 120, 130, 0.4);
            background-color: rgba(112, 28, 38, 0.9);
        }

        .import-message.is-success {
            border-color: rgba(110, 220, 160, 0.4);
            background-color: rgba(22, 84, 56, 0.78);
        }

        .import-message-text {
            color: #f2f4f8;
            font-size: 12px;
            line-height: 1.5;
        }

        .import-actions {
            display: flex;
            flex-direction: row;
            justify-content: flex-end;
            gap: 8px;
            margin-top: auto;
            flex-shrink: 0;
        }

        .import-btn {
            padding: 7px 14px;
            border: 1px solid rgba(255, 255, 255, 0.14);
            border-radius: 8px;
            background-color: rgba(255, 255, 255, 0.06);
        }

        .import-btn:hover {
            background-color: rgba(255, 255, 255, 0.12);
        }

        .import-btn.is-primary {
            border-color: rgba(126, 166, 255, 0.6);
            background-color: rgba(94, 140, 255, 0.42);
        }

        .import-btn.is-primary:hover {
            background-color: rgba(94, 140, 255, 0.58);
        }

        .import-btn-text {
            color: #eef2fa;
            font-size: 12px;
            font-weight: 600;
        }
        """;
}
