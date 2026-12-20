# Fretloom · 弦迹

> **把指板，练成你的地图。**
> 面向「会弹一点，但指板不熟」的成人指弹爱好者的跨端吉他进阶练习室。

[![CI](https://github.com/ViewSuSu/fretloom/actions/workflows/ci.yml/badge.svg)](https://github.com/ViewSuSu/fretloom/actions/workflows/ci.yml)
[![Release all platforms](https://github.com/ViewSuSu/fretloom/actions/workflows/release.yml/badge.svg)](https://github.com/ViewSuSu/fretloom/actions/workflows/release.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-183B2D.svg)](LICENSE)
[![Avalonia 12](https://img.shields.io/badge/Avalonia-12-183B2D.svg)](https://avaloniaui.net/)
[![.NET 10](https://img.shields.io/badge/.NET-10-183B2D.svg)](https://dotnet.microsoft.com/)

**官网 / 下载页**：[viewsusu.github.io/fretloom](https://viewsusu.github.io/fretloom/) · **最新版本**：[Releases](https://github.com/ViewSuSu/fretloom/releases/latest) · **竞品调研**：[docs/research.md](docs/research.md)

![Fretloom 今日练习](docs/shots/dashboard.png)

Fretloom 不是一个更大的曲库，也不是又一个「听音打分器」。它把 **听到 → 在指板上找到 → 弹出来 → 放进音乐** 串成一个闭环：用指板地图把音名、级数、音程与调弦可视化，用寻音挑战逼你真正找到音，再用 9 首原创短练习曲把刚认出的位置变成手指的记忆。

全部练习音色由纯 C# 实时合成，**不需要联网、不需要账号**；练习记录只保存在本机，可随时导出 JSON 备份。

---

## 功能一览

| 模块 | 你能做什么 |
| --- | --- |
| **今日练习** | 每天三件小事（寻音、跟练、耳力）+ 连续打卡 + 今日目标环 + 最近 7 天节奏图；打开就知道今天练什么。 |
| **指板地图** | 11 种音阶 × 12 个根音 × 4 种调弦，0–15 品完整指板（低品到高品都在一张图上）；按音名 / 级数 / 音程查看，切换把位范围、显示外音；点任意品格听音并看音高。 |
| **寻音挑战** | 10 题一轮，给出目标音名（或级数）在指板上找出来；答对绿、答错红并揭晓所有正确位置，记录连对、正确率与每个音名的强弱项。 |
| **练习曲库** | 18 首原创指弹/音阶练习：9 首基础曲目 + 3 首 0–15 品全指板音阶 + 6 个 CAGED 例练；可搜索、按方向/难度筛选。 |
| **CAGED 记忆** | 五型地图（C→A→G→E→D 在 0–15 品上的真实位置）+ 单型详情与例练 + 「认形状 / 记位置」两种记忆自测。 |
| **乐句工坊** | 12 句常用乐句，分布鲁斯、摇滚、乡村、爵士、民谣指弹、放克六种风格；每句 4 小节，带六线谱、示范与跟练入口。 |
| **转调练习** | 选一句乐句、换一个调：算清移动几品，再听原调与转调后的整段 TAB，把「CAGED 形状在琴颈上整体平移」练成直觉。 |
| **跟练播放器** | 六线谱 + 实时高亮 + 当前位置指板；听示范 / 跟弹两种模式；预备拍、节拍器、伴奏开关；50%–100% 变速、±BPM、循环片段、空格播放/暂停；练完记录用时、速度与完成次数。 |
| **节奏工坊** | 40–220 BPM 节拍器，4/4、3/4、6/8、2/4 拍号；四分/八分/三连音/十六分细分；重音开关、Tap 测速、速度预设、计时与练习记录。 |
| **耳力训练** | 音程听辨（11 种）、听音辨名（C 大调 7 个音名）、音阶度数（1–7 级）三种模式；每轮 10 题，即时反馈、逐题回顾、正确率与分模式档案。 |
| **和弦词典** | 21 个常用和弦（开放、横按、七和弦、色彩和弦）；大图和弦图 + 逐弦指法 + 扫弦/分解试听；CAGED 五种可移动形状与 C 大调示例。 |
| **工具箱** | 节奏、耳力、CAGED、乐句、转调、和弦六张工具卡；同样入口也能从侧边栏或底部「工具」进入。 |
| **进阶路径** | 4 个阶段、12 个任务；完成寻音、耳力或练习曲自动打勾，也可以手动补记；总进度、当前阶段与「继续下一项」。 |
| **学习档案** | 累计时长、连续/最长打卡、练习次数、寻音与耳力正确率、近 7 天柱图、最近练习；昵称、每日目标、音量；JSON 导出/导入与重置。 |
| **跨端** | Windows / Linux / macOS 桌面端 + Android APK + iOS 模拟器包；窄屏自动切换为顶栏 + 底部五个 Tab，390 px 手机宽度可用。 |

### 18 首内置练习

#### 9 首基础曲目（原创）

| # | 曲名 | 主题 | 难度 / BPM | 调弦 |
| --- | --- | --- | --- | --- |
| 01 | 晨光 | C 大调双八度音阶 | 入门 · 76 | 标准 |
| 02 | 晨露 | C 大调五声开放把位 | 入门 · 72 | 标准 |
| 03 | 松风 | G 大调三度模进 | 进阶 · 86 | 标准 |
| 04 | 双声 | G/B 弦三度双音导航 | 进阶 · 72 | 标准 |
| 05 | 指纹 | Travis 交替低音 C 大调 | 进阶 · 68 | 标准 |
| 06 | 微光 | Em7 分解和弦律动 | 进阶 · 70 | 标准 |
| 07 | 山谷回声 | DADGAD 泛音与留白 | 进阶 · 60 | DADGAD |
| 08 | 蛛网 | 半音阶爬格 | 进阶 · 64 | 标准 |
| 09 | 夜航 | A 小调布鲁斯 12 小节 | 挑战 · 78 | 标准 |

每首练习包含完整六线谱（节奏、和弦、右手指法、击勾滑与泛音标记）、建议 BPM、分步练习与可循环片段。

#### 3 首全指板音阶：从低品一路延展到高品，不限某个把位

| 曲名 | 主题 | 难度 / BPM | 音域 |
| --- | --- | --- | --- |
| 长阶 | C 大调全指板音阶（三音一弦） | 进阶 · 72 | 6 弦空弦 E2 → 1 弦 15 品 G5 → 原路返回 |
| 山脊 | G 大调全指板音阶（三音一弦） | 进阶 · 76 | 6 弦 3 品 G2 → 1 弦 15 品 G5 → 原路返回 |
| 潮汐 | A 小调五声音阶全指板 | 进阶 · 72 | 5 弦空弦 A2 → 1 弦 15 品 → 原路返回 |

指板地图同样覆盖 **0–15 品**，把位只是可选的观察窗口；音阶练习本身就是「每三四个音换一次窗口」，把整条琴颈连成一条路线。

#### 6 个 CAGED 例练

| 曲名 | 形状 / 位置 | 说明 |
| --- | --- | --- |
| C 型 · 开放把位琶音 | C 型 · 0–3 品 | 5 弦 3 品、2 弦 1 品两个根音，C–E–G 分解琶音 |
| A 型 · 3–5 品琶音 | A 型 · 3–5 品 | 5 品小横按，根音 5 弦 3 品 / 2 弦 5 品 |
| G 型 · 5–8 品琶音 | G 型 · 5–8 品 | 六根弦全用，根音 6 弦 8 品 / 1 弦 8 品 |
| E 型 · 8–10 品琶音 | E 型 · 8–10 品 | 8 品大横按，根音 6 弦 8 品 / 1 弦 8 品 |
| D 型 · 10–13 品琶音 | D 型 · 10–13 品 | 只弹 4–1 弦，根音 4 弦 10 品 / 2 弦 13 品 |
| 五型贯通 | C → A → G → E → D · 0–13 品 | 同一个 C 大三和弦从开放把位一路弹到 13 品，每两小节换一型 |

### 乐句工坊：12 句分风格乐句

| 风格 | 乐句 | 调式 / 音域 |
| --- | --- | --- |
| 布鲁斯 | 蓝调起手式 · 蓝调回旋 | A 小调布鲁斯 · 0–10 品 / 2–8 品，♭5 经过音 |
| 摇滚 | 五声冲刺 · 双音推进 | E 小调五声 · 0–12 品跑动 / 5–12 品双音 |
| 乡村 | 乡村双音 · 班卓轮指 | G 大调击勾弦 · 0–7 品；C 大调跨弦轮指 · 3–12 品 |
| 爵士 | 爵士 II–V · 七和弦分解 | Dm7–G7–Cmaj7 · 3–10 品；Cmaj7–Am7–Dm7–G7 · 4–10 品 |
| 民谣指弹 | Travis 小句 · DADGAD 涟漪 | C 大调交替低音 · 0–7 品；DADGAD 泛音 · 0–12 品 |
| 放克 | E9 切分 · Dorian 切分 | E Mixolydian · 0–12 品；D Dorian · 5–10 品 |

每句都是 4 小节的真实练习对象：可直接听示范、看六线谱、进跟练播放器，或送去转调练习。

---

## 截图

| 指板地图 · 探索 | 寻音挑战 |
| --- | --- |
| ![指板地图](docs/shots/atlas.png) | ![寻音挑战](docs/shots/atlas-quiz-feedback.png) |
| **跟练播放器** | **练习曲库** |
| ![跟练](docs/shots/practice.png) | ![曲库](docs/shots/library.png) |
| **耳力训练** | **节奏工坊** |
| ![耳力](docs/shots/ear-feedback.png) | ![节拍器](docs/shots/rhythm-running.png) |
| **和弦词典** | **进阶路径** |
| ![和弦](docs/shots/chords.png) | ![路径](docs/shots/plan.png) |
| **CAGED 记忆 · 五型地图** | **CAGED 记忆自测** |
| ![CAGED 记忆](docs/shots/caged.png) | ![CAGED 自测](docs/shots/caged-quiz.png) |
| **乐句工坊 · 分风格乐句** | **转调练习 · 算清移动几品** |
| ![乐句工坊](docs/shots/licks.png) | ![转调练习](docs/shots/transpose-answered.png) |
| **全指板音阶 · 长阶（0–15 品）** | **CAGED 例练 · E 型琶音** |
| ![全指板音阶](docs/shots/practice-fullneck.png) | ![CAGED 例练](docs/shots/practice-caged.png) |

<p align="center">
  <img src="docs/shots/mobile-dashboard.png" width="24%" alt="手机端今日练习" />
  <img src="docs/shots/mobile-atlas.png" width="24%" alt="手机端指板地图" />
  <img src="docs/shots/mobile-practice.png" width="24%" alt="手机端跟练" />
  <img src="docs/shots/mobile-library.png" width="24%" alt="手机端曲库" />
</p>

更多桌面与手机截图见 [`docs/shots`](docs/shots)。所有截图均为真实 Avalonia 桌面应用在 1440×1000 与 390×844 下的窗口截图。

---

## 下载与安装

最新版本见 **[Releases](https://github.com/ViewSuSu/fretloom/releases/latest)**，一次发布同时提供：

| 平台 | 文件 | 说明 |
| --- | --- | --- |
| Windows x64 | `Fretloom-windows-x64.zip` | 解压后运行 `Fretloom.Desktop.exe`。已内置 .NET 运行时与音频组件，**无需安装任何依赖**。未购买代码签名证书，SmartScreen 可能提示未知发布者 →「更多信息 → 仍要运行」。 |
| Linux x64 | `Fretloom-linux-x64.tar.gz` | 解压后 `./Fretloom.Desktop`。已内置 .NET 运行时、中文字体、SDL2 音频库，**不需要安装 .NET、字体、ffmpeg 或 ICU**。只需要桌面发行版自带的 X11/Wayland 图形库与 fontconfig。 |
| macOS Apple Silicon | `Fretloom-macos-arm64.zip` | 解压得到 `Fretloom.app`，已内置 .NET 运行时，无需另装组件。构建为 ad-hoc 签名，首次打开若被 Gatekeeper 拦截，请右键 → 打开，或执行 `xattr -dr com.apple.quarantine Fretloom.app`。 |
| macOS Intel | `Fretloom-macos-x64.zip` | 同上。 |
| Android | `Fretloom-android.apk` | 支持 Android 6.0+（API 23），手机与平板通用；APK 已自带运行时，允许「安装未知来源应用」后即可安装使用。当前使用调试签名。 |
| iOS / iPadOS | `Fretloom-ios-simulator-arm64.zip` | Apple Silicon Mac 的 Xcode 模拟器包，用于预览与开发验证。**iOS 真机 / App Store 需要 Apple 开发者证书签名**，见下文。 |
| 校验 | `SHA256SUMS.txt` | 所有发布文件的 SHA-256。 |

> **关于 iOS 真机**：苹果要求真机安装必须使用 Apple Developer 证书与描述文件签名，这无法由公共仓库代签。发布流程构建的是可在 Xcode 模拟器中运行的 `.app`（iOS 26.0 SDK，arm64）；真机签名步骤见 [docs/release.md](docs/release.md)。

### 自包含：下载即用，不用先装环境

- **桌面三端**都是 `--self-contained true` 的自包含发布：.NET 10 运行时与所有第三方 DLL 都在压缩包里，用户不需要安装 .NET、SDK 或任何 NuGet 包。
- **Linux 额外内置**：中文字体（Noto Sans SC / Noto Serif SC，SIL OFL）、音频库（自制 SDL2，1.1 MB，运行时动态加载 ALSA / PulseAudio，找不到声卡时自动退回静音计时）、并开启 invariant globalization（不依赖 ICU）。在**没有中文字体、没有 ffmpeg/ffplay、没有音频播放器**的 Ubuntu 24.04 容器里实测可直接启动并正确显示中文（Xvfb 无头验证，仅补装桌面图形库与 fontconfig）。
- **Windows / macOS**：Windows 用包内的 NAudio 播放；macOS 用系统自带的 `afplay`。两者都无需额外安装。
- **Android**：APK 内含 .NET 运行时与全部资源，直接侧载；**iOS** 模拟器包含运行时。
- 需要自备的只有操作系统本身的东西：桌面 Linux 发行版默认的 X11 / Wayland 图形库（含 fontconfig）；iOS 真机 / 商店必需的 Apple 开发者签名。**不需要**安装 .NET、Python、Node、浏览器插件、字体包、ffmpeg、`ffplay`、`mpv`、`paplay`、`aplay` 或 ICU。

![Linux 发布包在无中文字体、无 ffmpeg 的 Ubuntu 24.04 最小环境中的实际截图](docs/shots/linux.png)

<sub>上图：Linux 发布包在没有中文字体、没有 ffmpeg/ffplay、没有音频播放器的 Ubuntu 24.04 容器里（Xvfb 无头启动，仅补装桌面图形库与 fontconfig）直接启动后的真实截图。中文由包内 Noto 字体渲染。</sub>

---

## 从源码运行

**环境**：.NET 10 SDK（仓库在 .NET SDK 11.0.100 下开发，目标框架 `net10.0`）。桌面端在 Windows 上使用 NAudio；Linux 使用随包发布的 SDL2；macOS 使用系统 `afplay`。

```bash
# 桌面端（Windows / Linux / macOS）
dotnet run --project Fretloom.Desktop

# 直接打开某个页面（调试用）
dotnet run --project Fretloom.Desktop -- --route=/atlas
dotnet run --project Fretloom.Desktop -- --route=/practice/fingerprint-travis
```

启动后可用路由：`/`（今日）、`/atlas`、`/atlas?mode=quiz`、`/caged`、`/licks`、`/transpose`、`/library`、`/practice/{id}`、`/toolbox`、`/rhythm`、`/ear`、`/ear?mode=interval|note|degree`、`/chords`、`/plan`、`/profile`。应用内导航使用状态路由，命令行 `--route=` 仅用于指定初始页。

```bash
# 运行核心测试（238 个）
dotnet test Fretloom.Core.Tests

# 只构建共享 UI（不依赖移动端 workload）
dotnet build Fretloom/Fretloom.csproj

# 发布桌面端
dotnet publish Fretloom.Desktop -c Release -r win-x64 --self-contained true -o publish/win-x64
dotnet publish Fretloom.Desktop -c Release -r linux-x64 --self-contained true -o publish/linux-x64
dotnet publish Fretloom.Desktop -c Release -r osx-arm64 --self-contained true -o publish/osx-arm64

# Android（需要 Android SDK 与 JDK 21）
dotnet workload install android
dotnet publish Fretloom.Android -c Release -f net10.0-android -p:AndroidPackageFormat=apk

# iOS（需要 macOS + Xcode 26；目标 iOS 26.0 SDK 包）
dotnet workload install ios
dotnet build Fretloom.iOS -c Release -f net10.0-ios26.0 \
  -p:RuntimeIdentifier=iossimulator-arm64 -p:EnableCodeSigning=false
```

Avalonia Browser 工程（`Fretloom.Browser`）保留在解决方案中作为实验性 WebAssembly 入口，**不在发布矩阵内**；当前正式跨端交付为桌面三平台 + Android + iOS。

---

## 技术架构

```
Fretloom.Core           纯 C# 领域层：乐理、数据、状态、音频合成（无 UI 依赖）
Fretloom.Core.Tests     xUnit 测试：乐理 / 18 首练习 + 12 句乐句 / 和弦 / 路径 / 状态 / 合成 / 日期
Fretloom                共享 Avalonia 12 UI 库（net10.0）：主题、自绘控件、10 个页面
Fretloom.Desktop        桌面入口（Windows / Linux / macOS）
Fretloom.Android        Android 入口（net10.0-android）
Fretloom.iOS            iOS / iPadOS 入口（net10.0-ios26.0）
Fretloom.Browser        Avalonia Browser 实验入口
```

- **Avalonia 12 + C# / .NET 10**，全部 UI 由代码构建，无 XAML 视图层；`Theme.cs` 提供暖纸色（#F3EFE4）、森林绿（#183B2D）、琥珀橙（#E8914A）的编辑式视觉语言。
- **自绘控件**：指板、六线谱、和弦图、CAGED 形状、进度环、周柱图、图标全部用 Avalonia 绘图 API 实现，不依赖图片素材。
- **音频**：`GuitarSynth` 是纯 C# 加法合成器（拨弦、泛音、节拍器、Pad 和弦、扫弦/分解、练习片段、预备拍），输出 16-bit 单声道 WAV；Windows 用 NAudio `WaveOutEvent`，Linux 用随包 SDL2（运行时动态加载 ALSA / PulseAudio），macOS 用系统 `afplay`，浏览器/无设备时静默回退，练习计时与记录照常工作。
- **本地优先**：`AppStore` 把状态写入 JSON（Windows `%LOCALAPPDATA%\Fretloom\state.json`，Linux `~/.local/share/Fretloom/state.json` 或 `$XDG_DATA_HOME`，macOS `~/Library/Application Support/Fretloom/state.json`；可用环境变量 `FRETLOOM_STATE_PATH` 覆盖）。所有写入在异常时静默降级，损坏的存档自动回退默认值。
- **响应式**：≥1120 px 显示侧边栏；更窄时切换为顶栏 + 底部 5 Tab；页面内部用 `AdaptiveGrid` / `SplitLayout` / `FlowPanel` 与按宽度调整的字号布局，最小支持 380 px。

更多设计说明见 [docs/architecture.md](docs/architecture.md)。

---

## 测试与质量

```bash
dotnet test Fretloom.Core.Tests -c Release
```

共 **238** 个 xUnit 用例，覆盖：

- `MusicTheoryTests`：11 种音阶、音名拼写、4 种调弦、指板音高、寻位、拍号换算、频率与时间格式；
- `ExerciseLibraryTests`：18 首练习的结构、音符顺序、节奏、调弦、数据完整性，全指板音阶从低品到 15 品的跨度，CAGED 五型逐型上行；
- `LickLibraryTests`：12 句乐句 / 6 种风格、调式与技巧、覆盖 0–15 品；
- `ChordLibraryTests` / `PlanLibraryTests`：21 个和弦与 CAGED 五型、4 阶段 12 任务与里程碑判定；
- `AppStoreTests`：练习/寻音/耳力/节奏记录、路径勾选、持久化、导入导出、损坏存档、重置、历史上限；
- `GuitarSynthTests`：WAV 头、时长、音量、技巧、扫弦/分解差异、节拍器细分、预备拍与练习片段；
- `DateHelpersTests`：日期键、近 N 天、连续与最长打卡、问候与分钟标签。

> 个别 Windows 环境里 `dotnet test` 的 testhost 启动会被系统拒绝（`Win32Exception (5) OpenProcess`）。这是本机测试宿主权限问题而非用例失败：把 `Fretloom.Core.Tests/bin/Debug/net10.0` 复制到临时目录后执行 `dotnet vstest Fretloom.Core.Tests.dll` 即可绕过；GitHub Actions 的 Linux / Windows runner 上直接 `dotnet test` 正常。

UI 层另用真实窗口截图与点击脚本（`scripts/capture_window.py`、`scripts/click_window.py`、`scripts/launch_app.py`）做过桌面 1440×1000 与手机 390×844 的逐页验收，包括寻音答题反馈、耳力答题与再听、节拍器开始/停止并记录、跟练播放、路径勾选与档案保存。这些脚本是开发辅助，不参与发布构建。

---

## GitHub Actions：五平台一起发布

| 工作流 | 触发 | 内容 |
| --- | --- | --- |
| [`ci.yml`](.github/workflows/ci.yml) | push `main`、PR、手动 | Linux + Windows 跑 238 个核心测试；Linux 构建共享 UI 与桌面发布冒烟；Android 调试 APK 冒烟。 |
| [`release.yml`](.github/workflows/release.yml) | 推送 `v*` 标签、手动（可填版本） | 测试 → 并行构建 Windows x64、Linux x64、macOS arm64 + x64、Android APK、iOS 模拟器包 → **同一个 GitHub Release** 上传全部文件与 `SHA256SUMS.txt`。 |
| [`pages.yml`](.github/workflows/pages.yml) | push `main`、手动 | 把 `site/` 的产品落地页发布到 GitHub Pages。 |

发布新版本只需要：

```bash
git tag v1.0.1
git push origin v1.0.1
```

或在 Actions 页面手动运行 **Release all platforms** 并填写版本号。所有产物先作为 workflow artifacts 上传，再由 `release` job 汇总创建 Release；任一平台失败时不会产生残缺的 Release。签名、证书与商店上架说明见 [docs/release.md](docs/release.md)。

---

## 产品调研

产品方向来自对 14 个产品 / 产品组的桌面研究：Fender Play、Yousician、Guitar Pro 8、Ultimate Guitar、JustinGuitar、TrueFire、Rocksmith+、Chordify、GuitarTuna、Functional Ear Trainer、Fretboard Learn、Tenuto、Pickup Music 等，共 46 条参考文献。

核心结论：

1. 市场不缺内容，缺的是 **「指板内化」闭环**：从照着 TAB 弹，到知道自己在弹什么、离开谱也能找到音。
2. 实时复音识别是重资产，不是入场券；先用客观题判分、录音回听与自评清单做轻反馈。
3. 最值得学的是 **练习播放器的人体工学**：循环、变速、预备拍、同步谱、可视化节拍。
4. 综合平台把指板/耳训当配菜，专项工具把它们做成孤岛——Fretloom 的机会是把两者串成 10–15 分钟的日课。

完整报告（含功能矩阵、用户痛点、P0/P1/P2 建议与全部来源）：**[docs/research.md](docs/research.md)**。

---

## 隐私

- 无账号、无遥测、无网络请求；所有数据保存在本机 JSON。
- 导出备份是普通 JSON 文件，不包含任何账号或设备标识。
- 「学习档案 → 重置学习数据」会二次确认后清空本机记录。

## 已知限制与路线图

- **不做实时音高识别**：当前反馈来自客观题、跟练状态与自我记录，不判断你实际弹得准不准。
- **iOS 发布为模拟器包**：公共仓库没有 Apple 签名证书；真机安装与上架 App Store 需自备证书与描述文件。
- **macOS 为 ad-hoc 签名**：公开分发前建议 Developer ID 签名并 notarize。
- **Linux 需要桌面图形库**：下载包已自带 .NET 运行时、中文字体与 SDL2 音频库；但 X11/Wayland 图形库与 fontconfig 由桌面发行版提供（不打包 display server）。极简的服务器/容器环境需要自行提供这些桌面基础库。
- **浏览器版为实验性**：Browser 工程可编译，但未纳入发布矩阵。
- **路线图**：录音回听与自评清单 → 单音麦克风校验 → 弱项驱动的个性化日课 → 更多练习曲与开放调弦 → 社区分享练习计划。

## 参与贡献

欢迎提 Issue 与 PR。请先阅读 [CONTRIBUTING.md](CONTRIBUTING.md)。

## 许可

[MIT](LICENSE) © 2026 苏畅 (ViewSuSu)。内置练习曲、乐理数据与文案均为本项目原创；竞品调研中的引用内容版权归原作者所有。

Linux 发布包内嵌两份第三方组件：**Noto Sans SC / Noto Serif SC**（SIL Open Font License 1.1，见 [`Fretloom.Desktop/Assets/Fonts/OFL.txt`](Fretloom.Desktop/Assets/Fonts/OFL.txt)）与 **SDL 2.0.10** 音频库（zlib license，见 [`Fretloom.Desktop/Native/linux-x64/SDL2-LICENSE.txt`](Fretloom.Desktop/Native/linux-x64/SDL2-LICENSE.txt)）；解压后的 `licenses/` 目录同时附带这两份许可文本。SDL2 的构建脚本见 [`scripts/build-linux-sdl2.sh`](scripts/build-linux-sdl2.sh)。

---

<p align="center"><sub>Fretloom 弦迹 · 把指板，练成你的地图 · Made with Avalonia + C#</sub></p>
