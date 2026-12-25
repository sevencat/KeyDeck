namespace KeyDeck.UI.ScriptUi;

internal static class ScriptUiStyles
{
    public const string Css = """
        :root {
            color: #f2f4f8;
            font-family: "Segoe UI Variable Text", "Microsoft YaHei UI", "Segoe UI", sans-serif;
            font-size: 13px;
        }

        .script-dialog {
            display: flex;
            flex-direction: column;
            width: 100%;
            height: 100%;
            min-width: 0;
            min-height: 0;
            padding: 16px 18px;
            gap: 12px;
            border: 1px solid rgba(255, 255, 255, 0.14);
            border-radius: 10px;
            background-color: rgba(24, 26, 33, 0.94);
            color: #f2f4f8;
            box-sizing: border-box;
        }

        .script-dialog-message {
            flex: 1;
            min-height: 0;
            color: #eef1f7;
            font-size: 13px;
            line-height: 1.5;
            white-space: pre-wrap;
            word-break: break-word;
            overflow: hidden;
        }

        .script-dialog-prompt {
            color: #cfd6e4;
            font-size: 13px;
            line-height: 1.45;
            white-space: pre-wrap;
            word-break: break-word;
        }

        .script-dialog-actions {
            display: flex;
            flex-direction: row;
            align-items: center;
            justify-content: flex-end;
            flex-shrink: 0;
            gap: 8px;
        }

        .script-btn {
            display: flex;
            align-items: center;
            justify-content: center;
            min-width: 70px;
            padding: 6px 14px;
            border: 1px solid rgba(255, 255, 255, 0.14);
            border-radius: 6px;
            background-color: rgba(255, 255, 255, 0.06);
            box-sizing: border-box;
        }

        .script-btn:hover {
            background-color: rgba(255, 255, 255, 0.11);
        }

        .script-btn.is-primary {
            border-color: rgba(126, 166, 255, 0.55);
            background-color: rgba(94, 140, 255, 0.34);
        }

        .script-btn.is-primary:hover {
            background-color: rgba(94, 140, 255, 0.48);
        }

        .script-btn-text {
            color: #dfe5f2;
            font-size: 12px;
            white-space: nowrap;
        }

        .script-btn.is-primary .script-btn-text {
            color: #ffffff;
            font-weight: 600;
        }

        .script-input {
            display: block;
            width: 100%;
            min-width: 0;
            height: 34px;
            padding: 0;
            border: 1px solid rgba(255, 255, 255, 0.14) !important;
            border-radius: 7px !important;
            background-color: rgba(255, 255, 255, 0.07) !important;
            box-sizing: border-box;
        }

        .script-input > [part="input"] {
            display: block;
            width: 100%;
            height: 100%;
            min-width: 0;
            min-height: 0;
            padding: 0 10px;
            border: 0 !important;
            border-radius: 0;
            background-color: transparent !important;
            color: #f5f7fb !important;
            font-size: 13px;
            outline: none !important;
            box-sizing: border-box;
        }

        .script-input:focus-within {
            border-color: rgba(120, 166, 255, 0.9) !important;
            background-color: rgba(255, 255, 255, 0.10) !important;
            outline: none !important;
        }

        .script-input > [part="input"]::placeholder {
            color: #8e97ab;
        }

        .script-tooltip {
            display: flex;
            align-items: center;
            width: 100%;
            height: 100%;
            padding: 6px 10px;
            border: 1px solid rgba(255, 255, 255, 0.16);
            border-radius: 8px;
            background-color: rgba(20, 22, 28, 0.94);
            color: #f2f4f8;
            font-family: "Segoe UI Variable Text", "Microsoft YaHei UI", "Segoe UI", sans-serif;
            font-size: 12px;
            box-sizing: border-box;
        }

        .script-tooltip-text {
            color: #f2f4f8;
            font-size: 12px;
            line-height: 1.35;
            white-space: pre-wrap;
            word-break: break-word;
        }

        .script-gui-root {
            display: flex;
            flex-direction: column;
            width: 100%;
            height: 100%;
            padding: 14px 16px;
            gap: 8px;
            background-color: rgba(24, 26, 33, 0.96);
            color: #f2f4f8;
            box-sizing: border-box;
        }

        .script-gui-menubar {
            flex-shrink: 0;
            width: 100%;
        }

        .script-gui-scroll {
            flex: 1;
            width: 100%;
            min-height: 0;
        }

        .script-gui-stack {
            display: flex;
            flex-direction: column;
            gap: 8px;
            width: 100%;
        }

        .script-gui-field {
            display: flex;
            flex-direction: column;
            min-width: 0;
        }

        .script-gui-text {
            color: #eef1f7;
            font-size: 13px;
            line-height: 1.45;
            white-space: pre-wrap;
            word-break: break-word;
        }

        .script-gui-text.is-selectable {
            user-select: text;
        }

        .script-gui-listview {
            display: flex;
            flex-direction: column;
            width: 100%;
            min-width: 0;
            gap: 4px;
        }

        .script-gui-listview-list {
            width: 100%;
            min-width: 0;
            min-height: 80px;
        }

        .script-listview-header {
            display: flex;
            flex-direction: row;
            align-items: center;
            width: 100%;
            padding: 2px 4px;
            border-bottom: 1px solid rgba(255, 255, 255, 0.12);
            box-sizing: border-box;
        }

        .script-listview-header-cell {
            flex: 1;
            min-width: 0;
            padding: 3px 6px;
            box-sizing: border-box;
        }

        .script-listview-header-text {
            color: #cfd6e4;
            font-size: 12px;
            font-weight: 600;
            white-space: nowrap;
        }

        .script-listview-row {
            display: flex;
            flex-direction: row;
            align-items: center;
            width: 100%;
            min-width: 0;
        }

        .script-listview-cell {
            flex: 1;
            min-width: 0;
            padding: 3px 6px;
            box-sizing: border-box;
        }

        .script-listview-cell-text {
            color: #eef1f7;
            font-size: 12px;
            white-space: nowrap;
            overflow: hidden;
        }

        .script-gui-treeview {
            width: 100%;
            min-width: 0;
            min-height: 100px;
            border: 1px solid rgba(255, 255, 255, 0.14);
            border-radius: 7px;
            background-color: rgba(255, 255, 255, 0.04);
            box-sizing: border-box;
        }

        .script-tree-item {
            color: #eef1f7;
            font-size: 12px;
            white-space: nowrap;
        }

        .script-gui-edit {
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

        .script-gui-edit > [part="input"] {
            display: block;
            width: 100%;
            height: 100%;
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

        .script-gui-edit.is-multiline {
            min-height: 80px;
        }

        .script-gui-edit.is-multiline > [part="input"] {
            padding: 8px 10px;
        }

        .script-gui-edit:focus-within {
            border-color: rgba(120, 166, 255, 0.9) !important;
            background-color: rgba(255, 255, 255, 0.10) !important;
            outline: none !important;
        }

        .script-gui-button {
            min-width: 80px;
        }

        .script-gui-progress {
            width: 100%;
            min-width: 120px;
        }

        .script-gui-group {
            display: block;
            width: 100%;
            padding: 10px 12px;
            border: 1px solid rgba(255, 255, 255, 0.14);
            border-radius: 8px;
            background-color: rgba(255, 255, 255, 0.03);
            box-sizing: border-box;
        }

        .script-gui-group-inner {
            display: flex;
            flex-direction: column;
            gap: 6px;
        }

        .script-gui-group-title {
            color: #cfd6e4;
            font-size: 12px;
            font-weight: 600;
        }

        .script-gui-group-body {
            display: flex;
            flex-direction: column;
            gap: 6px;
            width: 100%;
        }

        .script-menu {
            display: flex;
            flex-direction: column;
            width: 100%;
            height: 100%;
            padding: 5px;
            gap: 2px;
            border: 1px solid rgba(255, 255, 255, 0.14);
            border-radius: 8px;
            background-color: rgba(24, 26, 33, 0.96);
            box-sizing: border-box;
            overflow: hidden;
        }

        .script-menu-item {
            display: flex;
            align-items: center;
            padding: 5px 10px;
            border-radius: 5px;
        }

        .script-menu-item:hover {
            background-color: rgba(255, 255, 255, 0.09);
        }

        .script-menu-item.is-sub {
            padding-left: 20px;
        }

        .script-menu-item.is-disabled {
            opacity: 0.45;
        }

        .script-menu-item.is-disabled:hover {
            background-color: transparent;
        }

        .script-menu-submenu {
            display: flex;
            flex-direction: column;
            gap: 2px;
            width: 100%;
        }

        .script-menu-item-text {
            color: #eef1f7;
            font-size: 12px;
            white-space: nowrap;
        }

        .script-menu-separator {
            height: 1px;
            margin: 3px 6px;
            background-color: rgba(255, 255, 255, 0.12);
        }
        """;
}
