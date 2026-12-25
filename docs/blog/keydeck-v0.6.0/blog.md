# 我用 .NET 11 + NativeAOT 写了个 Windows 轻量启动器：KeyDeck v0.6.0

平时用 Windows，一直想要一个「呼之即来、用完就走」的启动器：按一下快捷键，左边直接搜应用、功能和脚本，右边是一块像 CLaunch 一样的快捷启动面板。市面上当然有现成的工具，但自己写一个，最大的好处是——想加什么就加什么，还能顺便折腾一下 .NET 11 的 NativeAOT 和自研小脚本引擎。

这个项目叫 **KeyDeck**，目前更新到了 **v0.6.0**，已经开源在 GitHub：

- 仓库：<https://github.com/sevencat/KeyDeck>
- 下载：<https://github.com/sevencat/KeyDeck/releases/tag/v0.6.0>

## 它长什么样

主界面就是一块 820×460 的无边框亚克力窗口，默认 `Alt+Space` 呼出 / 隐藏：

![KeyDeck 主界面](01-main.png)

左边是搜索区：输入即过滤，应用、内置功能、脚本混排显示；右边是 CLaunch 风格的分组网格，默认 5×4，可以拖入文件 / 文件夹 / 快捷方式，也可以切分组、改网格尺寸。

窗口顶部的几个小图标分别是：脚本编辑器、设置、关于、固定（图钉）。「固定」之后窗口失焦不会自动隐藏，适合当临时小面板用。

## 脚本也能带参数：`gs 测试`

KeyDeck 内置了一个自己写的 AutoHotkey v2 子集解释器 **AutoHotkeySharp**（`ahk.dll`），不调用 `AutoHotkey64.exe`，也不依赖外部 AutoHotkey 安装。脚本放在 `%LocalAppData%\KeyDeck\Scripts` 下，保存后立刻注册成搜索条目。

v0.6.0 里我最喜欢的一个功能是：**搜索框直接给脚本传参**。比如放一个 `gs.ahk`：

```autohotkey
#Requires AutoHotkey v2.0

; Google 快捷搜索（带参数直接搜索，例如 gs 测试；无参数弹出输入框）
Keyword := ""
if (A_Args.Length > 0) {
    for Arg in A_Args {
        if (Keyword = "")
            Keyword := Arg
        else
            Keyword .= " " . Arg
    }
} else {
    IB := InputBox("请输入要搜索的关键词：", "Google 快捷搜索", "w360 h130")
    if (IB.Result = "Cancel")
        ExitApp()
    Keyword := IB.Value
}
Keyword := Trim(Keyword)
if (Keyword = "")
    ExitApp()
Run("https://www.google.com/search?q=" . UriEncode(Keyword))
ExitApp()
```

然后在搜索框输入 `gs 测试`：

![搜索 gs 测试](02-search-args.png)

`gs` 匹配到脚本，`测试` 会作为命令行参数放进 `A_Args`（1 基数组，对齐 AHK v2），脚本直接拼出 URL 用默认浏览器打开 Google 搜索；不带参数直接运行脚本时，仍然会弹出 `InputBox` 让你输入关键词。

`UriEncode` 是 AutoHotkeySharp 的内置函数：按 UTF-8 字节做 URL 编码，保留 `A-Z a-z 0-9 - . _ ~`，其余字节输出大写 `%XX`，省得每个脚本都复制一遍编码函数。

## 脚本管理：写、改、测、查都在一个窗口里

脚本编辑器没有用系统记事本，而是做成 KeyDeck 里的独立窗口：

![脚本管理窗口](03-script-manager.png)

- 左侧脚本列表，内置「清理回收站」置顶，用户脚本支持新建、编辑、保存、**重命名**、两步确认删除、重新扫描、打开脚本文件夹；
- 保存前会用 AutoHotkeySharp 做语法校验，错误会显示具体行列和原因，不会写坏原文件；
- 编辑区下方带「执行参数」和「执行」按钮：不用先保存就能直接跑当前源码，结果会在顶部消息条显示退出码、耗时和返回值；
- 脚本内容区是独立的滚动容器，滚轮只滚代码，不会再带着整个窗口一起滚。

写脚本时最怕忘函数名，所以窗口右上角加了一个「内置函数与语法」：

![内置函数与语法](04-script-help.png)

里面按「语法说明 / 内置变量 / 内置函数 / 常用说明与示例」分类，列了 `A_Args`、`A_Index`、`Format`、`UriEncode`、`Buffer` / `StrPut` / `NumGet`、`DataRead` / `SecretWrite`、`Gui` 等常用内容，查起来比翻文档快。

## 关于窗口

点了品牌行的信息图标，会打开关于窗口：

![关于 KeyDeck](05-about.png)

版本号、简介和 GitHub 地址都在里面，点地址或「打开 GitHub」会直接用默认浏览器打开仓库。

## 一些实现上的选择

- **AwAUI 0.3.20 + .NET 11**：纯 C# 自绘 UI，无 XAML / WPF / WinForms 依赖，界面直接用组件树 + CSS 样式表写；
- **NativeAOT 单文件**：Release 发布出来一个 `KeyDeck.exe`，约 23 MB，目标机器不用装 .NET 运行时；
- **BLite 5.4.1**：配置、功能开关、脚本元数据、脚本数据、DPAPI 机密、AI 会话都放在单个 `keydeck.blite` 里，旧版 `panels.json` 会在首次启动时自动迁移；
- **Zero-Reflection / AOT 友好**：JSON 用 `System.Text.Json` 源生成，Win32 用 `[LibraryImport]`，`.lnk` 直接按二进制格式解析，图标用 `SHGetFileInfoW` + `GetDIBits` 自己提取；
- **测试**：目前 Core / AutoHotkeySharp / App 三个测试项目一共 357 项单元测试，GitHub Actions 在推 `v*` 标签时自动跑测试、NativeAOT 发布并打包 `KeyDeck-<tag>-win-x64.zip` 创建 Release。

## 其他小功能

除了上面截图里的内容，KeyDeck 目前还包括：

- 开始菜单应用扫描与启动，支持 `Ctrl+Enter` 以管理员身份启动；
- CLaunch 分组面板：`Tab` / `Shift+Tab` / `Ctrl+1~9` / 滚轮切分组，空格子点开选择器，右键格子上菜单，支持属性对话框和从 `CLaunch.ini` 导入；
- 功能分组开关（设置页），关闭分组会隐藏入口但保留用户数据；
- 内置 AI 问答窗口（OpenAI 兼容接口、流式输出、AwAUI Arc Markdown 渲染、会话持久化，API Key 经 DPAPI 加密）；
- 脚本数据 `DataRead` / `DataWrite` 与机密 `SecretRead` / `SecretWrite`；
- 单实例、全局热键占用回退（`Alt+Space` → `Ctrl+Alt+Space`）、多屏光标所在屏幕居中、托盘菜单。

## 下载与使用

1. 到 Release 页面下载 `KeyDeck-v0.6.0-win-x64.zip`；
2. 解压后直接运行 `KeyDeck.exe`，程序启动后常驻托盘，按 `Alt+Space` 呼出；
3. 想写脚本的话，点顶部铅笔图标打开脚本管理，或者把 `.ahk` 文件丢进 `%LocalAppData%\KeyDeck\Scripts`。

项目还在持续迭代，AutoHotkeySharp 目前定位是 AHK v2 的常用子集（热键、`try/catch`、完整类与 COM 还没做），但日常写点小工具、启动器脚本已经够用了。如果你也喜欢折腾 Windows 小工具，欢迎来 GitHub 看看、提 Issue 或者点个 Star：

<https://github.com/sevencat/KeyDeck>

如果这篇文章对你有帮助，也欢迎点赞收藏，后续有更新我再继续写。
