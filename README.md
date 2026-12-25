# KeyDeck

![KeyDeck](banner.jpg)

面向 Windows 的轻量级快速启动器：把「一侧即时搜索」和「另一侧 CLaunch 快捷启动面板」合二为一，追求毫秒级呼出、低内存占用与原生质感。

当前版本：**v0.6.0**

当前版本已包含：无边框亚克力窗口、全局热键、托盘、单实例、左右 / 上下双栏、开始菜单搜索与启动、CLaunch 分组网格与配置持久化；支持从 `CLaunch.ini` 导入分组与格子覆盖当前面板；BLite 单文件存储与旧 `panels.json` 自动迁移；内置 **AutoHotkeySharp** 脚本引擎（`ahk.dll`），提供内置「清理回收站」脚本、用户脚本目录、脚本数据 / 机密存储与可视化脚本管理（新建 / 编辑 / 保存 / 删除 / 重新扫描）；内置功能分组开关与设置页；内置 **AI 问答**（OpenAI 兼容流式对话、AwAUI Arc Markdown，`Enter` 发送 / `Shift+Enter` 换行）；右侧面板空格子选择器、多类型格子（应用 / 内置功能 / 脚本）与已填充格子右键菜单（打开所在文件夹 / 使用管理员启动 / 删除 / 项目属性对话框）。完整设计见 `docs/本期规划与设计.md`。

## 使用说明

### 启动与呼出

运行 `KeyDeck.exe`（NativeAOT 发布版为单文件，无需另装 .NET 运行时）。程序启动后不会弹出窗口，而是隐藏驻留系统托盘：

- 按 `Alt+Space` 呼出 / 隐藏窗口；若该组合已被其他程序占用，会自动回退为 `Ctrl+Alt+Space`（界面品牌行与托盘提示会显示实际热键）。
- 呼出时窗口显示在鼠标所在显示器的工作区中央，并自动聚焦搜索框、全选已有文字。
- 按 `Esc` 或点击其他窗口会隐藏；点击品牌行右侧的图钉按钮可切换固定 / 已固定（固定后窗口失焦也不会隐藏，再次点击恢复）；品牌行还提供图标按钮：铅笔（脚本编辑器，打开脚本管理窗口）、齿轮（设置）、信息（关于窗口显示版本号与 GitHub 地址 `https://github.com/sevencat/KeyDeck`，可点击地址或「打开 GitHub」在默认浏览器中访问），均带 `AriaLabel` 无障碍标签，无需先打开托盘菜单。
- 关闭窗口只是隐藏，进程继续驻留托盘；再次运行 `KeyDeck.exe` 会唤醒已有实例，不会启动第二个进程。
- 托盘菜单：单击图标切换显示 / 隐藏；右键提供「显示 / 隐藏」「设置…」「重新加载配置」「退出」。「重新加载配置」会先刷盘保存，再从 BLite 存储重读配置并刷新界面。

### 搜索与启动

- 在搜索框输入名称、关键字或首字母缩写（例如 `vsc`），结果实时过滤；`↑` / `↓`、`PageUp` / `PageDown` 或鼠标滚轮移动选中项。
- **脚本参数**：脚本条目支持以「脚本名 参数…」形式搜索并传参，余下内容按空白拆分为多个参数（双引号可保留空格，`""` 表示引号字符）传给脚本的 `A_Args`（与 AutoHotkey v2 对齐的 1 基数组）。例如创建脚本 `gs.ahk` 后输入 `gs 测试` 或 `gsai 测试`，会匹配脚本 `gs` / `gsai` 并以 `A_Args[1] == "测试"` 执行；脚本名含空格（如 `Google Search`）时优先匹配最长前缀。未带参数的脚本搜索、面板格子启动与普通应用 / 功能搜索行为不变。
- 搜索结果统一混排三类条目，并以徽标区分：**应用**（开始菜单快捷方式与 `.exe`）、**功能**（内置功能，如搜索「设置」进入设置页）、**脚本**（内置脚本如「清理回收站」，以及用户脚本，结果标记为「脚本」徽标）；AI 问答条目使用独立 AI 徽标。
- 每个结果行包含图标或首字徽标、名称与副标题（`{分组名} · {说明}`，例如 `脚本 · 清空系统回收站`）。
- `Enter` 或鼠标点击激活选中项；应用支持 `Ctrl+Enter` 以管理员身份启动（触发 UAC）。激活内置功能会打开对应窗口（设置 / AI 问答），激活脚本会在后台线程执行脚本（带参数查询时把参数写入 `A_Args`）。
- 空查询时仅列出应用；关闭某功能分组后，该分组的功能与脚本会立即从搜索中隐藏。
- 搜索范围为本机开始菜单快捷方式与 `.exe`（每次启动后台扫描，不写入数据库）。不包含插件、计算器、命令行、网页搜索、文件管理器、系统命令、Windows 设置等功能。

### 右侧 CLaunch 面板

- 分组标签：`Tab` / `Shift+Tab`、`Ctrl+1` ~ `Ctrl+9` 或面板滚轮切换分组；左键点击标签切换。
- 右键分组标签：编辑分组名称或删除分组（至少保留一个分组）；点击标签行末尾 `+` 新建分组并命名。
- 网格尺寸：点击标签行右侧的 `列×行` 按钮（默认 `5×4`）可修改列数 1~9、行数 1~6，格子总数即容量。
- **空格子左键**：弹出选择器，可添加任意类型的目标：
  - 顶部固定入口「浏览文件…」（选择 exe / lnk / bat / cmd 或其他文件）与「浏览文件夹…」；
  - 其下为当前可用目标列表：内置功能（如「设置」「AI 问答」）与脚本（如「清理回收站」），以「功能」/「脚本」徽标区分，副标题显示 `{分组名} · {说明}`；
  - 选择器内置搜索框（占位提示「搜索功能、脚本…」），支持输入过滤；`↑` / `↓` 选择、`Enter` 添加、`Esc` 取消，也可直接鼠标点击；
  - 已关闭分组的功能与脚本不会出现在列表中。
- **空格子右键**：打开手动编辑器，填写名称（留空则使用文件名）与路径（必填且必须存在）。
- **已填充格子左键**：启动目标——应用格子启动 exe / 文件 / 文件夹 / 快捷方式（按属性里设置的默认权限级别与窗口状态运行）；功能格子激活对应内置功能；脚本格子执行对应脚本。当前分组第 1 ~ 9 格也可在搜索框为空时用数字键 `1` ~ `9` 直接启动。
- **已填充格子右键**：弹出深色上下文菜单，包含「打开所在文件夹」「使用管理员启动」「删除」「属性」四项，不再原地编辑；其中前两项仅对应用格子可用，功能 / 脚本格子置灰。
  - 打开所在文件夹：应用格子通过资源管理器定位目标（`explorer.exe /select,"<目标路径>"`），目标是文件夹则直接打开；目标文件缺失但所在文件夹存在时打开该文件夹。
  - 使用管理员启动：以 `runas` 提权启动应用格子（会触发 UAC）。
  - 删除：直接从当前分组移除该格子并立即保存（不会删除功能或脚本本身）。
  - 属性：打开类似 CLaunch「项目属性」的独立对话框（标题「项目属性」，使用主程序图标）：
    - 应用格子：图标预览与「更改图标…」/「恢复默认」、名称、文件名 + 「浏览…」、参数、工作文件夹、窗口状态（正常 / 最大化 / 最小化）、权限级别（普通用户 / 管理员）、工具提示；点击「确定」校验并写回配置（文件名为空提示「文件名不能为空」，路径非法提示「文件名格式无效」）。
    - 功能 / 脚本格子：展示类型与当前目标（不可用时附带原因），可修改显示名称（留空使用目标默认名）。
- 目标不可用时（例如分组已关闭、功能已移除、脚本已删除、脚本文件不存在）格子显示不可用样式，左键启动会在界面提示具体原因（如「功能分组「AI 问答」已关闭」「脚本分组已关闭」「脚本不存在或已删除」）。
- 仍支持从资源管理器拖入文件、文件夹、快捷方式到面板，自动加入当前分组。
- 悬停提示：应用格子在属性里填写「工具提示」后，鼠标悬停会显示深色 Tooltip（约 400 ms 延迟）。
- 图标：应用格子与搜索结果图标按目标路径实时提取（`IconLocation` 优先，其次 `TargetPath`，最后 `SourcePath`；可在属性窗口「更改图标…」设置自定义图标），仅在内存中缓存，不写入磁盘；提取失败或功能 / 脚本格子显示首字色块。

### 导入 CLaunch 配置

- 入口：打开**设置**窗口，顶部「CLaunch 导入」卡片中的「导入 CLaunch 配置…」按钮。
- 导入窗口会预填默认路径 `D:\system\claunch\Data\CLaunch.ini`（不存在时依次回退 `%AppData%\CLaunch\CLaunch.ini`、`%LocalAppData%\CLaunch\CLaunch.ini`）；可点击「选择 ini…」通过系统文件对话框**手工选择** ini 文件，也可直接编辑路径输入框后按 `Enter` 或点击「导入并覆盖」。
- 导入会**覆盖当前面板**的分组与格子（布局方向与分栏比例保留），成功后立即写入 BLite 并刷新右侧面板；导入完成后窗口显示绿色摘要（分组数、格子数、跳过项明细，最多列出前 5 项）或红色错误原因（文件不存在、路径无效、未找到 `[PageNNN]` 页面、没有可导入的快捷项等），出错时不会覆盖当前面板。
- 支持编码：UTF-16 LE / UTF-16 BE（带 BOM 或按字节特征探测，CLaunch 默认的 `CLaunch.ini` 即为 UTF-16 LE）与 UTF-8（带 / 不带 BOM）。
- 映射规则：
  - `[PageNNN]` 节 → 一个分组，节内首个 `Name=` 作为分组名（缺省为 `分组 N`）；随后紧跟的 `[BtnNNN]` 节 → 该分组的应用格子（`App` 类型），`[SubMenus]` 等其他节不导入。
  - `Name` → 格子名称（留空时使用目标文件名）；`File` → 目标路径；`Parameter` → 启动参数；`Directory` → 工作目录（支持环境变量与相对路径，相对 CLaunch 根目录解析；根目录为 `CLaunch.exe` 所在目录，或当 ini 位于 `Data` 目录 / 其父目录有 `CLaunch.exe` 时取父目录）。
  - 排序：单元格位优先取 `ViewMode1Pos=x,y`，其次旧版 `Position` 数值，均无则保持文件顺序。
  - 跳过规则：子菜单项（含 `SubMenuIdx`）、`File` 为空的系统按钮（如「此电脑」「回收站」）、`shell:` 或 `::{` 开头的 Windows Shell 路径；`http` / `https` / `ftp` / `mailto` 链接按原样保留为目标；本机不存在的文件路径仍原样保留，便于拷贝配置后使用。
  - 网格自适应：从 `5×4` 起按最大分组项数自动扩展（先增行至 6，再增列至 9，上限 `9×6 = 54` 格）；超出容量的按钮会被忽略并在结果摘要中提示。

### 内置功能分组与设置

- 入口：托盘菜单「设置…」、主窗口品牌行「设置」按钮，或左侧搜索「设置」（英文关键字 `settings` / `preferences` 也可命中）。
- 设置窗口按分组展示功能开关（`Expander` + `ToggleSwitch`），修改立即生效并写入 BLite：

| 分组 | ID | 状态 | 说明 |
| --- | --- | --- | --- |
| 核心 | `core` | 始终开启（锁定） | 搜索、CLaunch 面板与设置 |
| 脚本 | `scripts` | 可开关 | 脚本搜索、内置「清理回收站」与用户脚本 |
| AI 问答 | `ai` | 可开关 | 内置 AI 对话与流式 Markdown 展示 |

- 关闭分组后：该分组的功能与脚本立即从左侧搜索和右侧面板选择器中隐藏，已打开的 AI 问答窗口会被关闭并取消正在进行的生成；尝试执行脚本会提示「脚本分组已关闭」；**用户数据（脚本数据、DPAPI 机密、AI 会话与消息等）保留**，重新开启后恢复可见。
- 重开程序后开关状态保持（持久化在 BLite 的 `FeatureGroups` 集合）。

### 脚本（AutoHotkeySharp）

KeyDeck 内置自研的 AutoHotkey v2 子集解释器 **AutoHotkeySharp**（程序集 `ahk.dll`，命名空间 `AHK`），用 C# 重写并静态链接进 KeyDeck，不调用 `AutoHotkey64.exe`，也不依赖外部 AutoHotkey 安装。

#### 内置脚本

- 「清理回收站」：固定 ID `builtin.clear-recycle-bin`，源码为 `FileRecycleEmpty()`，清空系统回收站；搜索「清理回收站」「清空回收站」「回收站」「recycle」均可命中，也可添加到右侧面板格子。

#### 用户脚本

- 将 `.ahk` 文件放入用户脚本目录，或通过设置页的**脚本管理**窗口新建 / 编辑，即可被发现并注册为搜索条目和面板目标：

```text
%LocalAppData%\KeyDeck\Scripts\*.ahk
```

- 脚本显示名默认为文件名（不含扩展名）；首个注释行（`;` 开头）作为描述（最多 200 字），没有注释时显示「用户脚本」；搜索关键字包含脚本名与「脚本」。
- 脚本元数据保存到 BLite 的 `Scripts` 集合；用户脚本 ID 为 `user.<内容 SHA-256 前 12 位>`，文件改名时按内容指纹保持原 ID 与数据关联；编辑同一文件名的内容保持原 ID。

#### 脚本管理与编辑

- 入口：主窗口品牌行「脚本编辑器」按钮，或设置窗口的「脚本管理」卡片 →「管理脚本…」，打开独立**脚本管理**窗口（820×620，可调整大小，带主程序图标）。窗口左侧为脚本列表（置顶显示内置「清理回收站」，其后为用户脚本，显示名称与文件名；文件缺失时标记「文件未找到」），右侧为编辑区；窗口头部提供「内置函数与语法」按钮，打开可滚动的速查窗口（语法说明、内置变量、按类别分组的内置函数与常用示例）。
- **内置脚本**（清理回收站）以只读方式展示源码，保存 / 删除按钮禁用，无法修改或删除。
- **新建脚本**：点击「＋ 新建」，填写文件名（可省略 `.ahk` 扩展名，自动补全；拒绝空名、非法字符、系统保留名与同名冲突）与脚本内容（AwAUI 多行输入框）。
- **保存 / 编辑**：修改文件名或内容后点击右下角「保存」（新建脚本时同样为「保存」，不再显示「创建脚本」）。保存前会用 AutoHotkeySharp 做语法校验，发现错误时显示具体行列与原因并拒绝写入，不会破坏原文件；校验通过后以 UTF-8（无 BOM）写入 `%LocalAppData%\KeyDeck\Scripts\<文件名>`，更新描述（取首个 `;` 注释行）、哈希与搜索 / 面板注册，立即生效，无需重启或手动重扫。
- **执行（测试）**：编辑区底部提供「执行参数（可选）」输入框（空格分隔、支持双引号，传给脚本 `A_Args`）与「执行」按钮；无需先保存即可在后台线程运行当前编辑区源码（同样先做语法校验，内置只读脚本不可执行测试），执行结果显示在顶部消息条：退出码、耗时与返回值（过长截断），失败时显示错误信息。
- **重命名**：点击编辑区底部「重命名」，在下方输入新文件名后点击「确认重命名」（或「取消」退出重命名）；也可直接修改文件名输入框后点击「保存」。重命名只改脚本文件，不写入编辑区未保存的源码，同时保留脚本 ID、脚本数据与机密，并立即刷新搜索与面板注册；其他脚本已使用的文件名或磁盘上未登记的 `同名.ahk` 会被拒绝。
- **脚本内容滚动**：脚本内容区是独立的滚动容器（带内部滚动条），鼠标滚轮或拖动滚动条只滚动脚本内容；标题、文件名、执行参数与底部操作按钮始终固定可见，不再滚动整个面板。
- **还原**：丢弃当前未保存的文件名与内容修改，恢复为已保存版本。
- **删除**：点击「删除」后按钮变为红色「确认删除」，再次点击才会删除脚本文件、BLite 元数据与搜索条目（避免误删）；脚本数据与 DPAPI 机密按既有策略保留。
- **重新扫描**：重新扫描脚本目录，加载外部新增或被外部编辑过的 `.ahk` 文件并刷新列表与编辑区。
- **打开脚本文件夹**：在资源管理器中打开 `%LocalAppData%\KeyDeck\Scripts`，便于用外部编辑器编辑后点击「重新扫描」。
- 所有操作结果（成功 / 警告 / 失败）显示在窗口顶部消息条中。
- 删除脚本文件后元数据与脚本数据默认保留，但会从搜索与面板中移除；把文件放回即可恢复。
- 示例（`hello.ahk`）：

```autohotkey
; 记录并问候
count := DataRead("count", 0)
count := count + 1
DataWrite("count", count)

ib := InputBox("请输入你的名字：", "问候")
name := ib.Value
if (ib.Result = "OK" && Trim(name) != "")
    MsgBox("你好，" name "！这是第 " count " 次运行。")
else
    MsgBox("你好！这是第 " count " 次运行。")
```

- 示例（`gs.ahk`，带参数直接搜索，无参数弹出输入框；在搜索框输入 `gs 测试` 时 `A_Args[1]` 为 `测试`）：

```autohotkey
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
; UriEncode 为 AutoHotkeySharp 内置函数，无需在脚本中自行定义
Run("https://www.google.com/search?q=" . UriEncode(Keyword))
ExitApp()
```

#### 脚本数据与机密

- `DataRead(Key, Default?)`：读取当前脚本专属的 JSON 键值（不存在时返回 `Default`，未提供则为空串）；`DataWrite(Key, Value)`：写入基础值、数组或 Map（JSON 序列化）；`DataDelete(Key)`：删除键值。数据按脚本 ID 隔离，存于 BLite 的 `ScriptData` 集合。
- `SecretRead(Name)` / `SecretWrite(Name, Value)` / `SecretDelete(Name)`：读写当前脚本的敏感字符串，经 Windows DPAPI（当前用户范围）加密后存入 `Secrets` 集合（`OwnerType="script"`、`OwnerId=脚本 ID`），明文不落盘。
- `A_ScriptDataDir`：脚本专属数据目录 `%LocalAppData%\KeyDeck\ScriptData\<scriptId>\`，用于大文件等不适合键值存储的数据。

#### 交互与 GUI

- 脚本中的对话框与提示走 KeyDeck 的 AwAUI 宿主（不使用原生控件）：`MsgBox`、`InputBox`、`FileSelect`（文件 / 保存 / 多选）、`DirSelect`、`ToolTip`（空文本关闭提示）、`TrayTip`。`InputBox` 返回 AHK v2 风格对象：`Result` 为 `"OK"` / `"Cancel"`，`Value` 为输入内容（取消或无法显示时为 `""`）。
- 声明式 GUI：`Gui()` 配合 `Add` / `AddText` / `AddEdit` / `AddButton` / `AddCheckBox` / `AddRadio` / `AddDropDownList` / `AddComboBox` / `AddListBox` / `AddProgress` / `AddGroupBox`，以及 `Show` / `Hide` / `Destroy` / `Submit` / `OnEvent` 等；`Menu()` / `MenuBar()` 提供菜单与菜单栏。窗口、控件与事件由 `ahk.dll` 的声明式 UI 模型描述，由 KeyDeck 侧用 AwAUI 控件渲染；脚本在后台线程运行，UI 调用经 dispatcher 投递到 UI 线程，事件排队回传。

#### 支持的语法与函数

- 语言子集：`;` 行注释与 `/* */` 块注释；中文标识符与注释；变量与表达式、三元表达式、自增 / 赋值运算符；`if` / `else`、`while`、`loop`、`for`、`return`、`break`、`continue`、`throw`；函数定义（默认参数与可变参数）、简单 lambda（用于 GUI 事件）；`global` / `local` / `static` 声明；数组字面量 `[...]`、对象字面量 `{...}`、`Object` / `Array` / `Map` 及成员 / 下标访问；字符串拼接、数值与布尔运算。
- 已实现函数（按类别）：

| 类别 | 函数 |
| --- | --- |
| 文件 / 目录 | `FileRecycleEmpty`、`FileRecycle`、`FileDelete`、`FileExist`、`FileCopy`、`FileMove`、`FileRead`、`FileAppend`、`DirCreate`、`DirDelete`、`SetWorkingDir`、`FileGetSize`、`FileGetTime`、`FileSetTime`、`FileGetAttributes`、`FileSetAttributes`、`DirExist`、`DirMove`、`DirCopy`、`FileSelect`、`DirSelect` |
| 进程 / 执行 / 等待 | `Run`、`RunWait`、`Sleep`、`ExitApp`、`Exit`、`ProcessExist`、`ProcessClose`、`ProcessWait`、`ProcessWaitClose` |
| 键鼠 / 剪贴板 | `Send`、`SendText`、`SendInput`、`SendPlay`、`Click`、`MouseMove`、`MouseClickDrag`、`CoordMode`、`SetKeyDelay`、`SetMouseDelay`、`ClipWait` |
| 窗口 | `WinExist`、`WinActive`、`WinActivate`、`WinWait`、`WinWaitActive`、`WinClose`、`WinMinimize`、`WinMaximize`、`WinRestore`、`WinMove`、`WinGetPos`、`WinGetTitle`、`WinGetClass`、`SetTitleMatchMode` |
| 控件 | `ControlGetText`、`ControlSetText`、`ControlGetPos`、`ControlClick` |
| 注册表 | `RegRead`、`RegWrite`、`RegDelete`、`RegDeleteKey`、`RegCreateKey` |
| 交互 / 提示 | `MsgBox`、`InputBox`、`ToolTip`、`TrayTip`、`SoundBeep`、`EnvGet`、`EnvSet` |
| 字符串 / 正则 | `StrLen`、`SubStr`、`InStr`、`StrReplace`、`StrLower`、`StrUpper`、`Trim`、`LTrim`、`RTrim`、`Chr`、`Ord`、`Format`、`UriEncode`、`StrSplit`、`StrCompare`、`RegExMatch`、`RegExReplace`、`IsDigit`、`IsAlpha`、`IsAlnum`、`IsSpace`、`IsUpper`、`IsLower`、`IsXDigit`、`IsInteger`、`IsFloat` |
| 缓冲 / 内存 | `Buffer`、`StrPut`、`NumGet` |
| 数学 | `Abs`、`Ceil`、`Floor`、`Round`、`Max`、`Min`、`Mod`、`Sqrt`、`Sin`、`Cos`、`Tan`、`ASin`、`ACos`、`ATan`、`ATan2`、`Ln`、`Log`、`Exp`、`Pow`、`IsNaN`、`Number`、`Integer`、`Float` |
| 时间 | `FormatTime`、`DateAdd`、`DateDiff` |
| 对象 / 类型 | `Object`、`Array`、`Map`、`String`、`Type`、`IsObject`、`IsNumber`、`Func` |
| 脚本数据 | `DataRead`、`DataWrite`、`DataDelete`、`SecretRead`、`SecretWrite`、`SecretDelete` |
| 脚本 GUI / 菜单 | `Gui`、`Menu`、`MenuBar` |

- `UriEncode(Text)`：内置 URL 编码函数，按 UTF-8 字节编码，保留 RFC 3986 非保留字符 `A-Z`、`a-z`、`0-9`、`-`、`.`、`_`、`~`，其余字节输出大写 `%XX`（例如 `UriEncode("测试")` 返回 `%E6%B5%8B%E8%AF%95`，空格编码为 `%20`）。
- 内置变量：`A_Now`、`A_TickCount`、`A_ScriptName`、`A_ScriptDir`、`A_WorkingDir`、`A_MyDocuments`、`A_AppData`、`A_Temp`、`A_WinDir`、`A_ProgramFiles`、`A_UserName`、`A_ComputerName`、`A_IsAdmin`、`A_ScreenWidth`、`A_ScreenHeight`、`A_Clipboard`、`A_LastError`、`A_LineNumber`、`A_ScriptDataDir`、`A_Args`（脚本参数数组，1 基下标，支持 `A_Args.Length` / `A_Args.Count`，无参数时为空数组）、`A_Index`（`Loop` 当前迭代序号，嵌套循环取最内层，循环外为 0）。
- 暂不支持（P2）：热键 / 热字串 / `#HotIf`、`InputHook`、`OnMessage`、`OnClipboardChange`、`SetTimer`、`#Persistent`、`Suspend/Pause/Reload`、`try/catch`、类与完整对象协议、COM / `DllCall` / `CallbackCreate` / `NumPut` / ActiveX 等。

### 内置 AI 问答

- 入口：左侧搜索「AI 问答」（关键字 `AI`、聊天、对话、问答、`chat`、`gpt` 等），或把「AI 问答」功能添加到右侧面板格子。
- 首次使用会自动打开设置面板；也可在 AI 窗口内点击侧栏「设置」随时修改。配置项：

| 字段 | 默认值 | 说明 |
| --- | --- | --- |
| Base URL | 空（占位提示 `https://api.openai.com/v1`） | OpenAI 兼容接口地址，自动拼接 `/chat/completions` |
| API Key | 空（占位提示 `sk-...`） | 以密码框输入；经 Windows DPAPI 加密存入 BLite `Secrets`（`OwnerType="ai"`），不写日志、不落明文 |
| 模型名 | 空（占位提示 `gpt-4o-mini`） | 请求体中的 `model` 字段 |
| 系统提示词 | `你是一个简洁、准确的中文助手。` | 作为首条 `system` 消息发送 |
| 温度 | `0.7` | 允许范围 `0` ~ `2`，保存时校验并钳制 |
| Max Tokens | `2048` | 允许范围 `1` ~ `32768` |

- 对话窗口：左侧为会话列表（新建会话、删除会话、打开设置），右侧为消息区与输入框（`Enter` 发送消息，`Shift+Enter` 换行；输入法组合态下 `Enter` 仅用于确认候选词，内容为空白或生成中按 `Enter` 不会发送；也可点击「发送」按钮提交，生成中「发送」按钮变为「停止」可取消）与错误提示条（可点击「重试」重新发送上一条）。
- 流式输出：经 `HttpClient` 请求 OpenAI 兼容 `/chat/completions`（`stream: true`），按 SSE 逐行解析 `data:` 文本增量，使用 AwAUI Arc Markdown（`AwAUI.Arc.Markdown`）实时渲染 Markdown 与流式光标；完成后将助手消息写入 BLite 的 `AiMessages`。
- 会话与消息持久化在 BLite 的 `AiSessions` / `AiMessages` 集合；关闭分组「AI 问答」会关闭窗口并取消生成，但保留会话数据。
- 未填写 Base URL、模型名或 API Key 时发送会提示「请先在设置中填写 Base URL、模型名与 API Key。」。

### 配置文件与数据位置

所有设置与数据保存在同一个 BLite 数据库文件中：

```text
%LocalAppData%\KeyDeck\keydeck.blite
```

常见完整路径为 `C:\Users\<用户名>\AppData\Local\KeyDeck\keydeck.blite`。运行期会在同目录生成 BLite 的 WAL 伴随文件（`keydeck.blite.wal` 等），正常退出后合并回主文件。

数据目录结构：

```text
%LocalAppData%\KeyDeck\
├── keydeck.blite          # BLite 数据库（配置、功能开关、脚本、脚本数据、机密、AI 会话等）
├── keydeck.blite.wal      # BLite 运行期 WAL 伴随文件
├── Scripts\*.ahk          # 用户脚本目录（首次启动自动创建）
├── ScriptData\<scriptId>\ # 脚本专属数据目录（A_ScriptDataDir）
├── panels.json.bak        # 旧版面板配置迁移后的备份（仅升级用户）
├── keydeck.blite.bak      # schema 升级前备份（按需生成）
└── keydeck.blite.corrupt  # 数据库损坏时的隔离文件（按需生成）
```

BLite 集合说明：

| 集合 | 键 / 索引 | 说明 |
| --- | --- | --- |
| `Config` | `Id` | 单条 `Id="main"`，`PayloadJson` 为 `AppConfig` 的源生成 JSON（布局 + 面板），读取一次覆盖全部配置 |
| `AppSettings` | `Id` | 应用级设置（如 `ai.options` 非机密 AI 配置、`schema.version` 结构版本） |
| `FeatureGroups` | `Id` | 功能分组及其启用状态（`Enabled`、更新时间） |
| `Scripts` | `Id` | 脚本元数据：名称、描述、文件名、源码、内容指纹、启用状态、是否内置、时间戳 |
| `ScriptData` | `Id` / `(ScriptId, Key)` | 脚本键值数据，值为 JSON（基础值 / 数组 / Map） |
| `Secrets` | `Id` / `(OwnerType, OwnerId, Name)` | 敏感数据，仅存 DPAPI 密文（`ProtectedBlob`），不写明文 |
| `AiSessions` | `Id` | AI 会话：标题、模型、创建 / 更新时间 |
| `AiMessages` | `Id`，索引 `SessionId` | AI 消息：角色、内容、时间 |

`Config/main` 中的 `PayloadJson` 示例（面板格子支持 `kind` 为 `App` / `Feature` / `Script`，缺失或未知值回退为 `App`，因此旧 `panels.json` 可原样迁移）：

```json
{
  "layout": {
    "mode": "LeftRight",
    "splitRatio": 0.4634146341463415
  },
  "panel": {
    "columns": 5,
    "rows": 4,
    "activeTabIndex": 0,
    "tabs": [
      {
        "name": "系统",
        "items": [
          {
            "kind": "App",
            "name": "Notepad",
            "targetPath": "C:\\Windows\\System32\\notepad.exe",
            "arguments": null,
            "workingDirectory": null,
            "runAsAdmin": false,
            "windowState": "Normal",
            "toolTip": null,
            "iconLocation": null
          },
          {
            "kind": "Script",
            "name": "",
            "targetPath": "",
            "targetId": "builtin.clear-recycle-bin"
          },
          {
            "kind": "Feature",
            "name": "",
            "targetPath": "",
            "targetId": "builtin.ai"
          }
        ]
      }
    ]
  }
}
```

| 字段 | 说明 |
| --- | --- |
| `layout.mode` | `LeftRight`（左右分栏，默认）或 `TopBottom`（上下分栏）；非法值回退 `LeftRight` |
| `layout.splitRatio` | 搜索区占比，`0.2` ~ `0.8`，默认约 `0.4634`（搜索区 380 : 面板区 440；旧默认值约 `0.4146` 会在加载时自动迁移为新默认，其他自定义值保留；上下布局时为高度占比） |
| `panel.columns` / `panel.rows` | 网格列数 `1` ~ `9`（默认 `5`）与行数 `1` ~ `6`（默认 `4`） |
| `panel.activeTabIndex` | 当前激活分组下标，从 `0` 开始 |
| `panel.tabs[].name` | 分组名称，空值回退为 `未命名` |
| `panel.tabs[].items[]` | 格子列表，最多 `columns × rows` 个；`kind` 为 `App` 时使用 `name` / `targetPath` / `arguments` / `workingDirectory`，以及可选的 `runAsAdmin`（默认 `false`，左键启动时提权）、`windowState`（`Normal` / `Maximized` / `Minimized`，缺失或非法值回退 `Normal`）、`toolTip`（悬停提示）与 `iconLocation`（自定义图标路径）；为 `Feature` / `Script` 时使用 `targetId` 引用内置功能或脚本，`name` 可为空（使用目标默认显示名），规范化时会清空应用启动相关字段 |

- **旧版迁移**：首次以新版本启动且 BLite 中还没有 `Config/main` 时，会读取旧 `%LocalAppData%\KeyDeck\panels.json`：解析成功则写入 BLite 的 `Config/main`，并把旧文件重命名为 `panels.json.bak`；文件不存在或解析失败则写入默认配置（6 个默认分组：编程 / 办公 / 系统 / 网络 / 娱乐 / 游戏，5×4 网格，左右布局）。
- 在界面中修改分组 / 网格 / 格子 / 功能开关后自动保存：配置写入带 500ms 防抖合并（退出时强制刷盘），整条 upsert `Config/main`；功能分组开关立即写 `FeatureGroups`。
- **损坏恢复**：`Config/main` 反序列化失败时写回默认配置；读取 BLite 抛异常时把损坏的数据库文件移动为 `keydeck.blite.corrupt` 后重建默认配置。
- 托盘「重新加载配置」会先刷盘，再从 BLite 重读配置并刷新界面，无需重启进程。
- 不写入磁盘的数据：左侧搜索的应用列表（每次启动扫描开始菜单）、图标缓存（仅内存）、当前是否「已固定」、热键占用回退结果。
- 左右 / 上下布局与分栏比例仍由配置驱动，当前暂无界面入口，后续可在设置页扩展。
- 旧版 `panels.json` 结构（`layout` + `panel`）与新结构兼容，可参考上面 `PayloadJson` 示例理解字段含义。

### 图标与图片资源

- 根目录 `logo.jpg` 为图标源图，已裁剪为圆角方形透明图标：`src/KeyDeck/Assets/keydeck.ico`（16/20/24/32/40/48/64/128/256 多尺寸）用作 `KeyDeck.exe` 程序图标，`src/KeyDeck/Assets/keydeck-256.png` 作为嵌入资源用于窗口图标与托盘图标。
- 根目录 `banner.jpg` 用作本 README 顶部横幅。
- 主窗口、设置窗口、CLaunch 导入窗口、项目属性窗口、AI 问答窗口、脚本 `MsgBox` / `InputBox` 对话框、脚本 `Gui()` 窗口与 `ToolTip` 统一使用 `keydeck-256.png` 作为窗口 / 任务栏图标，`keydeck.ico` 作为 `KeyDeck.exe` 程序图标。

## 设计思路

### 1. 定位：快启动器，而不是全能启动器

参考 Flow.Launcher（`ref/Flow.Launcher-2.1.4` 为参考源码）的搜索流交互，并融合 CLaunch 的分组网格启动方式，但刻意不做插件生态与重型依赖：

- **常驻托盘**：启动后隐藏到系统托盘，呼出时才显示窗口；关闭窗口只隐藏，不退出进程。
- **零冷启动负担**：索引扫描放到后台，输入即过滤，不等待磁盘 I/O；配置与数据保存在单个 BLite 文件中一次性读取。
- **聚焦当前屏幕**：以鼠标所在显示器工作区居中，而不是固定主屏。
- **脚本与功能可控**：脚本用自研 C# 解释器（AutoHotkeySharp）静态链接进主程序；内置功能按分组管理，用户可在设置页按组关闭并保留数据。
- 刻意不包含：插件体系、计算器、进程杀手、浏览器书签、命令行、网页搜索、文件管理器、系统命令、Windows 设置。

### 2. 技术选型：AwAUI + .NET 11 + NativeAOT + BLite + AutoHotkeySharp

选择 AwAUI 纯 C# 自绘管线（无 XAML 运行时、无 WPF/WinForms 依赖），配合 NativeAOT 编译，避免重型原生动态库与 JIT 预热：

- `net11.0-windows`、`PublishAot=true`、`AllowUnsafeBlocks=true`、`UseWPF/UseWindowsForms=false`；
- 启用 `AwAUIUseDesktop=true`、`AwAUIUseMarkup=false`，UI 由 C# 构建组件树 + CSS 样式表驱动；
- **BLite 5.4.1**：源生成映射、零反射、WAL 与事务，替代旧版单一 JSON 文件，承载配置、设置、功能开关、脚本元数据、脚本数据、DPAPI 机密与 AI 会话；选型时排除了依赖运行时反射 / LINQ 表达式编译的 LiteDB；
- **AutoHotkeySharp**（`ahk.dll`，`net11.0`）：手写词法 / 语法分析、AST 与树遍历解释器，不引用 AwAUI、不调用 AutoHotkey 可执行文件，可独立单测，发布时静态链入 KeyDeck；
- **AwAUI 0.3.20 / AwAUI Arc Markdown 0.3.8**：自绘 UI 框架与 AI 问答的流式 Markdown 渲染；
- **Zero-Reflection / AOT-Safe** 是贯穿全项目的硬约束：
  - JSON 一律使用 `System.Text.Json` 源生成器（`[JsonSerializable]`），不用反射式序列化；
  - Win32 互操作一律使用 `[LibraryImport]` 源生成器，不用旧版 `[DllImport]`；
  - `.lnk` 解析使用 `[MS-SHLLINK]` 二进制直读，避免动态 COM 与 AOT 裁剪问题；
  - 图标提取使用 `SHGetFileInfoW` + `GetIconInfo` + `GetDIBits` 生成 RGBA 位图，不引入 `System.Drawing.Common`；
  - 脚本机密与 AI API Key 使用 Windows DPAPI（`CryptProtectData` / `CryptUnprotectData`，当前用户范围）。

### 3. 界面设计：双栏布局与独立窗口

主窗口为无边框、圆角 12px、亚克力背景（Acrylic）、深色主题的置顶窗口，尺寸 820 × 460，不可调整大小、不显示在任务栏。入口使用 `[STAThread]` 启动，保证 OLE 拖放目标可正常注册。

| 区域 | 默认占比 | 内容 | 交互 |
| --- | --- | --- | --- |
| 搜索流 | 380 / (380+440) ≈ 46.3% | 品牌行 + 脚本编辑器（铅笔）/ 设置（齿轮）/ 关于（信息）/ 固定（图钉）图标按钮 + 热键徽标、搜索输入框、结果列表（图标 + 名称 + 路径 / 分组与说明，带类型徽标） | 呼出即聚焦并全选；输入零延迟内存过滤（应用 / 功能 / 脚本混排）；`↑`/`↓`/`PgUp`/`PgDn`/滚轮移动、`Enter` 激活、`Ctrl+Enter` 提权；点击激活；`脚本名 参数…` 形式会把参数传给脚本 `A_Args` |
| CLaunch 面板 | ≈ 53.7% | 横向分组标签条（默认 编程/办公/系统/网络/娱乐/游戏）+ 可配置网格（默认 5×4） | `Tab` / `Shift+Tab` / `Ctrl+1~9` / 滚轮切换分组；搜索为空时 `1~9` 快速启动当前分组前 9 格；左键启动；左键空格子弹出选择器；右键空格子手动编辑；右键已填格子弹出上下文菜单（打开所在文件夹 / 使用管理员启动 / 删除 / 属性对话框），悬停显示自定义工具提示；`+` 新增分组；`列×行` 按钮编辑网格（列 1~9、行 1~6）；拖入文件、文件夹或 `.lnk` 添加到当前分组 |

- 默认网格为 **5 列 × 4 行**，可通过网格尺寸按钮或配置调整；`LeftRight` / `TopBottom` 两种布局自动使用常规 / 紧凑格子（上下布局 ≥3 行或左右布局 6 行时缩小图标与字号，避免标题被裁切）。
- 布局模式（`LeftRight` / `TopBottom`）与分栏比例（`SplitRatio`，钳制在 0.2~0.8）由配置驱动。
- 独立窗口：**设置窗口**（`SettingsWindow`，展开式分组 + 开关 + CLaunch 导入 / 脚本管理入口卡片）、**CLaunch 导入窗口**（`CLaunchImportWindow`）、**脚本管理窗口**（`ScriptManagerWindow`，脚本列表 + 编辑区）、**项目属性窗口**（`CellPropertiesWindow`，CLaunch 风格属性对话框，540×470 / 功能脚本 540×260，系统标题栏、深色亚克力、置顶、不占任务栏）、**AI 问答窗口**（`AiChatWindow`，880×560，可调整大小、显示在任务栏、自带标题栏，深色亚克力，左侧会话栏 + 右侧消息流 / 输入区 / 设置面板）、**脚本 GUI 窗口**（由脚本 `Gui()` 声明式描述，按 AwAUI 控件映射渲染）。

### 4. 生命周期与系统整合

- **单实例**：`SingleInstanceGuard` 保证只有一个主进程；再次启动时将已有实例激活到前台（`KeyDeckApp.HandleExternalActivation`），并通过 dispatcher 切回 UI 线程。
- **热键**：优先注册 `Alt+Space`，被占用时回退 `Ctrl+Alt+Space`；热键名同步显示在界面徽标与托盘提示中。
- **托盘**：常驻托盘图标，菜单提供「显示 / 隐藏」「设置…」「重新加载配置」「退出」；单击图标切换窗口。
- **隐藏策略**：启动后不显示主窗口（仅托盘常驻），呼出时按光标所在屏幕居中显示；失焦或按 `Esc` 立即隐藏；界面「固定 / 已固定」按钮可让窗口在失焦时保持显示；用户关闭窗口只是隐藏，不退出进程；退出走托盘菜单显式关闭，并释放热键、托盘、BLite 数据库与 AI 客户端资源。
- **多屏定位**：`GetCursorPos` + AwAUI `Platform.Screens` 找到鼠标所在屏幕，按工作区 `rcWork` 居中；呼出时再按当前光标屏幕重新居中。
- **线程模型**：脚本在后台线程运行，UI 调用经 AwAUI dispatcher 投递到 UI 线程；功能激活、AI 生成、配置保存均在 dispatcher 协调下进行。

### 5. 配置与数据持久化

- 使用 BLite 5.4.1 单文件 `%LocalAppData%\KeyDeck\keydeck.blite`，集合与字段见上文「配置文件与数据位置」。
- 配置模型 `AppConfig`（`layout` + `panel`）整条存 `Config/main` 的 `PayloadJson`，复用 `System.Text.Json` 源生成的 `KeyDeckJsonContext` 序列化。
- 面板格子通过 `kind`（`App` / `Feature` / `Script`）与 `targetId` 支持多类型目标与旧配置兼容；`PanelTargetCatalog` 负责解析与可用性校验（分组关闭、功能 / 脚本移除、文件不存在等）；`PanelItemDispatcher` 统一处理左键启动与右键「使用管理员启动」，应用格子的默认管理员与窗口状态由 `PanelItemActions` / `AppLauncher` 映射到 `ProcessStartInfo`（`runas` 与 `WindowStyle`）。
- 读取失败（`Config/main` 内容损坏、BLite 文件损坏或 IO 异常）时回退默认配置并隔离损坏文件；schema 版本记录在 `AppSettings` 的 `schema.version`，升级迁移前先备份 `keydeck.blite.bak`。
- 写入采用 500ms 防抖合并，退出时强制 flush；功能开关、脚本元数据、脚本数据、机密、AI 会话 / 消息分别直写对应集合。
- 旧 `panels.json` 仅在 `Config/main` 缺失时读取一次用于迁移，成功后重命名为 `panels.json.bak`。
- 托盘「重新加载配置」会在刷盘后重新读取并刷新界面，无需重启进程。

### 6. 性能实测

测量环境：Windows 11 x64、150% 缩放、.NET 11 SDK、Release NativeAOT（win-x64），3 次独立冷启动取平均。

| 指标 | 设计目标 | 实测结果 |
| --- | --- | --- |
| Release 单文件体积 | < 30 MB | **24,287,232 字节 ≈ 23.16 MB**（含 AwAUI、AwAUI.Arc.Markdown、BLite、AutoHotkeySharp 与图标资源，另有调试符号 pdb） |
| 冷启动到窗口 / 托盘就绪（隐藏驻留） | < 150 ms | 平均约 **108 ms**（区间 63 ~ 168 ms） |
| 静默常驻内存 | 30 ~ 60 MB | 工作集约 **47.6 MB**（47.2 ~ 48.2 MB），私有内存约 **36.6 MB**（35.4 ~ 38.1 MB） |
| 单元测试 | 全部通过 | **357 项全部通过**（失败 0、跳过 0） |

## 工程结构

```text
KeyDeck.sln
├── src/KeyDeck.Core/                  # 纯逻辑层（net11.0，AOT 友好）
│   ├── Ai/
│   │   ├── AiOptions.cs               # AI 非机密配置模型与校验 / 钳制
│   │   ├── AiProtocol.cs              # OpenAI 兼容请求 / 响应 / 流式分片模型
│   │   └── AiJsonContext.cs           # AI 相关 System.Text.Json 源生成上下文
│   ├── Apps/
│   │   ├── AppEntry.cs                # 应用条目模型
│   │   ├── AppLauncher.cs             # ProcessStartInfo 构建与启动（含提权）
│   │   ├── ShellLinkInfo.cs           # .lnk 解析结果模型
│   │   ├── ShellLinkReader.cs         # MS-SHLLINK 二进制直读
│   │   ├── StartMenuScanner.cs        # 开始菜单扫描
│   │   └── UninstallerFilter.cs       # 卸载 / 无效项过滤
│   ├── Features/
│   │   ├── FunctionGroup.cs           # 功能分组模型（core / scripts / ai）
│   │   ├── BuiltinFeature.cs          # 内置功能条目模型
│   │   ├── FeatureRegistry.cs         # 分组 / 功能注册、启停、搜索条目与激活
│   │   └── KeyDeckFeatures.cs         # 初始分组与内置功能（搜索 / CLaunch / 设置 / AI 问答）
│   ├── Search/
│   │   ├── AppSearch.cs               # 应用搜索入口
│   │   ├── UnifiedSearch.cs           # 应用 / 功能 / 脚本统一混排搜索
│   │   ├── SearchResultItem.cs        # 统一搜索结果条目
│   │   ├── SearchResultKind.cs        # 结果类型（App / Feature / Script / Ai）与徽标
│   │   ├── MatchResult.cs             # 命中结果
│   │   ├── SearchPrecisionScore.cs    # 匹配精度评分
│   │   └── StringMatcher.cs           # 前缀 / 子串 / 首字母缩写匹配
│   └── Configuration/
│       ├── AppConfig.cs               # 配置模型、布局模式与自定义 JSON 转换器
│       ├── IConfigStore.cs            # 配置存储接口
│       ├── DebouncedConfigSaver.cs    # 防抖写盘与退出刷盘
│       ├── CLaunchIniImporter.cs      # CLaunch.ini 解析、编码探测与面板导入映射
│       ├── PanelConfig.cs             # 分组 / 网格 / 格子模型与操作
│       ├── PanelItemActions.cs        # 格子右键动作（打开所在文件夹）
│       ├── PanelTargets.cs            # 面板目标模型、选择器过滤与分派接口
│       ├── ShortcutItem.cs            # 面板格子模型（应用 / 功能 / 脚本）与路径解析工厂
│       └── KeyDeckJsonContext.cs      # System.Text.Json 源生成上下文
├── src/KeyDeck.Storage/               # BLite 5.4.1 存储层（net11.0）
│   ├── KeyDeckDatabase.cs             # 数据库文件、schema 版本、备份与损坏恢复
│   ├── KeyDeckDbContext.cs            # BLite 上下文与集合映射
│   ├── ConfigStore.cs                 # Config/main 读写、panels.json 迁移与恢复
│   ├── Stores.cs                      # AppSettings / FeatureGroups / Scripts / ScriptData / Secrets 仓库
│   ├── AiConversationStore.cs         # AI 会话与消息仓库
│   ├── StorageRecords.cs              # 各集合记录模型与时间戳辅助
│   ├── SyncWait.cs                    # 同步等待 BLite 异步 API 的辅助
│   └── DpapiProtector.cs              # DPAPI 加解密
├── src/AutoHotkeySharp/               # ahk.dll（AssemblyName=ahk，根命名空间 AHK，net11.0）
│   ├── ScriptEngine.cs                # 对外 API：Validate / Run / RunAsync
│   ├── ScriptOptions.cs / ScriptResult.cs / ScriptValidationResult.cs
│   ├── AhkException.cs / BuiltinFunctionRegistry.cs / Abstractions.cs
│   ├── Parsing/                       # 词法分析、语法分析、Token 与 AST
│   ├── Runtime/                       # 解释器、作用域、内置函数与 Win32 自动化能力
│   │   ├── Interpreter.cs / Scope.cs / ScriptFunction.cs
│   │   ├── CoreBuiltins.cs            # 对象 / 字符串 / 数学 / 时间等核心函数
│   │   ├── AutomationBuiltins.cs      # 文件 / 进程 / 键鼠 / 窗口 / 脚本数据与机密
│   │   ├── WindowAutomation.cs / NativeInput.cs / NativeMethods.cs
│   │   ├── AutomationState.cs / AhkTime.cs / AhkJson.cs
│   │   ├── P1FileBuiltins.cs / P1RegistryBuiltins.cs / P1ProcessBuiltins.cs
│   │   ├── ControlBuiltins.cs / P1InputBuiltins.cs / P1PureBuiltins.cs
│   │   └── NativeRegistry.cs          # 注册表 Win32 导入
│   ├── UI/                            # 声明式 GUI / 菜单模型与脚本 GUI 运行时
│   │   ├── ScriptUiModel.cs / ScriptGuiRuntime.cs / ScriptGuiBuiltins.cs
│   └── Values/                        # AhkArray / AhkMap / AhkObject / AhkFunction / 值运算
├── src/KeyDeck/                       # Windows 桌面入口（net11.0-windows，PublishAot）
│   ├── Program.cs                     # [STAThread] 单实例守卫 + AwAppBuilder 启动
│   ├── KeyDeckApp.cs                  # 窗口生命周期、图标、热键、托盘、设置 / AI 窗口、脚本运行时接线
│   ├── Assets/                        # keydeck.ico（多尺寸 ICO）与 keydeck-256.png
│   ├── Ai/
│   │   ├── AiSettingsService.cs       # AI 配置与 DPAPI API Key 读写
│   │   ├── OpenAiChatClient.cs        # OpenAI 兼容 /chat/completions 流式 SSE 客户端
│   │   ├── AiConversationService.cs   # AI 会话与消息持久化
│   │   └── AiChatManager.cs           # 会话列表、发送 / 停止 / 重试状态管理
│   ├── Panels/
│   │   ├── PanelTargetCatalog.cs      # 面板可选目标列表与 Feature / Script 解析
│   │   └── PanelItemDispatcher.cs     # 格子启动分派（应用 / 功能 / 脚本）
│   ├── Scripts/
│   │   ├── KeyDeckScriptRuntime.cs    # 脚本运行时与宿主能力绑定
│   │   ├── ScriptCatalog.cs           # 用户脚本发现、元数据、新建/保存/删除、搜索注册与执行
│   │   ├── ScriptManager.cs           # 脚本管理门面：保存前 AHK 语法校验、删除与重扫
│   │   └── ScriptStorageAdapters.cs   # 脚本数据 / DPAPI 机密存储适配
│   ├── Platform/
│   │   ├── NativeMethods.cs           # [LibraryImport] Win32 互操作
│   │   └── AppIcons.cs                # 图标提取（HICON → RGBA）
│   └── UI/
│       ├── MainView.cs                # 双栏组件树与响应式状态
│       ├── CLaunchPanel.cs            # CLaunch 分组 / 网格 / 右键菜单 / 选择器 / 编辑器 / 拖放
│       ├── CellPropertiesWindow.cs    # 「项目属性」独立窗口
│       ├── CellPropertiesView.cs      # 属性表单（应用字段 / 功能脚本显示名）
│       ├── CellPropertiesStyles.cs    # 属性窗口与下拉框深色样式
│       ├── AppIconCache.cs / IconFallback.cs
│       ├── KeyDeckStyles.cs           # 全局 CSS 样式表
│       ├── About/                     # AboutView / AboutWindow / AboutStyles（版本号与 GitHub 地址）
│       ├── Ai/                        # AiChatView / AiChatWindow / AiStyles
│       ├── ScriptUi/                  # AwAuiScriptUiHost、脚本 GUI 窗口与对话框
│       ├── Scripts/                   # ScriptManagerView / ScriptManagerWindow / ScriptHelpView / ScriptHelpWindow / ScriptHelpStyles / ScriptManagerStyles
│       └── Settings/                  # SettingsView / SettingsWindow / CLaunchImportView / CLaunchImportWindow / SettingsStyles
└── tests/
    ├── KeyDeck.Core.Tests/            # xUnit 单元测试（192 项：搜索与参数拆分、启动、配置与分栏比例迁移、CLaunch 导入、存储、功能框架与带参激活、面板目标与右键动作、脚本速查内容）
    ├── AutoHotkeySharp.Tests/         # xUnit 单元测试（131 项：语法、值、函数库、自动化 P0/P1、脚本 GUI、A_Args、UriEncode）
    └── KeyDeck.App.Tests/             # xUnit 单元测试（34 项：脚本目录与脚本管理、脚本重命名、脚本带参执行、数据/UI 宿主、功能开关、面板分派、AI 会话）
```

`ref/Flow.Launcher-2.1.4` 是 Flow.Launcher 2.1.4 的参考源码，`ref/AutoHotkey_2.0.35bin` 是 AutoHotkey v2 文档与示例，仅用于设计借鉴，不参与编译。

## 构建、测试与发布

需要 Windows 11、.NET 11 SDK（支持 `net11.0-windows`）。NativeAOT 发布还需要 MSVC C++ 生成工具与 Windows SDK 10（提供链接器与 `advapi32.lib` 等 SDK 库）。

```powershell
# 编译
dotnet build KeyDeck.sln -c Release

# 运行单元测试
dotnet test KeyDeck.sln

# 发布为 NativeAOT 单文件（win-x64）
dotnet publish src/KeyDeck/KeyDeck.csproj -c Release -r win-x64 -p:NativeAot=true
```

发布产物位于 `src/KeyDeck/bin/Release/net11.0-windows/win-x64/publish/KeyDeck.exe`，为自包含单文件，目标机器无需预装 .NET 运行时（Debug 构建运行需要 .NET 11 运行时）。

推送到远端的 `v*` 标签（例如当前版本 `v0.6.0`）会触发 `.github/workflows/release.yml`：自动运行 `dotnet test`、NativeAOT 发布并打包 `KeyDeck-<tag>-win-x64.zip`（内含 `KeyDeck.exe`、`README.md`、`LICENSE`）创建或更新 GitHub Release。

若 Visual Studio / Windows SDK 安装在自定义位置，ILCompiler 的 vcvars 探测可能找不到 SDK 库路径；可显式提供环境变量并启用环境工具链模式：

```powershell
$msvc = "C:\Program Files\Microsoft Visual Studio\2022\Community\VC\Tools\MSVC\<版本>"
$sdk  = "C:\Program Files (x86)\Windows Kits\10\Lib\10.0.<版本>.0"
$env:PATH = "$msvc\bin\Hostx64\x64;$env:PATH"
$env:LIB  = "$msvc\ATLMFC\lib\x64;$msvc\lib\x64;$sdk\um\x64;$sdk\ucrt\x64"
dotnet publish src/KeyDeck/KeyDeck.csproj -c Release -r win-x64 -p:NativeAot=true -p:IlcUseEnvironmentalTools=true
```

运行 `KeyDeck.exe` 后的详细操作见上文「使用说明」章节。

## 当前状态

已实现并验证：

- `[STAThread]` 入口、单实例守卫与二次启动外部激活；
- AwAUI 无边框亚克力窗口、启动隐藏、多屏光标定位、失焦 / `Esc` 隐藏、固定按钮、托盘图标与菜单（含「设置…」）；
- 全局热键注册与回退；
- 开始菜单扫描、`.lnk` 二进制解析、零延迟搜索、应用启动与提权；
- 应用 / 内置功能 / 脚本统一混排搜索与类型徽标，脚本搜索结果可直接执行；
- 左右 / 上下布局、可配置分栏比例、5×4 默认网格与行列调整、分组 / 格子增删改；
- 设置页「导入 CLaunch 配置…」：默认预填 `D:\system\claunch\Data\CLaunch.ini`，支持手工选择 ini 文件，解析 UTF-16 / UTF-8 编码的 `[PageNNN]` / `[BtnNNN]`，自动扩展网格、跳过不支持的 Shell / 空目标 / 子菜单项并反馈导入统计；
- 右侧面板空格子选择器（浏览文件 / 浏览文件夹 / 内置功能 / 脚本，可搜索过滤）与多类型格子（应用 / 功能 / 脚本），不可用目标提示原因；
- 已填充格子右键上下文菜单：打开所在文件夹 / 使用管理员启动 / 删除 / 属性；属性对话框（CLaunch 风格，支持名称、文件名 + 浏览、参数、工作文件夹、窗口状态、权限级别、工具提示、图标覆盖）写回配置并随左键启动生效，功能 / 脚本格子可改显示名并查看类型与目标；自定义工具提示悬停显示；
- 真实 OLE 拖放（文件 / 文件夹 / `.lnk`）添加格子；
- Tab / Ctrl+1~9 / 滚轮切换分组与空查询数字快捷启动；
- 功能分组框架（核心锁定、脚本、AI 问答）与设置窗口，开关立即生效并持久化，关闭分组隐藏入口并保留用户数据；
- AutoHotkeySharp（`ahk.dll`）AHK v2 子集解释器：语言核心（函数、循环、lambda、对象 / 数组 / Map）、P0 自动化函数、P1 文件 / 注册表 / 进程 / 控件 / 键鼠 / 纯函数，脚本数据与 DPAPI 机密，AwAUI 宿主对话框与声明式 GUI / 菜单；
- 内置「清理回收站」脚本与 `%LocalAppData%\KeyDeck\Scripts` 用户脚本发现、元数据管理与搜索结果注册；
- 脚本管理窗口：主窗口品牌行「脚本编辑器」与设置页入口，脚本列表、新建 / 编辑 / 显式重命名（保留 ID、数据与搜索注册）/ 保存（保存前 AHK 语法校验）、执行测试（可选参数传给 `A_Args`，显示退出码 / 耗时 / 返回值）、两步确认删除、还原、重新扫描与打开脚本文件夹，内置脚本只读，保存后立即同步搜索与面板选择器；头部「内置函数与语法」打开可滚动的速查窗口（语法说明、内置变量、内置函数分类与常用示例）；
- 关于窗口：主窗口品牌行「关于」打开，显示 KeyDeck 版本号、简介与 GitHub 地址（点击地址或「打开 GitHub」按钮在默认浏览器中访问仓库）；
- 内置 AI 问答：OpenAI 兼容流式对话、AwAUI Arc Markdown 渲染、会话 / 消息持久化、DPAPI API Key、设置面板、停止与错误重试，输入框支持 `Enter` 发送与 `Shift+Enter` 换行；
- BLite 单文件存储（`keydeck.blite`）、`Config/main` 整条 JSON、`panels.json` 首次启动自动迁移并备份为 `panels.json.bak`、schema 版本与损坏隔离恢复、防抖写入与重启恢复；
- 由 `logo.jpg` 生成的多尺寸透明程序图标（`keydeck.ico`）及窗口 / 托盘应用图标；
- NativeAOT 发布（约 22.89 MB 单文件，24,003,072 字节）及真实桌面冒烟。

任务追踪使用 BeadSharp (`bds`)，状态保存在 `.bdsharp/`，可用 `bds ready` 查看当前可执行任务。

## 许可

MIT License，详见 `LICENSE`。
