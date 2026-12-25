namespace KeyDeck.UI.Scripts;

internal static class ScriptManagerStyles
{
    public const string Css = """
        :root {
            color: #f2f4f8;
            font-family: "Segoe UI Variable Text", "Microsoft YaHei UI", "Segoe UI", sans-serif;
            font-size: 13px;
        }

        .script-root {
            display: flex;
            flex-direction: column;
            width: 100%;
            height: 100%;
            min-width: 0;
            min-height: 0;
            gap: 10px;
            padding: 16px 18px;
            background-color: rgba(22, 24, 31, 0.92);
            color: #f2f4f8;
            box-sizing: border-box;
        }

        .script-header {
            display: flex;
            flex-direction: row;
            align-items: flex-start;
            justify-content: space-between;
            gap: 12px;
            flex-shrink: 0;
        }

        .script-header-meta {
            display: flex;
            flex-direction: column;
            gap: 3px;
            flex: 1;
            min-width: 0;
        }

        .script-title {
            color: #f7f9fd;
            font-size: 18px;
            font-weight: 700;
        }

        .script-desc {
            color: #b7c0d2;
            font-size: 12px;
            line-height: 1.45;
        }

        .script-hint {
            color: #8a94a8;
            font-size: 11px;
            line-height: 1.45;
        }

        .script-header-actions {
            display: flex;
            flex-direction: row;
            align-items: center;
            gap: 8px;
            flex-shrink: 0;
            padding-top: 2px;
        }

        .script-body {
            display: flex;
            flex-direction: row;
            flex: 1;
            min-width: 0;
            min-height: 0;
            gap: 12px;
            box-sizing: border-box;
        }

        .script-sidebar {
            display: flex;
            flex-direction: column;
            width: 230px;
            flex-shrink: 0;
            min-height: 0;
            gap: 8px;
            padding-right: 10px;
            border-right: 1px solid rgba(255, 255, 255, 0.09);
            box-sizing: border-box;
        }

        .script-side-head {
            display: flex;
            flex-direction: row;
            align-items: center;
            justify-content: space-between;
            gap: 8px;
            flex-shrink: 0;
        }

        .script-side-heading {
            color: #cfd6e4;
            font-size: 13px;
            font-weight: 600;
        }

        .script-list-scroll {
            flex: 1;
            min-height: 0;
            width: 100%;
        }

        .script-list {
            display: flex;
            flex-direction: column;
            gap: 4px;
            width: 100%;
            min-width: 0;
            padding-right: 2px;
            box-sizing: border-box;
        }

        .script-list-empty {
            color: #8e97ab;
            font-size: 12px;
            padding: 10px 4px;
        }

        .script-item {
            display: flex;
            flex-direction: column;
            gap: 2px;
            width: 100%;
            padding: 7px 9px;
            border: 1px solid transparent;
            border-radius: 6px;
            background-color: rgba(255, 255, 255, 0.03);
            box-sizing: border-box;
        }

        .script-item:hover {
            background-color: rgba(255, 255, 255, 0.08);
        }

        .script-item.is-selected {
            border-color: rgba(126, 166, 255, 0.45);
            background-color: rgba(94, 140, 255, 0.24);
        }

        .script-item-title {
            color: #e6ebf5;
            font-size: 12px;
            font-weight: 600;
            white-space: nowrap;
            overflow: hidden;
        }

        .script-item-meta {
            color: #8e97ab;
            font-size: 11px;
            white-space: nowrap;
            overflow: hidden;
        }

        .script-editor {
            display: flex;
            flex-direction: column;
            flex: 1;
            min-width: 0;
            min-height: 0;
            gap: 8px;
            box-sizing: border-box;
        }

        .script-editor-title {
            color: #eef2fa;
            font-size: 13px;
            font-weight: 600;
            flex-shrink: 0;
        }

        .script-empty {
            display: flex;
            flex: 1;
            align-items: center;
            justify-content: center;
            padding: 24px;
        }

        .script-empty-text {
            color: #8e97ab;
            font-size: 12px;
            line-height: 1.5;
        }

        .script-field {
            display: flex;
            flex-direction: column;
            gap: 4px;
            min-width: 0;
            flex-shrink: 0;
        }

        .script-source-field {
            flex: 1;
            min-height: 0;
        }

        .script-label {
            color: #cfd6e4;
            font-size: 12px;
            font-weight: 600;
        }

        .script-filename,
        .script-args {
            display: block;
            width: 100%;
            min-width: 0;
            min-height: 34px;
            padding: 0;
            border: 1px solid rgba(255, 255, 255, 0.14) !important;
            border-radius: 7px !important;
            background-color: rgba(255, 255, 255, 0.07) !important;
            box-sizing: border-box;
        }

        .script-filename > [part="input"],
        .script-args > [part="input"] {
            display: block;
            width: 100%;
            min-width: 0;
            min-height: 32px;
            padding: 0 10px;
            border: 0 !important;
            border-radius: 0;
            background-color: transparent !important;
            color: #f5f7fb !important;
            font-size: 13px;
            outline: none !important;
            box-sizing: border-box;
        }

        .script-filename:focus-within,
        .script-args:focus-within {
            border-color: rgba(120, 166, 255, 0.9) !important;
            background-color: rgba(255, 255, 255, 0.10) !important;
            outline: none !important;
        }

        .script-filename > [part="input"]::placeholder,
        .script-args > [part="input"]::placeholder {
            color: #8e97ab;
        }

        .script-source-wrap {
            display: block;
            flex: 1;
            min-height: 0;
            min-width: 0;
            border: 1px solid rgba(255, 255, 255, 0.14) !important;
            border-radius: 8px !important;
            background-color: rgba(12, 14, 20, 0.72) !important;
            box-sizing: border-box;
        }

        .script-source-wrap:focus-within {
            border-color: rgba(120, 166, 255, 0.9) !important;
            background-color: rgba(12, 14, 20, 0.90) !important;
            outline: none !important;
        }

        .script-source {
            display: block;
            width: 100%;
            min-width: 0;
            min-height: 0;
            padding: 0;
            border: 0 !important;
            border-radius: 0;
            background-color: transparent !important;
            box-sizing: border-box;
        }

        .script-source > [part="input"] {
            display: block;
            width: 100%;
            height: auto;
            min-width: 0;
            min-height: 0;
            padding: 8px 10px;
            border: 0 !important;
            border-radius: 0;
            background-color: transparent !important;
            color: #f5f7fb !important;
            font-family: "Cascadia Mono", "Consolas", "Microsoft YaHei UI", monospace;
            font-size: 13px;
            line-height: 1.5;
            outline: none !important;
            box-sizing: border-box;
        }

        .script-source > [part="input"]::placeholder {
            color: #8e97ab;
        }

        .script-message {
            padding: 8px 10px;
            border: 1px solid rgba(255, 255, 255, 0.12);
            border-radius: 8px;
            background-color: rgba(255, 255, 255, 0.05);
            flex-shrink: 0;
        }

        .script-message.is-error {
            border-color: rgba(255, 120, 130, 0.4);
            background-color: rgba(112, 28, 38, 0.9);
        }

        .script-message.is-success {
            border-color: rgba(110, 220, 160, 0.4);
            background-color: rgba(22, 84, 56, 0.78);
        }

        .script-message.is-warn {
            border-color: rgba(255, 196, 110, 0.45);
            background-color: rgba(96, 64, 16, 0.85);
        }

        .script-message-text {
            color: #f2f4f8;
            font-size: 12px;
            line-height: 1.5;
        }

        .script-rename-row {
            display: flex;
            flex-direction: row;
            align-items: center;
            gap: 8px;
            flex-shrink: 0;
        }

        .script-rename-row .script-filename {
            flex: 1;
        }

        .script-actions {
            display: flex;
            flex-direction: row;
            align-items: center;
            justify-content: flex-end;
            gap: 8px;
            flex-shrink: 0;
            padding-top: 2px;
        }

        .script-btn {
            display: flex;
            align-items: center;
            justify-content: center;
            gap: 4px;
            min-width: 64px;
            padding: 6px 12px;
            border: 1px solid rgba(255, 255, 255, 0.14);
            border-radius: 7px;
            background-color: rgba(255, 255, 255, 0.06);
            box-sizing: border-box;
            flex-shrink: 0;
        }

        .script-btn:hover {
            background-color: rgba(255, 255, 255, 0.12);
        }

        .script-btn-small {
            min-width: 0;
            padding: 4px 9px;
            border-radius: 6px;
        }

        .script-btn.is-primary {
            border-color: rgba(126, 166, 255, 0.55);
            background-color: rgba(94, 140, 255, 0.34);
        }

        .script-btn.is-primary:hover {
            background-color: rgba(94, 140, 255, 0.48);
        }

        .script-btn.is-danger {
            border-color: rgba(255, 120, 130, 0.55);
            background-color: rgba(180, 60, 70, 0.38);
        }

        .script-btn.is-danger:hover {
            background-color: rgba(180, 60, 70, 0.54);
        }

        .script-btn-text {
            color: #eef2fa;
            font-size: 12px;
            font-weight: 600;
        }
        """;
}
