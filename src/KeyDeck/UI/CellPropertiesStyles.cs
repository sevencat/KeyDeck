namespace KeyDeck.UI;

internal static class CellPropertiesStyles
{
    public const string Css = """
        :root {
            color: #f2f4f8;
            font-family: "Segoe UI Variable Text", "Microsoft YaHei UI", "Segoe UI", sans-serif;
            font-size: 13px;
        }

        .props-root {
            display: flex;
            flex-direction: column;
            width: 100%;
            height: 100%;
            min-width: 0;
            min-height: 0;
            gap: 10px;
            padding: 14px 18px;
            background-color: rgba(22, 24, 31, 0.90);
            color: #f2f4f8;
            box-sizing: border-box;
        }

        .props-fields {
            display: flex;
            flex-direction: column;
            gap: 8px;
            min-width: 0;
        }

        .props-row {
            display: flex;
            flex-direction: row;
            align-items: center;
            gap: 10px;
            min-width: 0;
            flex-shrink: 0;
        }

        .props-label {
            width: 76px;
            flex: 0 0 76px;
            color: #b8c0d2;
            font-size: 12px;
            text-align: right;
            white-space: nowrap;
        }

        .props-control {
            flex: 1;
            min-width: 0;
            display: flex;
            flex-direction: row;
            align-items: center;
            gap: 8px;
        }

        .props-root input.props-input {
            display: block;
            flex: 1;
            width: 100%;
            height: 32px;
            min-width: 0;
            padding: 0 10px;
            border: 1px solid rgba(255, 255, 255, 0.14) !important;
            border-radius: 7px !important;
            background-color: rgba(12, 14, 20, 0.72) !important;
            color: #f2f4f8 !important;
            font-size: 13px;
            outline: none !important;
            box-sizing: border-box;
        }

        .props-root input.props-input:focus,
        .props-root input.props-input:focus-visible {
            border-color: rgba(126, 166, 255, 0.85) !important;
            background-color: rgba(12, 14, 20, 0.90) !important;
        }

        .props-root input.props-input::placeholder {
            color: #6f7a90;
        }

        .props-combo {
            display: flex !important;
            flex-direction: row !important;
            align-items: center !important;
            justify-content: space-between !important;
            flex: 1;
            width: 100%;
            min-width: 0;
            height: 32px;
            padding: 0 10px;
            border: 1px solid rgba(255, 255, 255, 0.14) !important;
            border-radius: 7px !important;
            background-color: rgba(12, 14, 20, 0.72) !important;
            color: #f2f4f8 !important;
            box-sizing: border-box;
            cursor: default;
        }

        .props-combo:hover {
            border-color: rgba(126, 166, 255, 0.55) !important;
            background-color: rgba(12, 14, 20, 0.86) !important;
        }

        .props-combo .aw-combobox-value {
            flex: 1;
            color: #f2f4f8 !important;
            font-size: 13px;
            text-align: left;
            white-space: nowrap;
            overflow: hidden;
            text-overflow: ellipsis;
        }

        .props-combo .aw-combobox-indicator {
            display: block;
            width: 0;
            height: 0;
            flex: none;
            margin-left: 8px;
            border: 0 !important;
            border-left: 4px solid transparent !important;
            border-right: 4px solid transparent !important;
            border-top: 5px solid #9aa4b8 !important;
            background: transparent !important;
            transform: none !important;
            box-sizing: content-box;
        }

        .aw-combobox-popup {
            background-color: #1b1e26 !important;
            border: 1px solid rgba(255, 255, 255, 0.14) !important;
            border-radius: 8px !important;
            padding: 4px !important;
            box-shadow: 0 8px 24px rgba(0, 0, 0, 0.45);
            z-index: 100;
        }

        .aw-combobox-item {
            padding: 6px 10px !important;
            border-radius: 6px;
            color: #e6ebf5 !important;
            font-size: 13px;
            background-color: transparent;
            cursor: default;
        }

        .aw-combobox-item:hover {
            background-color: rgba(94, 140, 255, 0.28) !important;
        }

        .props-btn {
            display: flex;
            align-items: center;
            justify-content: center;
            flex: none;
            padding: 6px 13px;
            border: 1px solid rgba(255, 255, 255, 0.14);
            border-radius: 7px;
            background-color: rgba(255, 255, 255, 0.06);
            box-sizing: border-box;
        }

        .props-btn:hover {
            background-color: rgba(255, 255, 255, 0.12);
        }

        .props-btn.is-primary {
            border-color: rgba(126, 166, 255, 0.6);
            background-color: rgba(94, 140, 255, 0.42);
        }

        .props-btn.is-primary:hover {
            background-color: rgba(94, 140, 255, 0.58);
        }

        .props-btn.is-disabled {
            opacity: 0.45;
        }

        .props-btn-text {
            color: #eef2fa;
            font-size: 12px;
            white-space: nowrap;
        }

        .props-btn.is-primary .props-btn-text {
            color: #ffffff;
            font-weight: 600;
        }

        .props-icon-box {
            display: flex;
            align-items: center;
            justify-content: center;
            flex: none;
            width: 32px;
            height: 32px;
            border: 1px solid rgba(255, 255, 255, 0.10);
            border-radius: 7px;
            background-color: rgba(255, 255, 255, 0.04);
            overflow: hidden;
        }

        .props-icon-fallback {
            display: flex;
            align-items: center;
            justify-content: center;
            width: 100%;
            height: 100%;
            border-radius: 6px;
        }

        .props-icon-initial {
            color: #ffffff;
            font-size: 14px;
            font-weight: 700;
        }

        .props-icon-path {
            flex: 1;
            min-width: 0;
            color: #8e97ab;
            font-size: 11px;
            white-space: nowrap;
            overflow: hidden;
            text-overflow: ellipsis;
        }

        .props-value {
            color: #e6ebf5;
            font-size: 13px;
            white-space: nowrap;
            overflow: hidden;
            text-overflow: ellipsis;
        }

        .props-hint {
            color: #8a93a6;
            font-size: 11px;
            line-height: 1.5;
        }

        .props-message {
            padding: 7px 10px;
            border: 1px solid rgba(255, 120, 130, 0.4);
            border-radius: 8px;
            background-color: rgba(112, 28, 38, 0.9);
            color: #ffe1e4;
            font-size: 12px;
            line-height: 1.45;
            flex-shrink: 0;
        }

        .props-actions {
            display: flex;
            flex-direction: row;
            align-items: center;
            justify-content: flex-end;
            gap: 8px;
            margin-top: auto;
            flex-shrink: 0;
        }
        """;
}
