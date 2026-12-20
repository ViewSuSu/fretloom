# 发布与签名指南

> 目标：一次 tag，GitHub Actions 同时构建 **Windows x64、macOS（arm64 + x64）、Android**，并把全部产物放进**同一个 GitHub Release**。

## 1. 发布流程总览

```
git tag v1.0.1
git push origin v1.0.1
        │
        ▼
release.yml
  ┌─ test    (ubuntu)         238 个核心测试
  ├─ windows (windows-latest) → Fretloom-windows-x64.zip
  ├─ macos   (macos-15 × 2)   → Fretloom-macos-arm64.zip
  │                              Fretloom-macos-x64.zip（两个 matrix job 并行）
  └─ android (ubuntu-latest)  → Fretloom-android.apk
          （test + 4 个构建 job 同时在跑，互不等待）
                  │
                  ▼
  release (ubuntu) needs: [test, windows, macos, android]
      下载全部 artifact → SHA256SUMS.txt → softprops/action-gh-release 创建 Release
```

- **测试与构建并发**：平台 job 不再 `needs: test`，而是和测试同一时刻启动；只有 `release` job 同时需要 `test` 与全部平台成功，因此不会出现测试挂了还发版、或只发布了一半的版本。
- **macOS 拆成并行 matrix**：`arm64` 与 `x64` 各自一个 job（`matrix.arch`），不再在同一个 job 里串行发布；`fail-fast: false` 让两个架构独立完成。
- 也可以手动触发：Actions → **Release all platforms** → Run workflow，填写 `version`（例如 `v1.0.1`）。手动触发同样会创建 / 更新对应 tag 的 Release（`target_commitish` 为当前提交）。
- 每个 job 都上传 workflow artifact；即使只想下载某一平台，也可以在 Actions 运行的 Artifacts 区域单独下载。
- 每个 job 都有 `timeout-minutes`，卡死会明确失败而不是拖到 6 小时默认超时。

### 速度优化（2026-12）

v1.0.1 之前，发布矩阵里唯一的长尾是 iOS 的 **IL stripping（ILLink）**：`Build simulator app` 约 7 分 36 秒，其中 6 分 55 秒花在 `IL stripping assemblies`；Windows / macOS / Linux 各只要约 1 分钟。现在 iOS 与 Linux 已从发布矩阵与源码中移除（见第 7 节），并保留以下通用提速措施：

- **平台与测试并发**：所有平台 job 与 `test` 同时启动，不再串行等待测试完成。
- **macOS 双架构并行**：`arm64` / `x64` 两个 matrix job 同时构建。
- **上传不二次压缩**：上传步骤设 `compression-level: 0`（zip / apk 本身已压缩，避免 `upload-artifact` 再压一遍浪费 CPU）。
- **CI 自动取消过期运行**：`ci.yml` 与 `pages.yml` 用 `concurrency` + `cancel-in-progress: true`，连续 push 时旧运行自动让路；release 用 `cancel-in-progress: false`，避免把正在发布的版本打断。
- **去掉重复构建**：CI 里的 Linux 桌面冒烟 job 与 release 里的 Linux / iOS job 已删除，CI 只保留核心测试与 Android 冒烟。

实测耗时（run `50638397641`，v1.0.1 的 3 平台发布，2026-12-20，GitHub 托管 runner）：**总时长 3 分 18 秒**。

| job | 开始 → 结束（UTC） | 用时 |
| --- | --- | --- |
| Core tests | 14:36:49 → 14:37:12 | 23 s |
| Windows x64 | 14:36:45 → 14:37:48 | 63 s |
| macOS arm64 | 14:36:46 → 14:37:29 | 43 s |
| macOS x64 | 14:36:45 → 14:37:26 | 41 s |
| Android APK | 14:36:51 → 14:39:40 | 2 min 49 s |
| Publish GitHub Release | 14:39:46 → 14:40:01 | 15 s |

5 个 test / 构建 job 都在 14:36:45–51 之间启动（串行等待为 0），`release` 在最后一个平台（Android）结束后才开始。总墙钟时间 ≈ 最慢的平台（Android）+ release。

### 本地模拟发布（不经过 GitHub）

```powershell
# Windows
dotnet publish Fretloom.Desktop -c Release -r win-x64 --self-contained true -p:DebugType=none -o publish/win-x64
Compress-Archive -Path publish/win-x64/* -DestinationPath Fretloom-windows-x64.zip
```

```bash
# macOS（在 macOS 上）
dotnet publish Fretloom.Desktop -c Release -r osx-arm64 --self-contained true -p:DebugType=none -o publish/osx-arm64

# Android（需要 JDK 21 与 Android SDK）
dotnet workload install android
dotnet publish Fretloom.Android -c Release -f net10.0-android -p:AndroidPackageFormat=apk -p:AndroidKeyStore=false
```

> **JDK 版本**：.NET Android 构建要求 JDK 21。JDK 25 会报 `XA0030: 不支持使用 JDK 版本 25.0.4.1 生成`。CI 使用 `actions/setup-java@v4` 的 Temurin 21；本地请把 `JAVA_HOME` 指向 JDK 21，并设置 `ANDROID_HOME` / `ANDROID_SDK_ROOT`。

## 2. 各平台说明

### Windows x64

- `dotnet publish ... -r win-x64 --self-contained true`，包含 .NET 运行时，无需用户安装 .NET。
- 已检查发布物中的 `coreclr.dll` / `hostfxr.dll` / `hostpolicy.dll` / `libSkiaSharp.dll` / `NAudio.*` 不引用 `VCRUNTIME*` / `MSVCP*`，因此不依赖 VC++ 可再发行包。
- NAudio 仅在 `win*` RID 或 Windows 本机构建时引用（`FretloomUseWindowsAudio`）；macOS 发布物不含 NAudio，使用系统 `afplay` 播放。
- 未购买代码签名证书：SmartScreen 可能提示未知发布者。正式分发可购买 EV / OV 证书后用 `signtool` 签名 `Fretloom.Desktop.exe` 及 DLL，再打包。
- 当前选择便携 zip（解压即用），避免安装权限与卸载残留。

### macOS（arm64 + x64）

- 两个 RID 分别发布：`osx-arm64` 与 `osx-x64`，各自打包为 `Fretloom.app`（`Contents/MacOS` 放发布物，`Contents/Info.plist` 为手写最小配置）。`CFBundleShortVersionString` / `CFBundleVersion` 取去掉 `v` 的版本号（如 `1.0.1`）。
- 每个架构单独一个 matrix job，同时构建、同时上传 `Fretloom-macos-<arch>.zip`。
- 使用 `codesign --force --deep --sign -` 做 **ad-hoc 签名**，只适合本机或可信分发；首次打开被 Gatekeeper 拦截时右键 → 打开，或 `xattr -dr com.apple.quarantine Fretloom.app`。
- 正式公开分发需要 Apple Developer ID Application 证书签名 + notarize + staple。可在 macOS job 中导入证书到临时 keychain，然后：

```bash
codesign --force --deep --options runtime --sign "Developer ID Application: YOUR NAME (TEAMID)" Fretloom.app
xcrun notarytool submit Fretloom-macos-arm64.zip --keychain-profile "AC_PROFILE" --wait
xcrun stapler staple Fretloom.app
```

- 未做 Universal 二进制（arm64 + x64 合并为一个 `.app`），而是分别发布两个 zip；Apple Silicon 用户下载 arm64，Intel 用户下载 x64。

### Android

- `Fretloom.Android`：`ApplicationId=app.fretloom.mobile`、`ApplicationTitle=Fretloom 弦迹`、`SupportedOSPlatformVersion=23`（Android 6.0）、`AndroidPackageFormat=apk`。
- 发布使用 `-p:AndroidKeyStore=false`：.NET Android 会用调试密钥签名，产出 `*-Signed.apk`，可直接侧载体验。**这不是商店签名**。
- 上架 Google Play 前，请创建自己的 keystore 并配置 CI secrets（不要提交到仓库）：

```bash
keytool -genkeypair -v -keystore fretloom-release.keystore -alias fretloom -keyalg RSA -keysize 2048 -validity 10000
```

然后在 `release.yml` 的 Android job 传入：

```yaml
env:
  ANDROID_KEYSTORE_BASE64: ${{ secrets.ANDROID_KEYSTORE_BASE64 }}
  ANDROID_KEYSTORE_PASSWORD: ${{ secrets.ANDROID_KEYSTORE_PASSWORD }}
  ANDROID_KEY_ALIAS: ${{ secrets.ANDROID_KEY_ALIAS }}
  ANDROID_KEY_PASSWORD: ${{ secrets.ANDROID_KEY_PASSWORD }}
```

```bash
echo "$ANDROID_KEYSTORE_BASE64" | base64 -d > fretloom.keystore
dotnet publish Fretloom.Android -c Release -f net10.0-android \
  -p:AndroidPackageFormat=aab \
  -p:AndroidKeyStore=true \
  -p:AndroidSigningKeyStore=fretloom.keystore \
  -p:AndroidSigningKeyAlias="$ANDROID_KEY_ALIAS" \
  -p:AndroidSigningKeyPass="$ANDROID_KEY_PASSWORD" \
  -p:AndroidSigningStorePass="$ANDROID_KEYSTORE_PASSWORD"
```

- 当前 APK 面向直接安装；未在 Google Play / 国内应用商店上架。

## 3. 产物与校验

Release 附件（共 5 个文件）：

```
Fretloom-windows-x64.zip
Fretloom-macos-arm64.zip
Fretloom-macos-x64.zip
Fretloom-android.apk
SHA256SUMS.txt
```

下载后校验：

```bash
shasum -a 256 -c SHA256SUMS.txt      # macOS
Get-FileHash * -Algorithm SHA256     # Windows PowerShell 手工比对
```

## 4. 版本号从哪来

- `release.yml` 的 `RELEASE_VERSION` 环境变量 = tag（如 `v1.0.1`）或手动输入的版本（注意不要叫 `VERSION`：会与 MSBuild 的 `$(VERSION)` 冲突导致 restore 失败）。
- macOS `Info.plist` 的 `CFBundleShortVersionString` / `CFBundleVersion` 取去掉 `v` 的版本号。
- 桌面 / Android 项目的版本目前固定 `1.0.1`；发新版本时同步修改：
  - `Fretloom/Fretloom.csproj`、`Fretloom.Desktop/Fretloom.Desktop.csproj` 的 `<Version>`
  - `Fretloom.Android/Fretloom.Android.csproj` 的 `<ApplicationDisplayVersion>` 与 `<ApplicationVersion>`（整数递增）
  - `Fretloom/Views/Pages/ProfilePage.cs` 的 `AppVersion`（「学习档案」页显示的版本）
  - 之后可按需把它们改为读取 `RELEASE_VERSION` 的 MSBuild 属性。

## 5. 故障排查

| 现象 | 原因 / 处理 |
| --- | --- |
| Android `XA0030: 不支持使用 JDK 版本 25...` | 使用 JDK 21（`JAVA_HOME` / `setup-java` 的 `java-version: '21'`）。 |
| `dotnet workload install android` 权限不足 | 使用 `sudo env "PATH=$PATH" dotnet workload install android`（工作流已内置回退）。 |
| Release job 报 unmatched files | 某个平台的产物文件名与预期不一致；下载 artifacts 后 `ls` 检查。工作流使用 `files: release-assets/*` 与 `fail_on_unmatched_files: true`。 |
| Windows 构建缺少 NAudio | 仅 `win*` RID 会引用 NAudio；不要从其它 RID 发布 Windows 目标。 |
| macOS 应用无法打开 | ad-hoc 签名触发 Gatekeeper：右键 → 打开，或 `xattr -dr com.apple.quarantine`。 |
| 本地 `dotnet test` 报 `Win32Exception (5) OpenProcess` | 本机 testhost 权限问题；把测试输出目录复制到临时目录后 `dotnet vstest Fretloom.Core.Tests.dll`，或依赖 CI。 |
| 想重新加回 Linux / iOS | 从 git 历史（`v1.0.0` 之前）恢复对应工程与 job；Linux 曾内嵌 Noto SC 字体与 SDL2，iOS 曾使用 net10.0-ios26.0 + 模拟器包。 |

## 6. 发布前检查清单

- [ ] `dotnet build Fretloom/Fretloom.csproj -c Release` 与 `dotnet build Fretloom.Desktop/Fretloom.Desktop.csproj -c Release` 零警告零错误
- [ ] `dotnet test Fretloom.Core.Tests -c Release` 全绿
- [ ] 版本号已同步（见第 4 节）
- [ ] `git status` 干净，未提交 `publish/`、`.tmp-*`、`bin/`、`obj/`
- [ ] 打 tag 并推送：`git tag v1.0.1 && git push origin v1.0.1`
- [ ] 观察 Actions：test + Windows + macOS arm64/x64 + Android → release 全部成功
- [ ] 打开 Release 页面核对 4 个产物附件与 `SHA256SUMS.txt`；下载 Windows zip 解压试运行
- [ ] 确认 GitHub Pages 落地页的「最新版本」按钮指向 `/releases/latest`

## 7. 已移除平台（v1.0.1 起）

- **Linux x64**：不再构建、不再发布；`Fretloom.Desktop` 中的 SDL2 音频后端、内嵌 Noto 字体（约 46 MB）、`InvariantGlobalization` 与无头冒烟测试均已移除。
- **iOS / iPadOS**：不再构建、不再发布；`Fretloom.iOS` 工程、iOS workload 安装、Xcode 版本固定与模拟器打包均已移除。
- 发布矩阵与 README / 落地页现在只描述 **Windows x64、macOS arm64 / x64、Android**；`Fretloom.Browser` 仍作为实验性工程保留，不在发布矩阵内。
