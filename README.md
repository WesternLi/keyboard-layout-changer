# 键盘布局自动切换

一个 Windows 托盘小工具：

- 只使用笔记本内置键盘时，自动切换到**日式键盘布局**。
- 连接外接键盘（USB / 蓝牙）时，自动切换到**美式 QWERTY**。
- 自动切换时显示托盘通知。
- 关闭或最小化窗口后继续在托盘后台运行。
- 可选开机自动启动。

## 运行要求

- Windows 10 / Windows 11（64 位）
- .NET Framework 4.8（Windows 10 1903 之后和 Windows 11 默认自带）
- Windows 中已安装以下输入布局：
  - 日式键盘：`00000411`
  - 美式键盘：`00000409`

如果提示日式键盘布局不可用，请打开 **设置 → 时间和语言 → 语言和区域**，添加「日本語」语言及日式键盘，然后重试。

## 使用

直接运行 `dist\KeyboardLayoutChanger.exe`。程序会：

1. 在托盘显示一个 JP / US 图标。
2. 检测当前连接的键盘并自动切换布局。
3. 双击托盘图标打开状态窗口。

> 从网络共享直接运行 EXE 时，Windows 可能弹出「安全警告」。建议把 `KeyboardLayoutChanger.exe` 复制到本地固定目录（例如 `C:\Tools\KeyboardLayoutChanger\`）后再运行，尤其是需要开机自动启动时。

主窗口关闭或最小化时只会隐藏到托盘，不会退出。要彻底退出，请右键托盘图标并选择「退出」。

右键托盘图标可以：

- 手动切换日式 / 美式布局
- 启用或暂停自动切换
- 开关切换通知
- 设置开机自动启动

## 检测规则

程序通过 Windows SetupAPI 枚举「键盘」设备类，并按设备总线判断内置/外接：

- `ACPI\...` 开头的设备视为**内置键盘**（PS/2、I2C 或 ACPI HID）。
- `HID\...` 设备会检查其父设备：父级为 ACPI 时视为内置，父级为 USB / 蓝牙时视为外接。
- `USB\...`、`BTHENUM\...`、`BTHLE\...` 开头的设备视为**外接键盘**。
- `ROOT\...`、`SWD\...`、VHF 虚拟键盘等视为虚拟设备并忽略。
- Surface / Type Cover 等通过 USB 总线连接的内置式键盘会被当作外接键盘。

只要检测到任意外接键盘，就使用美式布局；否则如果检测到内置键盘，就使用日式布局；两者都没有时不会自动切换。

设备变化通过 `WM_DEVICECHANGE` 监听，并有 3 秒一次的轮询作为兜底，通常插拔后 1 秒内完成切换。

### 已知限制

- Windows 默认允许「每个应用窗口使用不同的输入法」。本工具会设置系统默认布局，并向当前前台窗口发送切换请求；已经打开的其他应用窗口会保持它们自己的布局。如需完全统一，可在 Windows 设置中关闭「允许我为每个应用窗口使用不同的输入法」。
- 以管理员身份运行的应用可能忽略来自普通权限程序的布局切换请求。
- 蓝牙键盘在系统里仍显示为「已连接」但实际断开时，可能无法立即检测到。
- 通知使用 Windows 托盘气泡。若系统关闭了通知或开启了专注助手，通知可能不会显示。
- 日式布局和日式输入法（IME）是两件事。本工具只切换键盘布局，不负责切换 IME 的平假名/英数模式。

## 诊断

遇到检测或切换问题，可以运行：

```powershell
.\KeyboardLayoutChanger.exe --diagnose
```

诊断报告会写入 `%TEMP%\KeyboardLayoutChanger-diagnostics.txt`，其中包含：

- 系统默认布局和日式/美式布局是否可用
- 识别到的所有键盘设备、父设备和分类
- 当前目标布局

日志文件位于：

```
%LOCALAPPDATA%\KeyboardLayoutChanger\app.log
```

## 构建

需要安装 .NET SDK（本机为 .NET 9）。项目目标框架是 .NET Framework 4.8，以便生成无需额外安装运行时的单文件 EXE。

```powershell
dotnet build KeyboardLayoutChanger.csproj -c Release
```

或生成可直接分发的版本：

```powershell
.\build.ps1
```

也可以使用 `build.cmd`。输出：

```
dist\KeyboardLayoutChanger.exe
```

## 项目结构

```
KeyboardLayoutChanger.csproj   项目文件（net48 / WinForms）
app.manifest                   DPI 与权限清单
src/                           源代码
  Core/                        设备检测、布局切换、设置、自动切换逻辑
  Interop/                     Win32 / SetupAPI P/Invoke
  UI/MainForm.cs               主窗口
  TrayApplicationContext.cs    托盘图标、菜单、通知
  Program.cs                   入口与单实例
  Diagnostics.cs               --diagnose 诊断模式
assets/                        应用与托盘图标
tools/generate-icons.ps1       图标生成脚本
build.cmd                      构建并复制到 dist（CMD）
build.ps1                      构建并复制到 dist（PowerShell）
```

## 卸载

1. 右键托盘图标退出程序。
2. 取消勾选「开机时自动启动」。
3. 删除 `KeyboardLayoutChanger.exe`。
4. 如需要，删除 `%LOCALAPPDATA%\KeyboardLayoutChanger` 和注册表项 `HKCU\Software\KeyboardLayoutChanger`。
