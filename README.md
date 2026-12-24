# KeyDeck

![KeyDeck](banner.jpg)

面向 Windows 的轻量级快速启动器：把「一侧即时搜索」和「另一侧 CLaunch 快捷启动面板」合二为一，追求毫秒级呼出、低内存占用与原生质感。

当前项目已完成**功能壳**：无边框亚克力窗口、全局热键、托盘、单实例、左右 / 上下双栏、开始菜单搜索与启动、CLaunch 分组网格与配置持久化，并通过 NativeAOT 发布与真实桌面冒烟验证。完整设计思路见 `参考思路.md`（本地文档，不纳入版本库）。

## 使用说明

### 启动与呼出

运行 `KeyDeck.exe`（NativeAOT 发布版为单文件，无需另装 .NET 运行时）。程序启动后不会弹出窗口，而是隐藏驻留系统托盘：

- 按 `Alt+Space` 呼出 / 隐藏窗口；若该组合已被其他程序占用，会自动回退为 `Ctrl+Alt+Space`（界面品牌行与托盘提示会显示实际热键）。
- 呼出时窗口显示在鼠标所在显示器的工作区中央，并自动聚焦搜索框、全选已有文字。
- 按 `Esc` 或点击其他窗口会隐藏；点击品牌行右侧的「固定」可切换为「已固定」，此时窗口失焦也不会隐藏，再次点击恢复。
- 关闭窗口只是隐藏，进程继续驻留托盘；再次运行 `KeyDeck.exe` 会唤醒已有实例，不会启动第二个进程。
- 托盘菜单：单击图标切换显示 / 隐藏；右键提供「显示 / 隐藏」「重新加载配置」「退出」。「重新加载配置」会先刷盘保存，再从磁盘重读 `panels.json` 并刷新界面。

### 搜索与启动

- 在搜索框输入应用名称或首字母缩写（例如 `vsc`），结果实时过滤；`↑` / `↓`、`PageUp` / `PageDown` 或鼠标滚轮移动选中项。
- `Enter` 启动选中项，`Ctrl+Enter` 以管理员身份启动（触发 UAC），也可直接鼠标点击结果。
- 搜索范围为本机开始菜单快捷方式与 `.exe`（每次启动后台扫描，不写入配置文件）。不包含插件、计算器、命令行、网页搜索、文件管理器、系统命令、Windows 设置等功能。

### 右侧 CLaunch 面板

- 分组标签：`Tab` / `Shift+Tab`、`Ctrl+1` ~ `Ctrl+9` 或面板滚轮切换分组；左键点击标签切换。
- 右键分组标签：编辑分组名称或删除分组（至少保留一个分组）；点击标签行末尾 `+` 新建分组并命名。
- 网格尺寸：点击标签行右侧的 `列×行` 按钮（默认 `5×4`）可修改列数 1~9、行数 1~6，格子总数即容量。
- 添加格子：右键空格子，填写名称（留空则使用文件名）与路径（必填且必须存在）；或直接从资源管理器拖入文件、文件夹、快捷方式到面板，自动加入当前分组。
- 编辑 / 启动：左键点击已填充格子启动目标；右键已填充格子可改名、改路径或删除。
- 数字快捷启动：搜索框为空时，按 `1` ~ `9` 可直接启动当前分组第 1 ~ 9 格（若该格存在）。
- 图标：格子与搜索结果图标按目标路径实时提取（`IconLocation` 优先，其次 `TargetPath`，最后 `SourcePath`），仅在内存中缓存，不写入磁盘；提取失败时显示首字母色块。

### 配置文件与数据位置

所有设置与右侧面板应用都保存在同一个 JSON 文件中：

```text
%LocalAppData%\KeyDeck\panels.json
```

常见完整路径为 `C:\Users\<用户名>\AppData\Local\KeyDeck\panels.json`。文件不存在时启动会生成默认配置；文件缺失、IO 异常或 JSON 损坏时回退到默认配置（6 个默认分组：编程 / 办公 / 系统 / 网络 / 娱乐 / 游戏，5×4 网格，左右布局）。

示例：

```json
{
  "layout": {
    "mode": "LeftRight",
    "splitRatio": 0.4146341463414634
  },
  "panel": {
    "columns": 5,
    "rows": 4,
    "activeTabIndex": 0,
    "tabs": [
      {
        "name": "编程",
        "items": [
          {
            "name": "Notepad",
            "targetPath": "C:\\Windows\\System32\\notepad.exe",
            "arguments": null,
            "workingDirectory": null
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
| `layout.splitRatio` | 搜索区占比，`0.2` ~ `0.8`，默认约 `0.4146`（上下布局时为高度占比） |
| `panel.columns` / `panel.rows` | 网格列数 `1` ~ `9`（默认 `5`）与行数 `1` ~ `6`（默认 `4`） |
| `panel.activeTabIndex` | 当前激活分组下标，从 `0` 开始 |
| `panel.tabs[].name` | 分组名称，空值回退为 `未命名` |
| `panel.tabs[].items[]` | 格子列表，最多 `columns × rows` 个；字段 `name`、`targetPath`、`arguments`、`workingDirectory` |

- 在界面中修改分组 / 网格 / 格子后自动保存：等待 500ms 防抖合并写入，先写 `panels.json.tmp`，再原子替换为 `panels.json`（UTF-8 无 BOM、缩进 JSON、camelCase 命名）。
- 手工编辑 `panels.json` 后，可在托盘菜单点击「重新加载配置」立即生效，或重启程序生效。
- 不写入磁盘的数据：左侧搜索的应用列表（每次启动扫描开始菜单）、图标缓存（仅内存）、当前是否「已固定」、热键占用回退结果。
- 目前切换左右 / 上下布局与分栏比例需编辑 `panels.json`（暂无设置界面）。

### 图标与图片资源

- 根目录 `logo.jpg` 为图标源图，已裁剪为圆角方形透明图标：`src/KeyDeck/Assets/keydeck.ico`（16/20/24/32/40/48/64/128/256 多尺寸）用作 `KeyDeck.exe` 程序图标，`src/KeyDeck/Assets/keydeck-256.png` 作为嵌入资源用于窗口图标与托盘图标。
- 根目录 `banner.jpg` 用作本 README 顶部横幅。

## 设计思路

### 1. 定位：快启动器，而不是全能启动器

参考 Flow.Launcher（`ref/Flow.Launcher-2.1.4` 为参考源码）的搜索流交互，并融合 CLaunch 的分组网格启动方式，但刻意不做插件生态与重型依赖：

- **常驻托盘**：启动后隐藏到系统托盘，呼出时才显示窗口；关闭窗口只隐藏，不退出进程。
- **零冷启动负担**：索引扫描放到后台，输入即过滤，不等待磁盘 I/O。
- **聚焦当前屏幕**：以鼠标所在显示器工作区居中，而不是固定主屏。
- 刻意不包含：插件体系、计算器、进程杀手、浏览器书签、命令行、网页搜索、文件管理器、系统命令、Windows 设置。

### 2. 技术选型：AwAUI + .NET 11 + NativeAOT

选择 AwAUI 纯 C# 自绘管线（无 XAML 运行时、无 WPF/WinForms 依赖），配合 NativeAOT 编译，避免重型原生动态库与 JIT 预热：

- `net11.0-windows`、`PublishAot=true`、`AllowUnsafeBlocks=true`、`UseWPF/UseWindowsForms=false`；
- 启用 `AwAUIUseDesktop=true`、`AwAUIUseMarkup=false`，UI 由 C# 构建组件树 + CSS 样式表驱动；
- **Zero-Reflection / AOT-Safe** 是贯穿全项目的硬约束：
  - JSON 一律使用 `System.Text.Json` 源生成器（`[JsonSerializable]`），不用反射式序列化；
  - Win32 互操作一律使用 `[LibraryImport]` 源生成器，不用旧版 `[DllImport]`；
  - `.lnk` 解析使用 `[MS-SHLLINK]` 二进制直读，避免动态 COM 与 AOT 裁剪问题；
  - 图标提取使用 `SHGetFileInfoW` + `GetIconInfo` + `GetDIBits` 生成 RGBA 位图，不引入 `System.Drawing.Common`。

### 3. 界面设计：双栏布局

窗口为无边框、圆角 12px、亚克力背景（Acrylic）、深色主题的置顶窗口，尺寸 820 × 460，不可调整大小、不显示在任务栏。入口使用 `[STAThread]` 启动，保证 OLE 拖放目标可正常注册。

| 区域 | 默认占比 | 内容 | 交互 |
| --- | --- | --- | --- |
| 搜索流 | 340 / (340+480) ≈ 41.4% | 品牌行 + 固定按钮 + 热键徽标、搜索输入框、结果列表（应用图标 + 名称 + 路径） | 呼出即聚焦并全选；输入零延迟内存过滤（名称 / 首字母缩写等）；`↑`/`↓`/`PgUp`/`PgDn`/滚轮移动、`Enter` 启动、`Ctrl+Enter` 提权；点击启动 |
| CLaunch 面板 | ≈ 58.6% | 横向分组标签条（默认 编程/办公/系统/网络/娱乐/游戏）+ 可配置网格（默认 5×4） | `Tab` / `Shift+Tab` / `Ctrl+1~9` / 滚轮切换分组；搜索为空时 `1~9` 快速启动当前分组前 9 格；左键启动；右键分组或格子编辑 / 删除；`+` 新增分组；`列×行` 按钮编辑网格（列 1~9、行 1~6）；右键空格子手动添加；拖入文件、文件夹或 `.lnk` 添加到当前分组 |

- 默认网格为 **5 列 × 4 行**，可通过网格尺寸按钮或配置调整；`LeftRight` / `TopBottom` 两种布局自动使用常规 / 紧凑格子（上下布局 ≥3 行或左右布局 6 行时缩小图标与字号，避免标题被裁切）。
- 布局模式（`LeftRight` / `TopBottom`）与分栏比例（`SplitRatio`，钳制在 0.2~0.8）由配置驱动，修改 `panels.json` 后可通过托盘「重新加载配置」或重启生效。

### 4. 生命周期与系统整合

- **单实例**：`SingleInstanceGuard` 保证只有一个主进程；再次启动时将已有实例激活到前台（`KeyDeckApp.HandleExternalActivation`），并通过 dispatcher 切回 UI 线程。
- **热键**：优先注册 `Alt+Space`，被占用时回退 `Ctrl+Alt+Space`；热键名同步显示在界面徽标与托盘提示中。
- **托盘**：常驻托盘图标，菜单提供「显示 / 隐藏」「重新加载配置」「退出」；单击图标切换窗口。
- **隐藏策略**：启动后不显示主窗口（仅托盘常驻），呼出时按光标所在屏幕居中显示；失焦或按 `Esc` 立即隐藏；界面「固定 / 已固定」按钮可让窗口在失焦时保持显示；用户关闭窗口只是隐藏，不退出进程；退出走托盘菜单显式关闭，并释放热键与托盘资源。
- **多屏定位**：`GetCursorPos` + AwAUI `Platform.Screens` 找到鼠标所在屏幕，按工作区 `rcWork` 居中；呼出时再按当前光标屏幕重新居中。

### 5. 配置持久化

- 路径：`%LocalAppData%\KeyDeck\panels.json`；
- 内容：`layout`（`mode`、`splitRatio`）、`panel`（`columns`、`rows`、`activeTabIndex`、`tabs` 及每个分组的 `items`）；
- 使用 `System.Text.Json` 源生成的 `KeyDeckJsonContext` 序列化，UTF-8、缩进格式、camelCase 命名；
- 读取失败（文件缺失、IO 异常、JSON 损坏）时回退到默认配置，并自动钳制非法的列数 / 行数 / 分栏比例；
- 写入采用「先写 `.tmp` 临时文件，再 `File.Move(..., overwrite: true)` 原子替换」策略，配合 500ms 防抖合并频繁编辑，异常中断不损坏配置；
- 托盘「重新加载配置」会在刷盘后重新读取并刷新界面，无需重启进程。

### 6. 性能实测

测量环境：Windows 11 x64、150% 缩放、.NET 11 SDK、Release NativeAOT（win-x64），3 次独立冷启动取平均。

| 指标 | 设计目标 | 实测结果 |
| --- | --- | --- |
| Release 单文件体积 | < 12 MB | **12,590,592 字节 ≈ 12.01 MB**（含图标资源与内置 PNG 解码，另有调试符号 pdb） |
| 冷启动到托盘就绪（隐藏驻留） | < 30 ms | 平均约 **122 ms**（区间 92 ~ 181 ms） |
| 静默常驻内存 | 15 ~ 25 MB | 工作集约 **41 MB**，私有内存约 **32 ~ 33 MB** |
| 单元测试 | 全部通过 | **147 项全部通过**（失败 0、跳过 0） |

启动与常驻内存距离设计目标仍有差距，后续可在渲染管线 / GC 配置方向继续优化。

## 工程结构

```text
KeyDeck.sln
├── src/KeyDeck.Core/                  # 纯逻辑层（net11.0，AOT 友好）
│   ├── Apps/
│   │   ├── AppEntry.cs                # 应用条目模型
│   │   ├── AppLauncher.cs             # ProcessStartInfo 构建与启动（含提权）
│   │   ├── ShellLinkInfo.cs           # .lnk 解析结果模型
│   │   ├── ShellLinkReader.cs         # MS-SHLLINK 二进制直读
│   │   ├── StartMenuScanner.cs        # 开始菜单扫描
│   │   └── UninstallerFilter.cs       # 卸载 / 无效项过滤
│   ├── Search/
│   │   ├── AppSearch.cs               # 应用搜索入口
│   │   ├── MatchResult.cs             # 命中结果
│   │   ├── SearchPrecisionScore.cs    # 匹配精度评分
│   │   └── StringMatcher.cs           # 前缀 / 子串 / 首字母缩写匹配
│   └── Configuration/
│       ├── AppConfig.cs               # 配置模型、布局模式与自定义 JSON 转换器
│       ├── ConfigStore.cs             # 配置读写与原子替换
│       ├── DebouncedConfigSaver.cs    # 防抖写盘与退出刷盘
│       ├── PanelConfig.cs             # 分组 / 网格 / 格子模型与操作
│       ├── ShortcutItem.cs            # 面板快捷项与路径解析工厂
│       └── KeyDeckJsonContext.cs      # System.Text.Json 源生成上下文
├── src/KeyDeck/                       # Windows 桌面入口（net11.0-windows，PublishAot）
│   ├── Program.cs                     # [STAThread] 单实例守卫 + AwAppBuilder 启动
│   ├── KeyDeckApp.cs                  # 窗口生命周期、图标、热键、托盘、多屏定位
│   ├── Assets/
│   │   ├── keydeck.ico                # 程序图标（多尺寸 ICO）
│   │   └── keydeck-256.png            # 窗口 / 托盘图标（嵌入资源）
│   ├── Platform/
│   │   ├── NativeMethods.cs           # [LibraryImport] Win32 互操作
│   │   └── AppIcons.cs                # 图标提取（HICON → RGBA）
│   └── UI/
│       ├── MainView.cs                # 双栏组件树与响应式状态
│       ├── CLaunchPanel.cs            # CLaunch 分组 / 网格 / 编辑器 / 拖放
│       ├── AppIconCache.cs            # 图标位图缓存
│       ├── IconFallback.cs            # 无图标时首字母徽标与配色
│       └── KeyDeckStyles.cs           # 全局 CSS 样式表
└── tests/KeyDeck.Core.Tests/          # xUnit 单元测试（147 项）
```

`ref/Flow.Launcher-2.1.4` 是 Flow.Launcher 2.1.4 的参考源码，仅用于设计借鉴，不参与编译。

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
- AwAUI 无边框亚克力窗口、启动隐藏、多屏光标定位、失焦 / `Esc` 隐藏、固定按钮、托盘图标与菜单；
- 全局热键注册与回退；
- 开始菜单扫描、`.lnk` 二进制解析、零延迟搜索、应用启动与提权；
- 左右 / 上下布局、可配置分栏比例、5×4 默认网格与行列调整、分组 / 格子增删改；
- 真实 OLE 拖放（文件 / 文件夹 / `.lnk`）添加格子；
- Tab / Ctrl+1~9 / 滚轮切换分组与空查询数字快捷启动；
- 源生成 JSON 持久化、防抖原子写入、重启与托盘重载恢复；
- 由 `logo.jpg` 生成的多尺寸透明程序图标（`keydeck.ico`）及窗口 / 托盘应用图标；
- NativeAOT 发布（约 12.01 MB 单文件）及真实桌面冒烟（热键呼出、搜索启动 Notepad3、托盘显隐、左右 / 上下布局、面板交互与持久化）。

任务追踪使用 BeadSharp (`bds`)，状态保存在 `.bdsharp/`，可用 `bds ready` 查看当前可执行任务。

## 许可

MIT License，详见 `LICENSE`。
