namespace KeyDeck.UI.About;

internal static class AboutStyles
{
    public const string Css = """
        :root {
            color: #f2f4f8;
            font-family: "Segoe UI Variable Text", "Microsoft YaHei UI", "Segoe UI", sans-serif;
            font-size: 13px;
        }

        .about-root {
            display: flex;
            flex-direction: column;
            width: 100%;
            height: 100%;
            min-width: 0;
            min-height: 0;
            gap: 12px;
            padding: 18px 20px;
            background-color: rgba(22, 24, 31, 0.92);
            color: #f2f4f8;
            box-sizing: border-box;
        }

        .about-header {
            display: flex;
            flex-direction: row;
            align-items: baseline;
            justify-content: space-between;
            gap: 12px;
            flex-shrink: 0;
        }

        .about-title {
            color: #f7f9fd;
            font-size: 20px;
            font-weight: 700;
        }

        .about-version {
            color: #9aa4b8;
            font-size: 12px;
        }

        .about-desc {
            color: #c4cad9;
            font-size: 12px;
            line-height: 1.55;
            flex-shrink: 0;
        }

        .about-card {
            display: flex;
            flex-direction: column;
            gap: 6px;
            padding: 10px 12px;
            border: 1px solid rgba(255, 255, 255, 0.10);
            border-radius: 10px;
            background-color: rgba(255, 255, 255, 0.04);
            box-sizing: border-box;
            flex-shrink: 0;
        }

        .about-label {
            color: #9aa4b8;
            font-size: 11px;
            font-weight: 600;
        }

        .about-link {
            padding: 6px 9px;
            border: 1px solid rgba(126, 166, 255, 0.35);
            border-radius: 7px;
            background-color: rgba(94, 140, 255, 0.14);
        }

        .about-link:hover {
            background-color: rgba(94, 140, 255, 0.26);
        }

        .about-link-text {
            color: #a9c6ff;
            font-size: 12px;
        }

        .about-hint {
            color: #8e97ab;
            font-size: 11px;
            line-height: 1.45;
        }

        .about-message {
            padding: 6px 9px;
            border: 1px solid rgba(255, 120, 130, 0.4);
            border-radius: 7px;
            background-color: rgba(112, 28, 38, 0.9);
            flex-shrink: 0;
        }

        .about-message-text {
            color: #f2f4f8;
            font-size: 12px;
        }

        .about-actions {
            display: flex;
            flex-direction: row;
            align-items: center;
            justify-content: flex-end;
            gap: 8px;
            margin-top: auto;
            flex-shrink: 0;
        }

        .about-btn {
            display: flex;
            align-items: center;
            justify-content: center;
            min-width: 72px;
            padding: 6px 12px;
            border: 1px solid rgba(255, 255, 255, 0.14);
            border-radius: 7px;
            background-color: rgba(255, 255, 255, 0.06);
            box-sizing: border-box;
        }

        .about-btn:hover {
            background-color: rgba(255, 255, 255, 0.12);
        }

        .about-btn.is-primary {
            border-color: rgba(126, 166, 255, 0.55);
            background-color: rgba(94, 140, 255, 0.34);
        }

        .about-btn.is-primary:hover {
            background-color: rgba(94, 140, 255, 0.48);
        }

        .about-btn-text {
            color: #eef2fa;
            font-size: 12px;
            font-weight: 600;
        }
        """;
}
