# 发布与签名指南

> 目标：一次 tag，GitHub Actions 同时构建 Windows、Linux、macOS（arm64 + x64）、Android、iOS，并把全部产物放进**同一个 GitHub Release**。

## 1. 发布流程总览

```
git tag v1.0.1
git push origin v1.0.1
        │
        ▼
release.yml
  ┌─ test    (ubuntu)        238 个核心测试
  ├─ windows (windows-latest) → Fretloom-windows-x64.zip
  ├─ linux   (ubuntu-latest)  → Fretloom-linux-x64.tar.gz
  ├─ macos   (macos-15 × 2)   → Fretloom-macos-arm64.zip / Fretloom-macos-x64.zip
  ├─ android (ubuntu-latest)  → Fretloom-android.apk
  └─ ios     (macos-26)       → Fretloom-ios-simulator-arm64.zip
          （上面 7 个 job 同时在跑，互不等待）
                  │
                  ▼
  release (ubuntu) needs: [test, windows, linux, macos, android, ios]
      下载全部 artifact → SHA256SUMS.txt → softprops/action-gh-release 创建 Release
```

- **测试与构建并发**：5 个平台 job 不再 `needs: test`，而是和测试同一时刻启动；只有 `release` job 同时需要 `test` 与全部平台成功，因此不会出现测试挂了还发版、或只发布了一半的版本。
- **macOS 拆成并行 matrix**：`arm64` 与 `x64` 各自一个 job（`matrix.arch`），不再在同一个 job 里串行循环；两个 job 都失败也不互相中断（`fail-fast: false`）。
- 也可以手动触发：Actions → **Release all platforms** → Run workflow，填写 `version`（例如 `v1.0.1`）。手动触发同样会创建 / 更新对应 tag 的 Release（`target_commitish` 为当前提交）。
- 每个 job 都上传 workflow artifact；即使只想下载某一平台，也可以在 Actions 运行的 Artifacts 区域单独下载。
- 每个 job 都有 `timeout-minutes`，卡死会明确失败而不是拖到 6 小时默认超时。

### 速度优化（2026-12）

发布矩阵里唯一的长尾是 iOS 的 **IL stripping（ILLink）**：`Build simulator app` 大约 7 分 36 秒，其中 6 分 55 秒花在 `IL stripping assemblies`；其他平台每个只要 1–2.5 分钟。针对性的处理：

- **iOS 模拟器包跳过 IL 裁剪**：构建命令加 `-p:MtouchLink=None`（SDK 的 `Xamarin.Shared.Sdk.Trimming.props` 会把它映射为 `TrimMode=copy`，见 `Microsoft.iOS.Sdk.net10.0_26.0`）。模拟器包只是开发预览、且本来就未签名，跳过裁剪可把 iOS job 从约 8 分钟压到约 1–2 分钟；代价是 zip 变大（未裁剪的 BCL）。
- **平台与测试并发**（上面）：不再串行等待 `test`。
- **macOS 双架构并行**（上面）。
- **上传不二次压缩**：5 个平台的上传步骤都设 `compression-level: 0`（zip / tar.gz / apk 本身已压缩，避免 `upload-artifact` 再压一遍浪费 CPU）。
- **CI 自动取消过期运行**：`ci.yml` 与 `pages.yml` 加 `concurrency` + `cancel-in-progress: true`，连续 push 时旧的运行自动让路；release 用 `cancel-in-progress: false`，避免把正在发布的版本打断。
- **去掉重复构建**：CI 的 Linux job 删掉单独的 `Build UI` 步骤（随后的 `dotnet publish` 已包含它）。

改动前（v1.0.1 首次运行）：`Core tests` 约 0.5 分钟，Windows 1.1 分钟，macOS 1.1 分钟，Linux 1.1 分钟，Android 2.4 分钟，**iOS 约 8.3 分钟**，Release 1 分钟 → 总计约 10 分钟。
改动后见 Actions 中 **Release all platforms** 的运行摘要（预期总时长约 3–4 分钟，由最慢的平台或 release job 决定）。

### 本地模拟发布（不经过 GitHub）

```powershell
# Windows
dotnet publish Fretloom.Desktop -c Release -r win-x64 --self-contained true -p:DebugType=none -o publish/win-x64
Compress-Archive -Path publish/win-x64/* -DestinationPath Fretloom-windows-x64.zip
```

```bash
# Linux
dotnet publish Fretloom.Desktop -c Release -r linux-x64 --self-contained true -p:DebugType=none -o publish/linux-x64
tar -C publish/linux-x64 -czf Fretloom-linux-x64.tar.gz .

# Android（需要 JDK 21 与 Android SDK）
dotnet workload install android
dotnet publish Fretloom.Android -c Release -f net10.0-android -p:AndroidPackageFormat=apk -p:AndroidKeyStore=false
```

> **JDK 版本**：.NET Android 构建要求 JDK 21。JDK 25 会报 `XA0030: 不支持使用 JDK 版本 25.0.4.1 生成`。CI 使用 `actions/setup-java@v4` 的 Temurin 21；本地请把 `JAVA_HOME` 指向 JDK 21，并设置 `ANDROID_HOME` / `ANDROID_SDK_ROOT`。

## 2. 各平台说明

### Windows x64

- `dotnet publish ... -r win-x64 --self-contained true`，包含 .NET 运行时，无需用户安装 .NET。
- 已检查发布物中的 `coreclr.dll` / `hostfxr.dll` / `hostpolicy.dll` / `libSkiaSharp.dll` / `NAudio.*` 不引用 `VCRUNTIME*` / `MSVCP*`，因此不依赖 VC++ 可再发行包。
- NAudio 仅在 `win*` RID 或 Windows 本机构建时引用（`FretloomUseWindowsAudio`）；Linux/macOS 发布物不含 NAudio。
- 未购买代码签名证书：SmartScreen 可能提示未知发布者。正式分发可购买 EV / OV 证书后用 `signtool` 签名 `Fretloom.Desktop.exe` 及 DLL，再打包。
- 若未来需要安装包，可在发布流程中用 Inno Setup / MSIX 包装 zip；当前选择便携 zip，避免安装权限与卸载残留。

### Linux x64

- 自包含发布，`tar.gz` 内含 `Fretloom.Desktop`、.NET 运行时与 `Fretloom.desktop` 启动器；**用户无需安装 .NET、字体、ffmpeg 或 ICU**。
- **中文字体内嵌**：`Fretloom.Desktop/Assets/Fonts/` 下的 Noto Sans SC / Noto Serif SC（SIL OFL，共约 46 MB）以 `AvaloniaResource` 编入程序集；`Theme.cs` 在 Linux 上把 `AppTheme.Sans` / `Display` 指向 `avares://` 字体，`Program.cs` 同时设置 `FontManagerOptions` 的默认字体与回退。Linux 上 `FitLineHeight` 会把行高保底到 1.45 em（Noto 的 ascender + descender 约 1.45 em），避免大标题被裁切。Windows / macOS 仍用系统字体与原始行高。
- **音频内嵌 SDL2**：`Fretloom.Desktop/Native/linux-x64/libSDL2-2.0.so.0`（1.1 MB，由 Ubuntu 20.04 + GCC 9 从 SDL 2.0.10 源码以 `--disable-video ... --enable-alsa-shared --enable-pulseaudio-shared` 构建，只需 glibc 2.29）会被复制到发布目录；`Sdl2AudioBackend` 用 P/Invoke 直接播放合成 PCM。SDL 在运行时动态加载 ALSA / PulseAudio，并带 disk / dummy 驱动；打不开声卡时自动退回 `ProcessAudioBackend`（`afplay` / `ffplay` / `mpv` / `paplay` / `aplay`），仍不行就静音计时。用户不需要安装任何播放器。重建方式：`SDL2_OUT=.tmp-sdl-out bash scripts/build-linux-sdl2.sh`（Docker + Ubuntu 20.04；需联网 apt 源）。
- **不依赖 ICU**：Linux RID 设置 `<InvariantGlobalization>true</InvariantGlobalization>`；`Draw.Culture` 在取不到 `zh-CN` 时回退 `InvariantCulture`。
- **图形库仍是系统前提**：只依赖桌面发行版自带的 X11/XWayland 与 fontconfig 基础库；发布包不包含 display server。已在一个没有中文字体、没有 ffmpeg/ffplay、没有音频播放器的 Ubuntu 24.04 容器里（Xvfb 无头启动，仅补装图形库与 fontconfig）实测启动并渲染中文，截图见 `docs/shots/linux.png`。
- 未打包 AppImage / Flatpak / Snap；需要时可在现有二进制外套 AppImage 工具。

### macOS（arm64 + x64）

- 两个 RID 分别发布：`osx-arm64` 与 `osx-x64`，各自打包为 `Fretloom.app`（`Contents/MacOS` 放发布物，`Contents/Info.plist` 为手写最小配置）。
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

### iOS / iPadOS

- 目标 `net10.0-ios26.0`（iOS 26.0 SDK 包），最低 iOS 13.0，`CFBundleIdentifier=app.fretloom.mobile`，显示名 `Fretloom 弦迹`，支持 iPhone 与 iPad 全方向。
- 发布流程在 **macos-26** runner（Xcode 26）上构建：该 runner 上的默认 .NET SDK 是 11，且 `dotnet workload install ios` 默认会装要求 Xcode 27 的 iOS 27 工作负载。因此 iOS job 会在工作区写入临时 `global.json` 把 SDK 固定到 `10.0.405`，并显式 `-f net10.0-ios26.0` 选择随 .NET 10 工作负载安装的 iOS 26.0 SDK 包（`Microsoft.iOS.Sdk.net10.0_26.0`，推荐 Xcode 26.0）。runner 的默认 Xcode 是 26.6；同主版本、较新的 Xcode 向下兼容，因此构建时传 `-p:ValidateXcodeVersion=false` 跳过「必须精确 26.0」的 E0191 检查。本地若装的是 Xcode 26.0 则无需该参数。
- 发布流程只构建 **模拟器包**：`RuntimeIdentifier=iossimulator-arm64`、`EnableCodeSigning=false`，把 `.app` 打成 `Fretloom-ios-simulator-arm64.zip`。可在 Apple Silicon Mac 上用 Xcode 的 Simulator 安装运行：

```bash
unzip Fretloom-ios-simulator-arm64.zip
xcrun simctl boot "iPhone 15"   # 或任意已安装模拟器
open -a Simulator
xcrun simctl install booted Fretloom.app
xcrun simctl launch booted app.fretloom.mobile
```

- 未签名真机包不会自动发布（苹果不允许未签名安装，且真机构建耗时很长）。**真机 / TestFlight / App Store 需要 Apple Developer 账号**（$99/年）。在 macOS runner 上配置证书与 provisioning profile 后，把 `ios` job 改为签名构建（示例）：

```bash
# secrets: IOS_CERT_P12_BASE64, IOS_CERT_PASSWORD, IOS_PROVISION_BASE64, IOS_TEAM_ID
security create-keychain -p "$KEYCHAIN_PASSWORD" build.keychain
security import cert.p12 -k build.keychain -P "$IOS_CERT_PASSWORD" -T /usr/bin/codesign
security set-key-partition-list -S apple-tool:,apple: -s -k "$KEYCHAIN_PASSWORD" build.keychain
mkdir -p ~/Library/MobileDevice/Provisioning\ Profiles
echo "$IOS_PROVISION_BASE64" | base64 -d > ~/Library/MobileDevice/Provisioning\ Profiles/fretloom.mobileprovision

dotnet publish Fretloom.iOS -c Release -f net10.0-ios26.0 \
  -p:RuntimeIdentifier=ios-arm64 \
  -p:EnableCodeSigning=true \
  -p:CodesignKey="Apple Distribution: YOUR NAME (TEAMID)" \
  -p:CodesignProvision="Fretloom AppStore" \
  -p:CodesignKeychain=build.keychain \
  -p:ArchiveOnBuild=true
```

  随后用 Xcode Organizer 或 `xcrun altool` / `xcrun notarytool` 上传到 App Store Connect。`ITSAppUsesNonExemptEncryption=false` 已写入 `Info.plist`（本应用不使用非豁免加密）。

> 公共仓库不包含任何 Apple 证书，也不会伪造签名；自动发布提供的是**可运行、可验证的模拟器构建**，真机 IPA 属于需要开发者账号的后续步骤。

## 3. 产物与校验

Release 附件：

```
Fretloom-windows-x64.zip
Fretloom-linux-x64.tar.gz
Fretloom-macos-arm64.zip
Fretloom-macos-x64.zip
Fretloom-android.apk
Fretloom-ios-simulator-arm64.zip
SHA256SUMS.txt
```

下载后校验：

```bash
sha256sum -c SHA256SUMS.txt          # Linux
shasum -a 256 -c SHA256SUMS.txt      # macOS
Get-FileHash * -Algorithm SHA256     # Windows PowerShell 手工比对
```

## 4. 版本号从哪来

- `release.yml` 的 `RELEASE_VERSION` 环境变量 = tag（如 `v1.0.1`）或手动输入的版本（注意不要叫 `VERSION`：会与 MSBuild 的 `$(VERSION)` 冲突导致 restore 失败）。
- macOS `Info.plist` 的 `CFBundleShortVersionString` / `CFBundleVersion` 取去掉 `v` 的版本号。
- 桌面/Android/iOS 项目的 `<Version>` 目前固定 `1.0.1`；发新版本时同步修改：
  - `Fretloom/Fretloom.csproj`、`Fretloom.Desktop/Fretloom.Desktop.csproj` 的 `<Version>`
  - `Fretloom.Android/Fretloom.Android.csproj` 的 `<ApplicationDisplayVersion>` 与 `<ApplicationVersion>`（整数递增）
  - `Fretloom.iOS/Info.plist` 的 `CFBundleShortVersionString` / `CFBundleVersion`
  - 之后可按需把它们改为读取 `VERSION` 的 MSBuild 属性。

## 5. 故障排查

| 现象 | 原因 / 处理 |
| --- | --- |
| Android `XA0030: 不支持使用 JDK 版本 25...` | 使用 JDK 21（`JAVA_HOME` / `setup-java` 的 `java-version: '21'`）。 |
| `dotnet workload install android` 权限不足 | 使用 `sudo env "PATH=$PATH" dotnet workload install android`（工作流已内置回退）。 |
| iOS 模拟器 `.app` 找不到 | 检查 `find Fretloom.iOS/bin/Release -name '*.app'` 的实际输出；工作流在失败时会打印目录树。 |
| Release job 报 unmatched files | 某个平台的产物文件名与预期不一致；下载 artifacts 后 `ls` 检查。工作流使用 `files: release-assets/*` 与 `fail_on_unmatched_files: true`。 |
| Windows 构建缺少 NAudio | 仅 `win*` RID 会引用 NAudio；不要从 Linux RID 发布 Windows 目标。 |
| Linux 发布物出现 NAudio | 说明 `FretloomUseWindowsAudio` 判断异常；检查 `RuntimeIdentifier` 是否以 `win` 开头。 |
| macOS 应用无法打开 | ad-hoc 签名触发 Gatekeeper：右键 → 打开，或 `xattr -dr com.apple.quarantine`。 |
| 本地 `dotnet test` 报 `Win32Exception (5) OpenProcess` | 本机 testhost 权限问题；把测试输出目录复制到临时目录后 `dotnet vstest Fretloom.Core.Tests.dll`，或依赖 CI。 |

## 6. 发布前检查清单

- [ ] `dotnet build Fretloom/Fretloom.csproj -c Release` 与 `dotnet build Fretloom.Desktop/Fretloom.Desktop.csproj -c Release` 零警告零错误
- [ ] `dotnet test Fretloom.Core.Tests -c Release` 全绿
- [ ] 版本号已同步（见第 4 节）
- [ ] `git status` 干净，未提交 `publish/`、`.tmp-*`、`bin/`、`obj/`
- [ ] 打 tag 并推送：`git tag v1.0.1 && git push origin v1.0.1`
- [ ] 观察 Actions：test → 五个平台 → release 全部成功
- [ ] 打开 Release 页面核对附件与 `SHA256SUMS.txt`；下载 Windows zip 解压试运行
- [ ] 确认 GitHub Pages 落地页的「最新版本」按钮指向 `/releases/latest`
