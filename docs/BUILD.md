# 构建轻按

在 Windows x64 上安装 .NET 8 SDK。本版使用 SDK 8.0.204。以下命令从仓库根目录运行，首次构建需要联网还原 NuGet 包。

如果只需要源码，可以在克隆前设置 `$env:GIT_LFS_SKIP_SMUDGE = '1'`，跳过已打包的两个 ZIP。源码构建不依赖这两个文件。

## 轻量版

```powershell
dotnet publish ClickTalk -c Release -p:Lite=true -o lite
& .\lite\ClickTalkLite.exe --test "$PWD\test.txt" | Out-Null
Get-Content .\test.txt
```

这个版本不需要模型。自检会确认发布结果里没有模型和识别引擎。

## 完整版

```powershell
.\Build.ps1
```

脚本从 [csukuangfj 发布的 SenseVoiceSmall 量化模型](https://huggingface.co/csukuangfj/sherpa-onnx-sense-voice-zh-en-ja-ko-yue-2024-07-17) 下载 model.int8.onnx、tokens.txt 和测试音频 zh.wav，验证 SHA-256，再生成 `release\ClickTalk.exe` 并运行自检。离线构建需提前把这三个文件放进 model 目录，并备好 NuGet 缓存。

`ClickTalk/assets/sherpa-onnx.dll` 来自 NuGet 包 org.k2fsa.sherpa.onnx 2.0.4 的 lib/net8.0 目录。原生组件通过同版本 win-x64 包引入。请保留 assets 和 legal 目录。完整版发布包附带 [模型许可](FunASR-MODEL_LICENSE.txt)。

## 自检与数据

- `--test 结果文件路径` 检查蓝牙数据解码、按键与设置。完整版还会切换模式并转写内置测试音频。
- `--preview 输出目录` 生成设置界面预览图。
- `--probe 结果文件路径` 检查本机蓝牙和已配对的遥控器。请勿公开包含个人设备信息的诊断文件。
- 设置保存在 `%LocalAppData%\ClickTalk`。两个版本共用设置，同一时间运行一个版本。
- 按住遥控器语音键期间，软件会短暂过滤 F5 以防误刷新。此时实体键盘的 F5 也可能受到影响。

下载后可在 ZIP 所在目录运行 `Get-FileHash *.zip -Algorithm SHA256`，与 [SHA256SUMS.txt](../SHA256SUMS.txt) 对照。
