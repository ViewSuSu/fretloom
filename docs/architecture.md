# Fretloom 架构说明

> 面向贡献者与维护者。读完这一页，你应该知道一个功能该改哪个项目、数据存在哪里、为什么没有用 XAML 与 MVVM 框架。

## 1. 项目地图

```
Fretloom.slnx
├── Fretloom.Core/          纯 C# 领域层（net10.0，无 UI 依赖）
│   ├── Models.cs           ScaleId / TuningId / Exercise / ChordDef / PlanItem ...
│   ├── MusicTheory.cs      音阶、调弦、指板音、寻位、拍号、格式化
│   ├── DateHelpers.cs      日期键、近 N 天、连续/最长打卡、问候语
│   ├── Data/               18 首练习 + 12 句分风格乐句、21 个和弦 + CAGED、4 阶段 12 任务
│   ├── State/AppState.cs   AppStore：本地 JSON 状态与所有记录操作
│   └── Audio/              AudioClip / WavEncoder / GuitarSynth / IAudioBackend
├── Fretloom.Core.Tests/    xUnit：238 个用例
├── Fretloom/               共享 Avalonia UI 库（net10.0）
│   ├── App.axaml(.cs)      应用与全局 Fluent 主题微调
│   ├── Theme.cs            Palette、字体、Ui 布局与组件帮助方法
│   ├── Icons.cs            24×24 线性图标路径
│   ├── Controls/           自绘控件
│   ├── Services/           AppServices、PracticePlayback
│   └── Views/              MainView、PageFactory 与 Pages/
├── Fretloom.Desktop/       桌面入口 + 音频后端（Windows: NAudio；Linux: 随包 SDL2；macOS: afplay）+ Linux 内嵌字体
├── Fretloom.Android/       Android 入口
├── Fretloom.iOS/           iOS / iPadOS 入口
├── Fretloom.Browser/       实验性 Browser 入口（不参与发布）
├── site/                   GitHub Pages 产品落地页
└── .github/workflows/      ci.yml / release.yml / pages.yml
```

依赖方向严格单向：`Fretloom.Core` 不引用 Avalonia；平台入口只引用 `Fretloom`（进而引用 `Core`）。领域逻辑与数据不依赖平台，因此 238 个测试可在 Linux / Windows runner 上快速运行。

## 2. UI 层

### 2.1 纯 C# 构建，不用 XAML 视图与 MVVM 框架

页面、控件与样式全部由 C# 代码构建，模板里生成的 XAML 视图与 ViewModel 已删除。原因：

- 大量界面是**自绘控件**（指板、六线谱、和弦图、进度环、周柱图），XAML 帮不上忙；
- 页面是「数据 + 交互」强耦合的练习工具，`Rebuild()` / 局部刷新比双向绑定更直接、更可预测；
- 避免编译绑定与运行时反射绑定的差异，出问题容易在编译期暴露；
- 只需要一个共享 UI 库，桌面、Android、iOS、Browser 共用。

`Theme.cs` 的 `Ui` 静态类提供 `T`（TextBlock）、`Display`（衬线标题）、`Card`、`VStack`/`HStack`、`Btn`、`Badge`、`PageTitle` 等帮助方法。`Palette` 是唯一色板来源：

| Token | 色值 | 用途 |
| --- | --- | --- |
| Paper | `#F3EFE4` | 暖纸背景 |
| Surface / White | `#FBF8F1` / `#FFFFFF` | 卡片 |
| Forest / Ink | `#183B2D` / `#1D2A24` | 深绿侧栏、正文 |
| Amber / AmberDeep | `#E8914A` / `#C56D2F` | 主行动、强调 |
| Sage / Clay / Gold | 柔和辅助色 | 分类、状态、插画 |

字体：Windows / macOS 上 `AppTheme.Display` 用 Georgia / 宋体衬线做大标题，`Sans` 用系统无衬线正文，`Mono` 用于数字与标签。Linux 构建把 Noto Serif SC / Noto Sans SC（OFL）作为 `AvaloniaResource` 内嵌到 `Fretloom.Desktop`，通过 `avares://Fretloom.Desktop/Assets/Fonts#…` 引用，不依赖系统 CJK 字体；`AppTheme.FitLineHeight` 会在 Linux 上放宽偏紧的行高，避免 Noto 字形的升降部被裁切。

### 2.2 壳层与路由

`Views/MainView.cs` 是自适应外壳：

- 宽度 ≥ 1120：左侧 250 px 深绿侧边栏（练习室 / 工具箱 / 我的 + 今日目标卡 + 用户卡）。
- 宽度 < 1120：顶栏（Logo + 连续天数 + 头像）+ 底部 5 个 Tab（今日 / 指板 / 曲库 / 工具 / 我的）。
- 路由 `/practice/{id}` 为沉浸式练习室：隐藏顶栏与底部导航，减少边距。
- 导航是**内存状态路由**：`AppServices.CurrentRoute` + `Navigate(route)`；`PageFactory.Create(route, services)` 根据路径与查询串构造页面。启动参数 `--route=/atlas` 可指定初始页；浏览器地址栏不随导航变化。
- 每个页面都是 `UserControl`，由 `MainView` 放入滚动容器；练习室使用自己的滚动布局。

`AppServices` 是一个轻量服务容器：`Store`（`AppStore`）、`Synth`（`GuitarSynth`）、`PlayClip` / `StopAudio`、`Toast`、`Navigate`。没有 DI 容器，也没有全局静态状态（`AudioBackendRegistry.Current` 除外，用于平台注册音频后端）。

### 2.3 自绘控件

| 控件 | 说明 |
| --- | --- |
| `FretboardControl` | 0–15 品指板（`FretCount` 可调），支持音名/级数/音程标签、把位范围、外音淡化、悬停与点击；实现 `ICustomHitTest` 以便自绘格子接收指针；寻音模式下隐藏答案，答对绿、答错红并揭晓全部位置。 |
| `TabViewControl` | 六线谱：节奏符干/符梁、泛音〈12〉、和弦标记、循环片段底色、播放头、当前音高亮；横向滚动。 |
| `ChordDiagramControl` | 和弦图：低 E 在左、高 e 在右，根音琥珀、横按、空弦 ○、闷音 ×、手指编号。 |
| `FocusFretboardControl` | 练习室右侧的小指板，显示当前音与手指。 |
| `ProgressRingControl` / `LineProgress` / `WeekChartControl` | 进度环、线性进度、周柱图。 |
| `CoverArtControl` | 曲库封面装饰。 |
| `PageHeaderControl` | 响应式页头：标题字号随宽度 44→38→35→33，actions 在窄屏折到标题下方。 |
| `AdaptiveGrid` / `SplitLayout` / `FlowPanel` | 响应式布局基础。 |

### 2.4 页面与职责

| 路由 | 页面 | 主要数据 / 记录 |
| --- | --- | --- |
| `/` | `DashboardPage` | 今日三件事、目标环、近 7 天柱图、推荐与最近练习 |
| `/atlas` | `AtlasPage` | 音阶/根音/调弦探索、听音阶、寻音挑战；`RecordAtlasRound` |
| `/library` | `LibraryPage` | 18 首练习筛选/搜索、已练与最佳 BPM |\n| `/caged` | `CagedPage` + `CagedMapControl` | CAGED 五型地图、单型例练、认形状/记位置自测；`RecordCagedRound` |\n| `/licks` | `LicksPage` | 12 句分风格乐句（6 种风格），示听/跟练/转调入口；`LickLibrary` |\n| `/transpose` | `TransposePage` | 转调 5 题、原调/转调 TAB 对照与听辨；`RecordTransposeRound` |
| `/practice/{id}` | `PracticePage` + `PracticePlayback` | 18 首练习 + 12 句乐句的六线谱、跟练、变速循环、结果；`RecordExercise` |
| `/toolbox` | `ToolboxPage` | 六张工具入口卡：节奏、耳力、CAGED、乐句、转调、和弦 |
| `/rhythm` | `RhythmPage` | 节拍器；`RecordRhythm` |
| `/ear` | `EarPage` | 三种听辨模式；`RecordEarRound` |
| `/chords` | `ChordsPage` | 21 个和弦、逐弦指法、试听；CAGED 入口指向 `/caged` |
| `/plan` | `PlanPage` | 4 阶段 12 任务；`TogglePlanItem` |
| `/profile` | `ProfilePage` | 统计、目标、音量、导入导出、重置 |

## 3. 状态与持久化

`AppStore` 是唯一的数据入口：

- 启动时从 JSON 读取并 `Normalize`（缺字段补默认、越界值夹紧）；损坏文件回退为初始状态。
- 所有写操作先 `Clone` 当前状态 → 修改副本 → `Commit`（替换引用、写盘、触发 `Changed`）。读到的 `State` 不可变地替换，页面可安全读取。
- `Sessions` 最多保留 800 条，新的在前。
- 导出 = 序列化整个 `AppState`；导入先校验根对象包含 `sessions` 或 `profile`，避免把任意 JSON 当成空备份覆盖现有数据。
- 存储路径：`FRETLOOM_STATE_PATH` → 否则 `LocalApplicationData/Fretloom/state.json`。浏览器 / 无写权限环境写盘失败不会影响内存中的会话。

主要数据块：`Profile`（昵称、每日目标、加入日期）、`Settings`（音量、默认根音/音阶/调弦）、`ExerciseProgress`（完成次数、最佳 BPM、最近练习）、`AtlasProgress`（轮数、正确数、最佳分数与连对、按音名的对错统计）、`EarProgress`（整体与分模式）、`RhythmProgress`（次数、最佳 BPM）、`PlanProgress`（手动勾选与自动里程碑键）、`LastExerciseId`。

**里程碑键**：`exercise:{id}`、`atlas:quiz`、`ear:round`。`PlanLibrary.IsItemDone` 在任务自身 id 或里程碑键为 true 时判定完成；手动取消里程碑任务时会同时清掉对应里程碑键。

## 4. 音频

- `GuitarSynth` 纯 C# 实现：加法合成拨弦音（多个谐波 + 指数衰减包络）、泛音、节拍器点击、Pad 和弦、扫弦/分解、音阶与练习片段、预备拍。输出 `short[]`，`WavEncoder` 生成 44 字节头 + 16-bit 单声道 44.1 kHz PCM。
- `AudioClip` 自带 `Wav` 与 `DurationSeconds`。
- `IAudioBackend.PlayAsync(clip, loop, volume, ct)` / `Stop()`；`AudioBackendRegistry.Current` 由平台入口在启动时注册。
  - Windows：`DesktopAudioBackend` 使用 NAudio `WaveOutEvent`，从内存 WAV 播放；无设备时静默等待时长。
  - Linux：`Sdl2AudioBackend` 用 P/Invoke 调随包发布的 `libSDL2-2.0.so.0`（`SDL_OpenAudioDevice` + `SDL_QueueAudio`，16-bit 单声道 44.1 kHz），按当前音量缩放 PCM；循环通过持续补队列实现。SDL 运行时会动态加载 ALSA / PulseAudio（自带 disk / dummy 驱动）；`SDL_Init` 或打开设备失败时退回 `ProcessAudioBackend`，再失败则静音计时。
  - macOS：`ProcessAudioBackend` 写临时 WAV，用系统自带的 `afplay` 播放；找不到播放器时静默等待时长。
  - 浏览器 / 测试：`NullAudioBackend`。
- 平台音频代码通过 csproj 条件编译隔离：`FretloomUseWindowsAudio` 为 true 时定义 `WINDOWS_AUDIO` 并引用 NAudio、排除 `ProcessAudioBackend.cs` 与 `Sdl2AudioBackend.cs`；`FretloomLinuxDesktop` 为 true（RID 以 `linux` 开头）时把 `Native/linux-x64/libSDL2-2.0.so.0` 复制到输出、把内嵌字体作为 `AvaloniaResource`，并开启 `InvariantGlobalization`。Linux / macOS 发布物中不包含 NAudio。
- `PracticePlayback`：`Stopwatch` + `DispatcherTimer` 驱动 UI；按小节/拍生成并播放片段；`guide`（示范）/`follow`（跟弹）两种模式；预备拍、节拍器、伴奏开关；速度 50%–100% 与 ±BPM；循环片段；暂停/恢复/停止；完成时调用 `RecordExercise`。速度或循环设置在播放中变化会从当前拍重新开始。
- `EarPage`、`RhythmPage`、`ChordsPage` 直接调用 `Synth.RenderSequence` / `RenderMetronomeBar` / `RenderChord`，经 `AppServices.PlayClip` 播放。

## 5. 响应式与可访问性

- 断点：壳层 1120；多数页面在 1000 / 880 / 820 / 760 / 680 / 560 / 430 处调整列数、字号或换行。
- `PageHeaderControl` 在 <860 px 时把操作按钮折到标题下方；标题在 <430 px 降到 33 px，避免孤字。
- 最小窗口 380×680；手机 390×844 下所有页面无横向溢出，六线谱自身可横向滚动。
- 交互控件使用原生 `Button` / `TextBox` / `ComboBox` / `Slider`，可用 Tab 与 Enter/Space 操作；主要控件带 `AutomationProperties.AutomationId` 与 `Name`（例如 `atlas-*`、`practice-*`、`ear-*`、`rhythm-*`、`plan-*`、`profile-*`、`library-*`），便于 UI 自动化。
- 图标均为自绘路径，无外部字体图标；全局 `Button:pointerover` 样式保留各按钮自定义底色。

## 6. 扩展指南

- **加一首练习**：在 `Fretloom.Core/Data/ExerciseLibrary.cs` 增加 `Exercise`（notes 的 `Beat` 以四分音符拍计，`String` 1=高音 E）；在 `ExerciseLibraryTests` 里更新数量断言；曲库与首页自动出现。
- **加一个音阶**：在 `ScaleId` 加枚举、`MusicTheory.Scales` 加定义；界面下拉自动出现。
- **加一个页面**：在 `Views/Pages` 建 `UserControl`，在 `PageFactory.Create` 注册路由，在 `MainView` 的导航高亮规则中归类（如需）。
- **加一个平台**：新建入口项目引用 `Fretloom`，启动时设置 `AppServices`；如需音频实现一个 `IAudioBackend` 并注册。发布矩阵在 `release.yml` 增加 job，产物上传后由 `release` job 统一汇总。
- **改主题**：只改 `Palette` 与 `Theme.cs`；自绘控件从 `Palette` 取色，不要在页面里写死颜色（透明叠色除外）。

## 7. 为什么不是 React / PWA

项目最初以 Web 原型做过设计与内容验证，随后明确采用 **Avalonia + C#** 作为正式技术栈：一份 C# 代码覆盖 Windows、Linux、macOS、Android、iOS，桌面端自包含发布，不依赖浏览器与在线服务，也更贴合「本地优先、离线可用」的产品定位。旧 Web 原型不属于本仓库。
