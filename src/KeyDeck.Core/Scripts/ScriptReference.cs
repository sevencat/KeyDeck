namespace KeyDeck.Core.Scripts;

public sealed record ScriptReferenceEntry(string Title, string Text);

public sealed record ScriptReferenceSection(string Title, IReadOnlyList<ScriptReferenceEntry> Entries);

/// <summary>
/// Reference content shown in the script editor's built-in syntax and function help window.
/// Kept in Core so it can be unit tested without UI dependencies.
/// </summary>
public static class ScriptReference
{
    public const string DocumentTitle = "内置函数与语法";

    public static IReadOnlyList<ScriptReferenceSection> Sections { get; } =
    [
        new ScriptReferenceSection("语法说明",
        [
            E("注释", "; 行注释、/* 块注释 */。"),
            E("变量与表达式", "变量用 := 赋值（如 q := \"\"）；支持 . 拼接与 .= 追加、三元表达式、自增 / 赋值运算符。"),
            E("流程控制", "if / else、while、loop（A_Index 从 1 开始递增）、for ... in、break、continue、return、throw。"),
            E("函数", "函数定义 Name(Param := Default) { ... }；支持默认参数、可变参数与用于 GUI 事件的简单 lambda。"),
            E("作用域声明", "global / local / static 声明。"),
            E("数组 / 对象 / Map", "[1, 2]、{a: 1} 字面量，Object / Array / Map 构造与成员 / 下标访问。"),
            E("脚本参数", "启动参数保存在 A_Args（1 基数组）：在 KeyDeck 搜索框输入 gs 测试 时 A_Args[1] 为 \"测试\"，A_Args.Length 为参数个数。"),
            E("入口与退出", "顶部可写 #Requires AutoHotkey v2.0；调用 ExitApp() 可立即结束脚本（例如取消 InputBox 或关键词为空时）。"),
            E("暂不支持（P2）", "热键 / 热字串 / #HotIf、InputHook、OnMessage、SetTimer、try/catch、类与完整对象协议、COM / DllCall / CallbackCreate / NumPut 等。"),
        ]),
        new ScriptReferenceSection("内置变量",
        [
            E("A_Args", "脚本参数数组（1 基下标），支持 A_Args[1] 与 A_Args.Length / A_Args.Count；无参数时为空数组。"),
            E("A_Index", "Loop 当前迭代序号（1 基，嵌套循环取最内层，循环外为 0）。"),
            E("A_ScriptName / A_ScriptDir", "当前脚本名称 / 脚本所在目录。"),
            E("A_WorkingDir", "当前工作目录，可读写。"),
            E("A_ScriptDataDir", "脚本专属数据目录 %LocalAppData%\\KeyDeck\\ScriptData\\<scriptId>\\。"),
            E("A_LineNumber / A_LastError", "当前行号 / 最近一次系统错误码。"),
            E("A_Clipboard", "剪贴板文本，可读写。"),
            E("系统与环境", "A_Now、A_TickCount、A_MyDocuments、A_AppData、A_Temp、A_WinDir、A_ProgramFiles、A_UserName、A_ComputerName、A_IsAdmin、A_ScreenWidth、A_ScreenHeight。"),
        ]),
        new ScriptReferenceSection("内置函数",
        [
            E("字符串 / 正则", "StrLen、SubStr、InStr、StrReplace、StrLower、StrUpper、Trim、LTrim、RTrim、Chr、Ord、Format、UriEncode、StrSplit、StrCompare、RegExMatch、RegExReplace、IsDigit、IsAlpha、IsAlnum、IsSpace、IsUpper、IsLower、IsXDigit、IsInteger、IsFloat"),
            E("缓冲 / 内存", "Buffer、StrPut、NumGet"),
            E("文件 / 目录", "FileRecycleEmpty、FileRecycle、FileDelete、FileExist、FileCopy、FileMove、FileRead、FileAppend、DirCreate、DirDelete、SetWorkingDir、FileGetSize、FileGetTime、FileSetTime、FileGetAttributes、FileSetAttributes、DirExist、DirMove、DirCopy、FileSelect、DirSelect"),
            E("进程 / 执行 / 等待", "Run、RunWait、Sleep、ExitApp、Exit、ProcessExist、ProcessClose、ProcessWait、ProcessWaitClose"),
            E("键鼠 / 剪贴板", "Send、SendText、SendInput、SendPlay、Click、MouseMove、MouseClickDrag、CoordMode、SetKeyDelay、SetMouseDelay、ClipWait"),
            E("窗口", "WinExist、WinActive、WinActivate、WinWait、WinWaitActive、WinClose、WinMinimize、WinMaximize、WinRestore、WinMove、WinGetPos、WinGetTitle、WinGetClass、SetTitleMatchMode"),
            E("控件", "ControlGetText、ControlSetText、ControlGetPos、ControlClick"),
            E("注册表", "RegRead、RegWrite、RegDelete、RegDeleteKey、RegCreateKey"),
            E("交互 / 提示", "MsgBox、InputBox、ToolTip、TrayTip、SoundBeep、EnvGet、EnvSet"),
            E("数学", "Abs、Ceil、Floor、Round、Max、Min、Mod、Sqrt、Sin、Cos、Tan、ASin、ACos、ATan、ATan2、Ln、Log、Exp、Pow、IsNaN、Number、Integer、Float"),
            E("时间", "FormatTime、DateAdd、DateDiff"),
            E("对象 / 类型", "Object、Array、Map、String、Type、IsObject、IsNumber、Func"),
            E("脚本数据", "DataRead、DataWrite、DataDelete、SecretRead、SecretWrite、SecretDelete"),
            E("脚本 GUI / 菜单", "Gui、Menu、MenuBar"),
        ]),
        new ScriptReferenceSection("常用说明与示例",
        [
            E("UriEncode(Text)", "内置 URL 编码：按 UTF-8 字节编码，保留 A-Z a-z 0-9 - . _ ~，其余输出大写 %XX（例如 UriEncode(\"测试\") 返回 %E6%B5%8B%E8%AF%95）。"),
            E("Format(Fmt, ...)", "printf 风格格式化，如 Format(\"%{:02X}\", 10) 生成 %0A。"),
            E("InputBox", "返回对象：Result 为 \"OK\" 或 \"Cancel\"，Value 为输入内容；取消或无法显示时 Value 为空串。"),
            E("数据与机密", "DataRead / DataWrite / DataDelete 读写当前脚本专属 JSON 键值；SecretRead / SecretWrite / SecretDelete 读写 DPAPI 加密的敏感字符串。"),
            E("打开网址", "Run(\"https://www.google.com/search?q=\" . UriEncode(Keyword)) 使用默认浏览器打开链接。"),
            E("带参数示例", "if (A_Args.Length > 0) { Keyword := A_Args[1] } else { IB := InputBox(...); if (IB.Result = \"Cancel\") ExitApp(); Keyword := IB.Value }"),
        ]),
    ];

    static ScriptReferenceEntry E(string title, string text) => new(title, text);
}
