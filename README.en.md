# PulsePort · Serial Terminal

[简体中文](README.md) · **English**

PulsePort is a Windows serial terminal for embedded and IoT development. Inspect firmware boot logs, isolate warnings by color, send AT commands and check the bytes of a frame before transmission. The application has a Simplified Chinese interface with light and dark themes.

**v1.5** · C# / WPF · .NET Framework 4.8 · Windows 10 / 11 x64

![Dark theme with colored serial output, port settings at bottom left and the send editor at bottom right](docs/images/terminal.png)

> Screenshots use synthetic test data, including COM99 and the sensor readings.

## Build and run

On 64-bit Windows, install Windows PowerShell, .NET Framework 4.8 and .NET SDK 8 or later. Run these commands from the repository root.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
.\bin\PulsePort.exe
```

The script uses the SDK's Roslyn compiler and the local framework assemblies. It requires no third-party package restore. The compiled application only needs .NET Framework 4.8. For Visual Studio, install the .NET desktop development workload and .NET Framework 4.8 targeting pack, then open [PulsePort.csproj](src/PulsePort/PulsePort.csproj).

## First connection

1. Plug in a USB-to-serial adapter. Open the port list (串口) at the bottom left or click Refresh (刷新). PulsePort lists ports on startup and waits for you to connect. A manual refresh shows a dialog only if the list is empty.
2. Match the device's baud rate, data bits, stop bits and parity. For example, `115200 8N1` means 115200 baud, eight data bits, no parity and one stop bit. Press `F5` to open the port.
3. Choose the receive format and encoding in the top toolbar. Available encodings include UTF-8, GBK, GB18030, ASCII and Latin-1. The send editor has its own Text (文本) and HEX selector.
4. For an AT-compatible module, select the line ending specified by its manual, type `AT` in the editor and press `Ctrl+Enter`. Save frequently used commands in the command library (指令库).

DTR and RTS are manual controls. CTS, DSR and DCD are status indicators. An unexpected disconnect opens a centered dialog with the port, the local time of detection and the cause. Check the adapter, refresh the list and press `F5` to reconnect.

## Two debugging examples

### Find warnings in colored logs

Select Text (文本), enable Color (彩色) and open All colors (全部颜色). The menu lists the ANSI foreground colors present in the output and the number of lines containing each color. Select one or more colors to keep lines matching any selection. Enable Matching characters only (仅匹配字符) to isolate the colored fragments. Use `Ctrl+F` for literal or regular expression searches and `F3` to advance.

![Foreground color menu showing multiple selections and line counts](docs/images/color-menu.png)

### Check a HEX frame

Select HEX in the send editor, enter `010300000002` and click Group by byte (按字节分组). Select No line ending (无换行) and CRC16 Modbus. The preview should show eight bytes.

```text
01 03 00 00 00 02 C4 0B
```

PulsePort appends the final two bytes, `C4 0B`. Choose No checksum (无校验) if the input already includes them. Checksum bytes precede any line ending. Repeated transmission uses the payload captured when you start it. Press `Esc` to stop.

![Light theme showing the HEX editor with byte grouping and a CRC preview](docs/images/hex-editor-day.png)

## Capture and export

| Action | Data |
| --- | --- |
| Export (导出) TXT | Terminal text with the current view and filters applied, including direction and optional timestamps |
| Export (导出) BIN | Raw RX bytes from the buffer or paused snapshot, excluding TX and display annotations |
| Record (录制) | Incoming raw RX bytes written continuously to a file from the start of recording |
| Open log (打开日志) | Offline file viewer. Large files load the last 2 MiB. Files ending in `.bin` open in HEX mode. |

The history buffer holds up to 2 MiB or 16,384 blocks, whichever comes first. Reception continues while the display is paused, so older data can roll out of the buffer. Start recording before a long capture.

Preferences and commands are stored in plain text in `%LOCALAPPDATA%\PulsePort\config.json`. Keep passwords and keys out of the command library. Remove device identifiers and network credentials before sharing logs or screenshots.

## Keyboard shortcuts

| Keys | Action |
| --- | --- |
| `F5` | Open or close the serial port |
| `Ctrl+Enter` | Send from the editor |
| `Ctrl+F` · `F3` · `Shift+F3` | Search, next match, previous match |
| `Ctrl+Space` | Pause or resume the display |
| `Ctrl+L` | Clear terminal history while keeping the connection, counters and draft |
| `Ctrl+O` · `Ctrl+C` | Open a log, copy selected terminal text |
| `Esc` | Close the color menu, stop repeated transmission or exit search, depending on context |

## Development and testing

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Test
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -WindowTest
```

`-Test` runs the standard suite. `-WindowTest` runs the full suite on an interactive Windows desktop, adding checks for layout, the color menu, port list updates and dialog placement. Tests use synthetic input and write screenshots and temporary files to `bin\`. Verify physical I/O, unplugging and reconnecting, and long captures with your target hardware.

| Path | Purpose |
| --- | --- |
| [src/PulsePort](src/PulsePort) | WPF application, themes and project file |
| [Terminal.cs](src/PulsePort/Terminal.cs) · [ColorFilter.cs](src/PulsePort/ColorFilter.cs) | Streaming decoding, ANSI rendering, search and filtering |
| [Protocol.cs](src/PulsePort/Protocol.cs) · [Session.cs](src/PulsePort/Session.cs) | Serial I/O, checksums, sessions and file operations |
| [tests/Tests.cs](tests/Tests.cs) | Automated assertions and screenshots |
| [scripts/icon.ps1](scripts/icon.ps1) | Regenerate the included application icon |

## License

PulsePort is licensed under the [MIT License](LICENSE).
