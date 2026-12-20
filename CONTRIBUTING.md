# 参与贡献

感谢你愿意一起把 Fretloom 做得更好。这是一个本地优先、跨端的吉他指板进阶练习室，使用 **Avalonia 12 + C# / .NET 10**。

## 开始之前

- 先看 [README](README.md)、[docs/architecture.md](docs/architecture.md) 与 [docs/research.md](docs/research.md)，了解产品定位与代码结构。
- 小改动可以直接提 PR；较大的功能（新页面、新音频引擎、新平台）建议先开 Issue 描述使用场景与设计，避免重复劳动。
- 行为准则：友善、具体、对事不对人；不发布他人的付费课程内容、TAB 或受版权保护的音频。

## 开发环境

- .NET 10 SDK（开发环境为 11.0.100，目标框架 net10.0）
- 桌面运行：Windows / macOS 任一（发布目标为 `win-x64`、`osx-arm64`、`osx-x64`）
- 移动构建（可选）：`dotnet workload install android`
- Android 构建需要 JDK 21 与 Android SDK

```bash
dotnet build Fretloom/Fretloom.csproj
dotnet build Fretloom.Desktop/Fretloom.Desktop.csproj
dotnet test Fretloom.Core.Tests -c Release
dotnet run --project Fretloom.Desktop -- --route=/atlas
```

如果本地 `dotnet test` 的 testhost 因系统权限无法启动（Windows 上 `Win32Exception (5) OpenProcess`），把 `Fretloom.Core.Tests/bin/Debug/net10.0` 复制到临时目录后执行 `dotnet vstest Fretloom.Core.Tests.dll`；CI 的 Ubuntu / Windows runner 上 `dotnet test` 正常。

## 代码约定

- **领域逻辑放 `Fretloom.Core`**，并配单元测试；UI 只做展示与交互。不要从 Core 引用 Avalonia。
- **数据与文案**：练习、和弦、路径在 `Fretloom.Core/Data/`；改数量或结构时同步更新 `Fretloom.Core.Tests` 中的断言。
- **UI 用 C# 构建**：复用 `Theme.cs` 的 `Palette`、`Ui.*` 与现有控件，不要在页面里硬编码颜色（透明叠色除外）。自绘控件用 `Palette` 取色，保证浅色主题一致。
- **响应式**：新增页面请在 1440×1000、768×1024、390×844 三个尺寸自测；窄屏下不能横向溢出（可横向滚动的六线谱除外）。
- **可访问性**：交互控件优先用原生 `Button` / `TextBox` / `ComboBox` / `Slider`，提供有意义的文本；给主要控件加 `AutomationProperties.AutomationId` 与 `Name`。
- **数据兼容**：修改 `AppState` 时保持旧存档可读（新增字段给默认值，`Normalize` 中补缺），并在 `AppStoreTests` 增加持久化 / 导入导出用例。
- **音频**：新增声音请走 `GuitarSynth` + `IAudioBackend`，不要在页面直接引用平台 API；确保没有音频设备时仍能静默运行。
- **跨平台**：避免在共享 UI 里使用平台特定 API；桌面端平台差异用条件编译或 `IAudioBackend` 隔离，并验证 `win-x64`、`osx-arm64`、`osx-x64` 的发布构建（Linux 与 iOS 自 v1.0.1 起不再发布）。

## 提交与 PR

1. 从 `main` 开分支：`feat/xxx`、`fix/xxx`、`docs/xxx`。
2. 提交信息建议用祈使句，说明「做了什么、为什么」；一个 PR 聚焦一件事。
3. PR 描述请包含：改动摘要、关联 Issue、验证方式（测试命令 / 截图 / 交互步骤）。
4. 确保 `dotnet test Fretloom.Core.Tests` 与 `dotnet build Fretloom.Desktop/Fretloom.Desktop.csproj` 通过；涉及 UI 的改动请附 1440 与 390 宽度截图。
5. 涉及发布流程或项目文件的改动，请同时更新 `docs/release.md`。

## 新增内容的小抄

- **新练习**：`Fretloom.Core/Data/ExerciseLibrary.cs` 加 `Exercise`（音符 `Beat` 以四分音符拍计，`String` 1 = 高音 E）；更新 `ExerciseLibraryTests` 数量断言；曲库、首页、路径自动出现。
- **新音阶 / 调弦**：`Models.cs` 枚举 + `MusicTheory.cs` 定义；界面下拉自动出现。
- **新页面**：`Views/Pages` 建 `UserControl` → `PageFactory.Create` 注册路由 → 在 `MainView` 需要时归类导航高亮。
- **新和弦**：`ChordLibrary.cs` 加 `ChordDef`，六弦指法从 6 弦（低 E）到 1 弦（高 e），-1 表示闷音；测试会自动校验 6 个位置。
- **新平台**：新建入口项目引用 `Fretloom`，注册 `IAudioBackend`；在 `release.yml` 加 job 与 artifact，`release` job 会自动汇总。

## 许可

提交贡献即表示你同意以 [MIT License](LICENSE) 授权你的贡献，并确认内容为原创或具有可再分发许可。
