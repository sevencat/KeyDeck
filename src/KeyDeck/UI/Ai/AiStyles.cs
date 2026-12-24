namespace KeyDeck.UI.Ai;

internal static class AiStyles
{
    public const string Css = """
        :root {
            color: #f2f4f8;
            font-family: "Segoe UI Variable Text", "Microsoft YaHei UI", "Segoe UI", sans-serif;
            font-size: 13px;
        }

        .ai-root {
            display: flex;
            flex-direction: row;
            width: 100%;
            height: 100%;
            min-width: 0;
            min-height: 0;
            background-color: rgba(22, 24, 31, 0.94);
            color: #f2f4f8;
            box-sizing: border-box;
        }

        .ai-sidebar {
            display: flex;
            flex-direction: column;
            width: 220px;
            flex-shrink: 0;
            min-height: 0;
            gap: 10px;
            padding: 12px;
            border-right: 1px solid rgba(255, 255, 255, 0.09);
            background-color: rgba(255, 255, 255, 0.025);
            box-sizing: border-box;
        }

        .ai-sidebar-head {
            display: flex;
            flex-direction: row;
            align-items: center;
            justify-content: space-between;
            gap: 8px;
            flex-shrink: 0;
        }

        .ai-sidebar-heading {
            color: #cfd6e4;
            font-size: 13px;
            font-weight: 600;
        }

        .ai-session-scroll {
            flex: 1;
            min-height: 0;
            width: 100%;
        }

        .ai-session-list {
            display: flex;
            flex-direction: column;
            gap: 4px;
            width: 100%;
            min-width: 0;
            padding-right: 2px;
            box-sizing: border-box;
        }

        .ai-session-item {
            display: flex;
            flex-direction: row;
            align-items: center;
            width: 100%;
            padding: 7px 9px;
            border: 1px solid transparent;
            border-radius: 6px;
            background-color: rgba(255, 255, 255, 0.03);
            box-sizing: border-box;
        }

        .ai-session-item:hover {
            background-color: rgba(255, 255, 255, 0.08);
        }

        .ai-session-item.is-selected {
            border-color: rgba(126, 166, 255, 0.45);
            background-color: rgba(94, 140, 255, 0.24);
        }

        .ai-session-title {
            flex: 1;
            min-width: 0;
            color: #e6ebf5;
            font-size: 12px;
            white-space: nowrap;
            overflow: hidden;
        }

        .ai-session-empty {
            color: #8e97ab;
            font-size: 12px;
            padding: 10px 4px;
        }

        .ai-sidebar-foot {
            display: flex;
            flex-direction: row;
            align-items: center;
            gap: 6px;
            flex-shrink: 0;
        }

        .ai-main {
            display: flex;
            flex-direction: column;
            flex: 1;
            min-width: 0;
            min-height: 0;
            gap: 10px;
            padding: 14px 16px;
            box-sizing: border-box;
        }

        .ai-header {
            display: flex;
            flex-direction: row;
            align-items: center;
            justify-content: space-between;
            gap: 12px;
            flex-shrink: 0;
            padding-bottom: 8px;
            border-bottom: 1px solid rgba(255, 255, 255, 0.08);
        }

        .ai-header-title {
            color: #f7f9fd;
            font-size: 16px;
            font-weight: 700;
            white-space: nowrap;
            overflow: hidden;
        }

        .ai-header-meta {
            color: #9aa4b8;
            font-size: 11px;
            white-space: nowrap;
            overflow: hidden;
            flex-shrink: 1;
        }

        .ai-messages-scroll {
            flex: 1;
            min-height: 0;
            width: 100%;
        }

        .ai-messages {
            display: flex;
            flex-direction: column;
            gap: 14px;
            width: 100%;
            min-width: 0;
            padding-right: 4px;
            box-sizing: border-box;
        }

        .ai-empty {
            display: flex;
            flex-direction: column;
            align-items: center;
            gap: 6px;
            padding: 48px 16px;
        }

        .ai-empty-title {
            color: #cfd6e4;
            font-size: 15px;
            font-weight: 600;
        }

        .ai-empty-hint {
            color: #8e97ab;
            font-size: 12px;
            line-height: 1.5;
        }

        .ai-message {
            display: flex;
            flex-direction: column;
            gap: 5px;
            width: 100%;
            min-width: 0;
            padding: 10px 12px;
            border: 1px solid rgba(255, 255, 255, 0.08);
            border-radius: 10px;
            box-sizing: border-box;
        }

        .ai-message.is-user {
            background-color: rgba(94, 140, 255, 0.14);
            border-color: rgba(126, 166, 255, 0.28);
        }

        .ai-message.is-assistant {
            background-color: rgba(255, 255, 255, 0.04);
        }

        .ai-message-role {
            color: #8e97ab;
            font-size: 11px;
            font-weight: 600;
        }

        .ai-message-text {
            color: #eef1f7;
            font-size: 13px;
            line-height: 1.55;
            white-space: pre-wrap;
            word-break: break-word;
            user-select: text;
        }

        .ai-message-markdown {
            width: 100%;
            min-width: 0;
        }

        .ai-error {
            display: flex;
            flex-direction: row;
            align-items: center;
            gap: 8px;
            flex-shrink: 0;
            padding: 8px 10px;
            border: 1px solid rgba(255, 120, 130, 0.4);
            border-radius: 8px;
            background-color: rgba(112, 28, 38, 0.9);
            box-sizing: border-box;
        }

        .ai-error-text {
            flex: 1;
            min-width: 0;
            color: #ffe1e4;
            font-size: 12px;
            line-height: 1.4;
            word-break: break-word;
        }

        .ai-error-close {
            display: flex;
            align-items: center;
            justify-content: center;
            padding: 2px 6px;
            border-radius: 4px;
            flex-shrink: 0;
        }

        .ai-error-close:hover {
            background-color: rgba(255, 255, 255, 0.12);
        }

        .ai-error-close-text {
            color: #ffd0d6;
            font-size: 14px;
        }

        .ai-composer {
            display: flex;
            flex-direction: row;
            align-items: flex-end;
            gap: 8px;
            flex-shrink: 0;
            width: 100%;
            min-width: 0;
            box-sizing: border-box;
        }

        .ai-input-wrap {
            display: flex;
            flex: 1;
            min-width: 0;
        }

        .ai-input {
            display: block;
            flex: 1;
            width: 100%;
            min-width: 0;
            height: 74px;
            padding: 0;
            border: 1px solid rgba(255, 255, 255, 0.14) !important;
            border-radius: 8px !important;
            background-color: rgba(255, 255, 255, 0.07) !important;
            box-sizing: border-box;
        }

        .ai-input > [part="input"] {
            display: block;
            width: 100%;
            height: 100%;
            min-width: 0;
            min-height: 0;
            padding: 8px 10px;
            border: 0 !important;
            border-radius: 0;
            background-color: transparent !important;
            color: #f5f7fb !important;
            font-size: 13px;
            line-height: 1.45;
            outline: none !important;
            box-sizing: border-box;
        }

        .ai-input:focus-within {
            border-color: rgba(120, 166, 255, 0.9) !important;
            background-color: rgba(255, 255, 255, 0.10) !important;
            outline: none !important;
        }

        .ai-input > [part="input"]::placeholder {
            color: #8e97ab;
        }

        .ai-btn {
            display: flex;
            align-items: center;
            justify-content: center;
            min-width: 64px;
            padding: 7px 14px;
            border: 1px solid rgba(255, 255, 255, 0.14);
            border-radius: 7px;
            background-color: rgba(255, 255, 255, 0.06);
            box-sizing: border-box;
            flex-shrink: 0;
        }

        .ai-btn:hover {
            background-color: rgba(255, 255, 255, 0.11);
        }

        .ai-btn-small {
            min-width: 0;
            padding: 5px 10px;
            border-radius: 6px;
        }

        .ai-btn.is-primary {
            border-color: rgba(126, 166, 255, 0.55);
            background-color: rgba(94, 140, 255, 0.34);
        }

        .ai-btn.is-primary:hover {
            background-color: rgba(94, 140, 255, 0.48);
        }

        .ai-btn.is-stop {
            border-color: rgba(255, 120, 130, 0.55);
            background-color: rgba(180, 60, 70, 0.38);
        }

        .ai-btn.is-stop:hover {
            background-color: rgba(190, 70, 80, 0.5);
        }

        .ai-btn.is-danger {
            border-color: rgba(255, 120, 130, 0.35);
        }

        .ai-btn.is-danger:hover {
            background-color: rgba(180, 60, 70, 0.35);
        }

        .ai-btn-text {
            color: #dfe5f2;
            font-size: 12px;
            white-space: nowrap;
        }

        .ai-btn.is-primary .ai-btn-text {
            color: #ffffff;
            font-weight: 600;
        }

        .ai-settings-root {
            display: flex;
            flex-direction: column;
            width: 100%;
            height: 100%;
            min-width: 0;
            min-height: 0;
            padding: 18px 20px;
            gap: 12px;
            background-color: rgba(22, 24, 31, 0.94);
            color: #f2f4f8;
            box-sizing: border-box;
        }

        .ai-settings-scroll {
            flex: 1;
            min-height: 0;
            width: 100%;
        }

        .ai-settings-body {
            display: flex;
            flex-direction: column;
            gap: 12px;
            width: 100%;
            min-width: 0;
            padding-right: 4px;
            box-sizing: border-box;
        }

        .ai-settings-title {
            color: #f7f9fd;
            font-size: 18px;
            font-weight: 700;
        }

        .ai-settings-hint {
            color: #9aa4b8;
            font-size: 12px;
            line-height: 1.45;
        }

        .ai-field {
            display: flex;
            flex-direction: column;
            gap: 4px;
            min-width: 0;
            flex: 1;
        }

        .ai-field-label {
            color: #cfd6e4;
            font-size: 12px;
            font-weight: 600;
        }

        .ai-field-input {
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

        .ai-field-input > [part="input"] {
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

        .ai-field-input.is-multiline {
            height: 82px;
        }

        .ai-field-input.is-multiline > [part="input"] {
            height: 100%;
            min-height: 80px;
            padding: 8px 10px;
        }

        .ai-field-input:focus-within {
            border-color: rgba(120, 166, 255, 0.9) !important;
            background-color: rgba(255, 255, 255, 0.10) !important;
            outline: none !important;
        }

        .ai-field-input > [part="input"]::placeholder {
            color: #8e97ab;
        }

        .ai-settings-row {
            display: flex;
            flex-direction: row;
            gap: 12px;
            width: 100%;
            min-width: 0;
        }

        .ai-settings-actions {
            display: flex;
            flex-direction: row;
            align-items: center;
            justify-content: flex-end;
            gap: 8px;
            flex-shrink: 0;
            padding-top: 4px;
        }
        """;
}
