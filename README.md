# PulsePort · 串口调试助手

**简体中文** · [English](README.en.md)

PulsePort 是面向嵌入式和物联网开发的 Windows 串口终端。用它查看固件启动日志、按颜色筛选告警、发送 AT 指令，或在发出二进制帧前核对每个字节。界面使用简体中文，支持日间和夜间模式。

**v1.5** · C# / WPF · .NET Framework 4.8 · Windows 10 / 11 x64

![夜间模式下的彩色串口日志、左下角串口配置和右侧发送区](docs/images/terminal.png)

> 本页截图来自自动化测试。COM99 和传感器日志均为测试数据。

## 从源码运行

准备 64 位 Windows、Windows PowerShell、.NET Framework 4.8 和 .NET SDK 8 或更新版本。在仓库根目录执行以下命令。

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
.\bin\PulsePort.exe
```

脚本使用本机 SDK 的 Roslyn 编译器和系统框架程序集，无需下载第三方包。运行编译好的程序只需 .NET Framework 4.8。使用 Visual Studio 开发时，请安装 .NET 桌面开发工作负载和 .NET Framework 4.8 目标包，再打开 [PulsePort.csproj](src/PulsePort/PulsePort.csproj)。

## 第一次连接

1. 插入 USB 转串口适配器。在左下角展开「串口」或点击「刷新」。程序启动时只枚举端口，手动刷新时仅在没有可用端口的情况下弹窗。
2. 按设备手册设置波特率、数据位、停止位和校验位。例如 `115200 8N1` 表示 115200 波特、8 个数据位、无校验、1 个停止位。按 `F5` 打开串口。
3. 在上方选择接收模式和编码。支持 UTF-8、GBK、GB18030、ASCII 和 Latin-1。下方发送区的文本和 HEX 模式独立切换。
4. 对支持 AT 指令的模组，可按手册选择行尾，在发送区输入 `AT`，按 `Ctrl+Enter` 发送。常用指令可保存到「指令库」。

DTR、RTS 可手动控制，CTS、DSR、DCD 显示信号状态。异常断开时，居中弹窗会显示端口、本机检测时间和原因。检查设备后，刷新列表并按 `F5` 重新连接。

## 两个调试示例

### 找出彩色日志中的告警

选择「文本」，勾选「彩色」，再打开「全部颜色」。菜单按终端实际出现的 ANSI 前景色列出颜色和行数，支持多选。选中任意一种颜色即可匹配整行。勾选「仅匹配字符」可单独查看着色片段。再用 `Ctrl+F` 搜索关键词或正则表达式，按 `F3` 跳到下一处。

![可多选的文字颜色和对应行数](docs/images/color-menu.png)

### 核对 HEX 帧

在发送区选「HEX」，输入 `010300000002`，点击「按字节分组」。选择「无换行」和「CRC16 Modbus」后，预览应显示下列 8 个字节。

```text
01 03 00 00 00 02 C4 0B
```

最后两个字节 `C4 0B` 由程序追加。若输入已经包含校验字节，请选「无校验」。程序先追加校验，再追加行尾。循环发送使用启动时的内容，按 `Esc` 停止。

![日间模式下的 HEX 输入、分组及 CRC 预览](docs/images/hex-editor-day.png)

## 采集与导出

| 操作 | 保存的内容 |
| --- | --- |
| 导出 TXT | 当前显示模式和筛选条件下的终端文本，含方向及可选时间戳 |
| 导出 BIN | 当前缓存或暂停快照中的原始 RX 字节，排除 TX 和界面标记 |
| 录制 | 从开始录制起持续将新收到的原始 RX 字节写入文件 |
| 打开日志 | 离线载入文件，超过 2 MiB 时只读取末尾 2 MiB，`.bin` 默认用 HEX 显示 |

终端缓存上限为 2 MiB 或 16,384 个数据块，先到达的限制生效。暂停显示期间后台继续接收，较早的数据可能被淘汰。长时间采集请提前开启录制。

偏好和指令以明文保存在 `%LOCALAPPDATA%\PulsePort\config.json`。请勿把密码或密钥存入指令库。分享日志和截图前请移除设备标识、网络凭据等敏感信息。

## 快捷键

| 按键 | 操作 |
| --- | --- |
| `F5` | 打开或关闭串口 |
| `Ctrl+Enter` | 在发送区发送 |
| `Ctrl+F` · `F3` · `Shift+F3` | 搜索、下一处、上一处 |
| `Ctrl+Space` | 暂停或恢复显示 |
| `Ctrl+L` | 清空终端，保留连接、收发计数和发送区内容 |
| `Ctrl+O` · `Ctrl+C` | 打开日志、复制选中的终端文本 |
| `Esc` | 关闭颜色菜单、停止循环发送或退出搜索，取决于当前状态 |

## 开发与测试

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Test
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -WindowTest
```

`-Test` 运行常规测试。`-WindowTest` 在交互式 Windows 桌面中运行全部测试，额外覆盖窗口布局、颜色菜单、串口列表更新及弹窗居中。测试使用合成数据，截图和临时文件写入 `bin\`。实际收发、拔插重连与长时间录制仍需用目标硬件验证。

| 路径 | 用途 |
| --- | --- |
| [src/PulsePort](src/PulsePort) | WPF 应用、主题和项目文件 |
| [Terminal.cs](src/PulsePort/Terminal.cs) · [ColorFilter.cs](src/PulsePort/ColorFilter.cs) | 流式解码、ANSI 渲染、搜索和筛选 |
| [Protocol.cs](src/PulsePort/Protocol.cs) · [Session.cs](src/PulsePort/Session.cs) | 串口读写、发送校验、会话和文件操作 |
| [tests/Tests.cs](tests/Tests.cs) | 自动化断言和界面截图 |
| [scripts/icon.ps1](scripts/icon.ps1) | 重新生成已随源码提供的应用图标 |

## 开源协议

PulsePort 采用 [MIT 许可证](LICENSE)。
