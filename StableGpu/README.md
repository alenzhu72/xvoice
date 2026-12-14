# Windows GPU v1.3.1 (.NET 8)

实时 RVC 本地变声，使用 DirectML。支持音高、音量、导入音色、RMVPE 和 35% 检索混合。完整安装包在 GitHub Release，包含运行时、模型和安装入口；源码不含大模型及第三方虚拟音频驱动。

## 安装

完整解压 `XVoice-Windows-GPU-NET8-v1.3.1.zip`，运行 `Install.cmd`，完成 GPU 测速后安装。要求 NVIDIA 独显至少 4GB。测试时戴耳机，输入明确选择真实麦克风（例如 Mic In），不要选择 Virtual In、CABLE Output、默认设备或立体声混音。

免费版提供 guanguanV1、kikiV1，每日 UTC+8 限免 15 分钟。付费后台尚未接入；接口和本地额度限制详见 [COMMERCIAL-API.md](COMMERCIAL-API.md)，不是防破解或服务端计费方案。

## v1.3.1 修正与验证

针对第一句后重复输出，增加真实麦克风优先、已知回送输入拦截、静音清空历史和重复音频诊断。输入持续变化但模型返回相同非静音块时停止播放。尚未复现用户现场的声卡或 OBS 监听链路，不能确认唯一根因；不要将本版描述成已验证解决所有回送问题。

回归测试通过：变化输入产生变化输出；约 780ms 静音后旧语音和交叠被清空；恢复发声后正常输出；排除静音误报。出错后复制诊断日志，包括设备名称、输入/输出峰值、重复块和停止原因。

OBS 接入见 [OBS-v1.3.md](OBS-v1.3.md)。虚拟麦克风使用用户另行安装的 VB-CABLE：软件输出 CABLE Input，OBS 采集 CABLE Output。OBS 监听关闭或输出真实耳机，不能送回同一虚拟线。

## 构建

Windows + .NET 8 或较新 SDK：

```powershell
dotnet publish StableGpu/VoiceChange.Reference.csproj -c Release -r win-x64 --self-contained true -o bin/windows-gpu-v1.3.1
```

在输出目录建立 models，并从完整安装包复制匹配的 260ms 模型：contentvec-fp32.onnx、contentvec.onnx（CPU编码器备用）、rmvpe.onnx、mel.bin，以及各音色的同名 .onnx + .ivf。不要混用早期 130/160ms ONNX。

训练导出的 .pth/.index 需先用导入功能转换；转换需开发机的 RVC Python 环境及导出依赖，运行转换后的音色只需本包 .NET 与原生推理库。

## 回归测试

```powershell
dotnet run --project StableGpu/Tests/Check.csproj -c Release -- --repeat-regression C:/XVoice/models
```

需要 Windows 和兼容 GPU、上述 models。测试使用合成音，不采集用户麦克风。
