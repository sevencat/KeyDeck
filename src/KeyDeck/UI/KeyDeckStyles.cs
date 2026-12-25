namespace KeyDeck.UI;

internal static class KeyDeckStyles
{
    public const string Css = """
        :root {
            background-color: transparent;
            color: #f2f4f8;
            font-family: "Segoe UI Variable Text", "Microsoft YaHei UI", "Segoe UI", sans-serif;
            font-size: 13px;
        }

        #keydeck-root {
            width: 100%;
            height: 100%;
        }

        .shell {
            display: flex;
            width: 100%;
            height: 100%;
            gap: 1px;
            overflow: hidden;
            border: 1px solid rgba(255, 255, 255, 0.14);
            border-radius: 12px;
            background-color: rgba(255, 255, 255, 0.08);
            box-sizing: border-box;
        }

        .layout-left-right {
            flex-direction: row;
        }

        .layout-top-bottom {
            flex-direction: column;
        }

        .pane {
            display: flex;
            flex-direction: column;
            min-width: 0;
            min-height: 0;
            overflow: hidden;
        }

        .search-pane {
            position: relative;
            padding: 14px 14px 12px;
            background-color: rgba(18, 20, 26, 0.86);
        }

        .claunch-pane {
            padding: 10px 12px 12px;
            background-color: rgba(28, 30, 38, 0.84);
        }

        .brand-row {
            display: flex;
            align-items: center;
            justify-content: space-between;
            gap: 8px;
        }

        .brand {
            font-size: 14px;
            font-weight: 700;
            letter-spacing: 0.3px;
            color: #f4f6fb;
        }

        .brand-actions {
            display: flex;
            flex-direction: row;
            align-items: center;
            gap: 6px;
        }

        .pin-toggle {
            display: flex;
            align-items: center;
            justify-content: center;
            width: 26px;
            height: 26px;
            padding: 0;
            border: 1px solid rgba(255, 255, 255, 0.12);
            border-radius: 6px;
            background-color: rgba(255, 255, 255, 0.04);
            color: #9aa4b8;
            font-size: 11px;
            box-sizing: border-box;
            flex-shrink: 0;
        }

        .pin-toggle:hover {
            background-color: rgba(255, 255, 255, 0.09);
            color: #dfe5f2;
        }

        .pin-toggle.is-active {
            border-color: rgba(126, 166, 255, 0.55);
            background-color: rgba(94, 140, 255, 0.34);
            color: #ffffff;
        }

        .pin-toggle-icon {
            font-family: "Segoe Fluent Icons", "Segoe MDL2 Assets";
            font-size: 13px;
            line-height: 1;
            color: inherit;
        }

        .hotkey-badge {
            padding: 2px 8px;
            border: 1px solid rgba(255, 255, 255, 0.12);
            border-radius: 6px;
            background-color: rgba(255, 255, 255, 0.06);
            color: #aab3c7;
            font-size: 11px;
        }

        .search-box {
            margin-top: 10px;
        }

        .search-input {
            display: block;
            width: 100%;
        }

        .search-input input,
        input#keydeck-search {
            display: block;
            width: 100%;
            height: 40px;
            min-width: 0;
            padding: 0 12px;
            border: 1px solid rgba(255, 255, 255, 0.14) !important;
            border-radius: 9px !important;
            background-color: rgba(255, 255, 255, 0.07) !important;
            color: #f5f7fb !important;
            font-size: 15px;
            outline: none !important;
        }

        .search-input input:focus,
        .search-input input:focus-visible,
        input#keydeck-search:focus,
        input#keydeck-search:focus-visible {
            border-color: rgba(120, 166, 255, 0.9) !important;
            background-color: rgba(255, 255, 255, 0.10) !important;
            outline: none !important;
        }

        .search-input input::placeholder,
        input#keydeck-search::placeholder {
            color: #8e97ab;
        }

        .results {
            flex: 1;
            min-height: 0;
            display: flex;
            flex-direction: column;
            gap: 2px;
            margin-top: 10px;
            overflow: hidden;
        }

        .result-row {
            flex: 0 0 42px;
            height: 42px;
            display: flex;
            flex-direction: row;
            align-items: center;
            gap: 10px;
            min-width: 0;
            padding: 0 8px;
            border: 1px solid transparent;
            border-radius: 8px;
            background-color: rgba(255, 255, 255, 0.025);
            box-sizing: border-box;
        }

        .result-row:hover {
            background-color: rgba(255, 255, 255, 0.06);
        }

        .result-row.is-selected {
            border-color: rgba(126, 166, 255, 0.5);
            background-color: rgba(94, 140, 255, 0.24);
        }

        .result-icon {
            flex: 0 0 28px;
            width: 28px;
            height: 28px;
            display: flex;
            align-items: center;
            justify-content: center;
            border-radius: 6px;
            overflow: hidden;
        }

        .result-icon-fallback {
            color: #ffffff;
        }

        .result-initial {
            color: #ffffff;
            font-size: 14px;
            font-weight: 700;
        }

        .result-text {
            flex: 1;
            min-width: 0;
            display: flex;
            flex-direction: column;
            gap: 1px;
        }

        .result-title {
            color: #f5f7fb;
            font-size: 13px;
            font-weight: 600;
            white-space: nowrap;
            overflow: hidden;
            text-overflow: ellipsis;
        }

        .result-subtitle {
            color: #8e97ab;
            font-size: 11px;
            white-space: nowrap;
            overflow: hidden;
            text-overflow: ellipsis;
        }

        .result-badge {
            flex: 0 0 auto;
            display: flex;
            align-items: center;
            justify-content: center;
            padding: 2px 7px;
            border: 1px solid rgba(255, 255, 255, 0.12);
            border-radius: 999px;
            background-color: rgba(255, 255, 255, 0.06);
            box-sizing: border-box;
        }

        .result-badge-text {
            color: #aab3c7;
            font-size: 10px;
            line-height: 14px;
            white-space: nowrap;
        }

        .result-badge.kind-feature {
            border-color: rgba(126, 166, 255, 0.45);
            background-color: rgba(94, 140, 255, 0.20);
        }

        .result-badge.kind-feature .result-badge-text {
            color: #cfe0ff;
        }

        .result-badge.kind-script {
            border-color: rgba(255, 200, 120, 0.4);
            background-color: rgba(255, 180, 80, 0.14);
        }

        .result-badge.kind-script .result-badge-text {
            color: #ffe0b0;
        }

        .result-badge.kind-ai {
            border-color: rgba(190, 150, 255, 0.45);
            background-color: rgba(150, 100, 255, 0.18);
        }

        .result-badge.kind-ai .result-badge-text {
            color: #e2d2ff;
        }

        .error-toast {
            position: absolute;
            left: 12px;
            right: 12px;
            bottom: 10px;
            padding: 6px 10px;
            border: 1px solid rgba(255, 120, 130, 0.4);
            border-radius: 8px;
            background-color: rgba(112, 28, 38, 0.94);
            z-index: 10;
        }

        .error-text {
            color: #ffe1e4;
            font-size: 12px;
            white-space: nowrap;
            overflow: hidden;
            text-overflow: ellipsis;
        }

        .empty-state {
            flex: 1;
            display: flex;
            flex-direction: column;
            align-items: center;
            justify-content: center;
            gap: 6px;
            border: 1px dashed rgba(255, 255, 255, 0.12);
            border-radius: 10px;
        }

        .empty-title {
            color: #dde2ee;
            font-size: 14px;
            font-weight: 600;
        }

        .empty-hint {
            color: #8e97ab;
            font-size: 12px;
        }

        .claunch-root {
            display: flex;
            flex-direction: column;
            width: 100%;
            height: 100%;
            min-width: 0;
            min-height: 0;
            gap: 8px;
        }

        .claunch-tabs {
            display: flex;
            flex-direction: row;
            align-items: center;
            flex-wrap: wrap;
            flex-shrink: 0;
            gap: 4px;
            padding-bottom: 8px;
            border-bottom: 1px solid rgba(255, 255, 255, 0.09);
        }

        .claunch-tab {
            padding: 4px 11px;
            border: 1px solid transparent;
            border-radius: 6px;
            background-color: rgba(255, 255, 255, 0.04);
            color: #c4cad9;
            font-size: 12px;
            white-space: nowrap;
        }

        .claunch-tab:hover {
            background-color: rgba(255, 255, 255, 0.09);
        }

        .claunch-tab.is-active {
            border-color: rgba(126, 166, 255, 0.5);
            background-color: rgba(94, 140, 255, 0.26);
            color: #ffffff;
            font-weight: 600;
        }

        .claunch-tab-label {
            color: inherit;
            font-size: 12px;
        }

        .claunch-tab-add {
            display: flex;
            align-items: center;
            justify-content: center;
            min-width: 26px;
            height: 26px;
            border: 1px dashed rgba(255, 255, 255, 0.2);
            border-radius: 6px;
            background-color: rgba(255, 255, 255, 0.02);
        }

        .claunch-tab-add:hover {
            border-color: rgba(126, 166, 255, 0.55);
            background-color: rgba(94, 140, 255, 0.18);
        }

        .claunch-tab-add-text {
            color: #c4cad9;
            font-size: 15px;
            line-height: 15px;
        }

        .claunch-grid-size {
            margin-left: auto;
            padding: 3px 8px;
            border: 1px solid rgba(255, 255, 255, 0.1);
            border-radius: 6px;
            background-color: rgba(255, 255, 255, 0.03);
        }

        .claunch-grid-size:hover {
            border-color: rgba(126, 166, 255, 0.45);
            background-color: rgba(255, 255, 255, 0.07);
        }

        .claunch-grid-size-text {
            color: #9aa4b8;
            font-size: 11px;
        }

        .claunch-body {
            flex: 1;
            min-height: 0;
            min-width: 0;
            display: flex;
            flex-direction: column;
        }

        .claunch-grid {
            flex: 1;
            min-height: 0;
            min-width: 0;
            display: grid;
            grid-template-columns: repeat(5, minmax(0, 1fr));
            grid-template-rows: repeat(4, minmax(0, 1fr));
            gap: 6px;
        }

        .claunch-cell {
            position: relative;
            display: flex;
            flex-direction: column;
            align-items: center;
            justify-content: center;
            gap: 5px;
            min-width: 0;
            min-height: 0;
            padding: 4px;
            border: 1px solid rgba(255, 255, 255, 0.05);
            border-radius: 8px;
            background-color: rgba(255, 255, 255, 0.03);
            box-sizing: border-box;
        }

        .claunch-cell-slot {
            display: flex;
            flex-direction: column;
            min-width: 0;
            min-height: 0;
        }

        .claunch-cell-slot > .claunch-cell {
            flex: 1;
            width: 100%;
        }

        .claunch-cell.is-unavailable {
            opacity: 0.45;
            border-style: dashed;
        }

        .claunch-tooltip-text {
            color: #f2f4f8;
            font-size: 12px;
            line-height: 1.4;
            white-space: pre-wrap;
            word-break: break-word;
        }

        .aw-tooltip {
            max-width: 280px;
            padding: 5px 9px;
            border: 1px solid rgba(255, 255, 255, 0.14);
            border-radius: 7px;
            background-color: #1b1e26;
            color: #f2f4f8;
            box-shadow: 0 6px 18px rgba(0, 0, 0, 0.45);
        }

        .aw-menu-content {
            min-width: 168px;
            padding: 4px;
            border: 1px solid rgba(255, 255, 255, 0.14);
            border-radius: 9px;
            background-color: #1b1e26;
            color: #e6ebf5;
            box-shadow: 0 10px 28px rgba(0, 0, 0, 0.5);
        }

        .aw-menu-content .aw-menu-item {
            color: #e6ebf5;
            font-size: 12px;
            min-height: 28px;
            padding: 5px 10px;
            border-radius: 6px;
        }

        .aw-menu-content .aw-menu-item:hover,
        .aw-menu-content .aw-menu-item:focus,
        .aw-menu-content .aw-menu-item[data-state="open"] {
            background-color: rgba(94, 140, 255, 0.30);
        }

        .aw-menu-content .aw-menu-item:disabled {
            opacity: 0.42;
        }

        .claunch-cell-badge {
            position: absolute;
            top: 3px;
            right: 4px;
            padding: 0 4px;
            border: 1px solid rgba(126, 166, 255, 0.4);
            border-radius: 4px;
            background-color: rgba(94, 140, 255, 0.22);
        }

        .claunch-cell-badge.is-script {
            border-color: rgba(255, 200, 120, 0.4);
            background-color: rgba(255, 180, 80, 0.16);
        }

        .claunch-cell-badge-text {
            color: #cfe0ff;
            font-size: 9px;
            line-height: 13px;
            white-space: nowrap;
        }

        .claunch-cell-badge.is-script .claunch-cell-badge-text {
            color: #ffe0b0;
        }

        .claunch-cell.is-filled:hover {
            border-color: rgba(126, 166, 255, 0.45);
            background-color: rgba(94, 140, 255, 0.18);
        }

        .claunch-cell.is-empty:hover {
            border-color: rgba(255, 255, 255, 0.14);
            background-color: rgba(255, 255, 255, 0.05);
        }

        .claunch-cell-title {
            width: 100%;
            color: #dce2ee;
            font-size: 11px;
            text-align: center;
            white-space: nowrap;
            overflow: hidden;
            text-overflow: ellipsis;
        }

        .claunch-icon-fallback {
            width: 36px;
            height: 36px;
            display: flex;
            align-items: center;
            justify-content: center;
            border-radius: 8px;
        }

        .claunch-initial {
            color: #ffffff;
            font-size: 16px;
            font-weight: 700;
        }

        .claunch-grid.is-compact .claunch-cell {
            gap: 1px;
            padding: 2px;
        }

        .claunch-grid.is-compact .claunch-cell-title {
            font-size: 10px;
            line-height: 12px;
        }

        .claunch-grid.is-compact .claunch-icon-fallback {
            width: 24px;
            height: 24px;
            border-radius: 6px;
        }

        .claunch-grid.is-compact .claunch-initial {
            font-size: 12px;
        }

        .claunch-grid.is-compact .icon-placeholder {
            width: 22px;
            height: 22px;
            border-radius: 6px;
        }

        .claunch-grid.is-compact .label-placeholder {
            width: 28px;
            height: 4px;
        }

        .icon-placeholder {
            width: 34px;
            height: 34px;
            border-radius: 8px;
            background-color: rgba(255, 255, 255, 0.08);
        }

        .label-placeholder {
            width: 42px;
            height: 6px;
            border-radius: 3px;
            background-color: rgba(255, 255, 255, 0.10);
        }

        .panel-editor {
            flex: 1;
            min-height: 0;
            display: flex;
            flex-direction: column;
            gap: 8px;
            padding: 4px 2px;
            overflow: hidden;
        }

        .panel-editor-title {
            color: #e8edf7;
            font-size: 13px;
            font-weight: 600;
        }

        .panel-field {
            display: flex;
            flex-direction: column;
            gap: 4px;
            min-width: 0;
        }

        .panel-field-label {
            color: #9aa4b8;
            font-size: 11px;
        }

        .panel-field-value {
            color: #dfe5f2;
            font-size: 12px;
            white-space: nowrap;
            overflow: hidden;
            text-overflow: ellipsis;
        }

        input#keydeck-panel-name,
        input#keydeck-panel-path,
        input#keydeck-panel-cols,
        input#keydeck-panel-rows,
        input#keydeck-panel-selector,
        .panel-input input {
            display: block;
            width: 100%;
            height: 32px;
            min-width: 0;
            padding: 0 10px;
            border: 1px solid rgba(255, 255, 255, 0.14) !important;
            border-radius: 7px !important;
            background-color: rgba(255, 255, 255, 0.07) !important;
            color: #f5f7fb !important;
            font-size: 13px;
            outline: none !important;
            box-sizing: border-box;
        }

        input#keydeck-panel-name:focus,
        input#keydeck-panel-name:focus-visible,
        input#keydeck-panel-path:focus,
        input#keydeck-panel-path:focus-visible,
        input#keydeck-panel-cols:focus,
        input#keydeck-panel-cols:focus-visible,
        input#keydeck-panel-rows:focus,
        input#keydeck-panel-rows:focus-visible,
        input#keydeck-panel-selector:focus,
        input#keydeck-panel-selector:focus-visible,
        .panel-input input:focus,
        .panel-input input:focus-visible {
            border-color: rgba(120, 166, 255, 0.9) !important;
            background-color: rgba(255, 255, 255, 0.10) !important;
            outline: none !important;
        }

        input#keydeck-panel-name::placeholder,
        input#keydeck-panel-path::placeholder,
        input#keydeck-panel-cols::placeholder,
        input#keydeck-panel-rows::placeholder,
        input#keydeck-panel-selector::placeholder,
        .panel-input input::placeholder {
            color: #8e97ab;
        }

        .panel-editor-error {
            color: #ff9aa4;
            font-size: 11px;
        }

        .panel-actions {
            display: flex;
            flex-direction: row;
            align-items: center;
            gap: 8px;
            margin-top: 2px;
        }

        .panel-btn {
            display: flex;
            align-items: center;
            justify-content: center;
            padding: 5px 13px;
            border: 1px solid rgba(255, 255, 255, 0.14);
            border-radius: 6px;
            background-color: rgba(255, 255, 255, 0.06);
        }

        .panel-btn:hover {
            background-color: rgba(255, 255, 255, 0.11);
        }

        .panel-btn-text {
            color: #dfe5f2;
            font-size: 12px;
            white-space: nowrap;
        }

        .panel-btn.is-primary {
            border-color: rgba(126, 166, 255, 0.55);
            background-color: rgba(94, 140, 255, 0.34);
        }

        .panel-btn.is-primary:hover {
            background-color: rgba(94, 140, 255, 0.48);
        }

        .panel-btn.is-primary .panel-btn-text {
            color: #ffffff;
            font-weight: 600;
        }

        .panel-btn.is-danger {
            border-color: rgba(255, 120, 130, 0.4);
            background-color: rgba(140, 40, 50, 0.35);
        }

        .panel-btn.is-danger:hover {
            background-color: rgba(160, 48, 60, 0.5);
        }

        .panel-btn.is-danger .panel-btn-text {
            color: #ffd7da;
        }

        .panel-selector {
            gap: 8px;
        }

        .panel-selector-list {
            flex: 1;
            min-height: 0;
            display: block;
        }

        .panel-selector-list-inner {
            display: flex;
            flex-direction: column;
            gap: 4px;
            padding-right: 2px;
        }

        .panel-selector-row {
            display: flex;
            flex-direction: row;
            align-items: center;
            gap: 8px;
            padding: 5px 7px;
            border: 1px solid rgba(255, 255, 255, 0.06);
            border-radius: 7px;
            background-color: rgba(255, 255, 255, 0.03);
            box-sizing: border-box;
        }

        .panel-selector-row:hover {
            background-color: rgba(255, 255, 255, 0.07);
        }

        .panel-selector-row.is-selected {
            border-color: rgba(126, 166, 255, 0.5);
            background-color: rgba(94, 140, 255, 0.24);
        }

        .panel-selector-glyph {
            flex: 0 0 26px;
            width: 26px;
            height: 26px;
            display: flex;
            align-items: center;
            justify-content: center;
            border-radius: 6px;
        }

        .panel-selector-glyph-text {
            color: #ffffff;
            font-size: 12px;
            font-weight: 700;
        }

        .panel-selector-text {
            flex: 1;
            min-width: 0;
            display: flex;
            flex-direction: column;
            gap: 1px;
        }

        .panel-selector-title {
            color: #eef2fa;
            font-size: 12px;
            font-weight: 600;
            white-space: nowrap;
            overflow: hidden;
            text-overflow: ellipsis;
        }

        .panel-selector-subtitle {
            color: #8e97ab;
            font-size: 11px;
            white-space: nowrap;
            overflow: hidden;
            text-overflow: ellipsis;
        }

        .panel-selector-badge {
            flex: 0 0 auto;
            padding: 1px 6px;
            border: 1px solid rgba(126, 166, 255, 0.4);
            border-radius: 5px;
            background-color: rgba(94, 140, 255, 0.18);
        }

        .panel-selector-badge.is-script {
            border-color: rgba(255, 200, 120, 0.4);
            background-color: rgba(255, 180, 80, 0.14);
        }

        .panel-selector-badge-text {
            color: #cfe0ff;
            font-size: 10px;
            white-space: nowrap;
        }

        .panel-selector-badge.is-script .panel-selector-badge-text {
            color: #ffe0b0;
        }

        .panel-selector-empty {
            padding: 18px 8px;
            display: flex;
            align-items: center;
            justify-content: center;
        }

        .panel-selector-empty-text {
            color: #8e97ab;
            font-size: 12px;
        }

        .panel-selector-mode {
            color: #8e97ab;
            font-size: 11px;
            flex-shrink: 0;
        }
        """;
}
