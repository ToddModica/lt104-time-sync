# LT104 彩屏键盘自动校时工具

这是一个面向 Windows 11 的轻量工具，用于把 Windows 当前本地日期和时间同步到狼途 LANGTU LT104 彩屏机械键盘的屏幕时钟。

程序每次只执行一次校时，完成后立即退出。它不打开官方驱动界面，不创建托盘图标，也不需要常驻后台进程。项目默认通过 Windows 任务计划程序在用户登录后自动运行。

## 适用范围

当前只验证了 **USB 有线连接的 LT104 彩屏版**，设备标识如下：

- VID：`0C45`
- PID：`8009`
- HID Usage Page：`0xFF13`
- HID Usage：`0x0001`
- Feature Report：65 字节

2.4G 接收器、蓝牙模式，以及其他狼途键盘型号没有经过验证。不要直接把本项目的报文用于其他设备。

## 工作方式

项目复用了 LT104 专用开源项目 [iiaiiappa/lt104-keyboard-linux](https://github.com/iiaiiappa/lt104-keyboard-linux) 中公开的校时协议，并使用 Windows 原生 `hid.dll` 访问 HID Feature Report。

程序不会修改以下内容：

- Windows 系统时间
- Windows NTP 或网络校时设置
- 官方驱动文件
- 键盘固件
- 键盘输入和灯效配置

## 准备环境

在 Windows 11 上准备：

- .NET 8 SDK
- USB 有线连接的 LT104 键盘
- 键盘已经被 Windows 正常识别

不需要安装 Python、hidapi、USBPcap 或其他常驻运行环境。

## 编译发布

在仓库根目录打开 PowerShell，执行：

```powershell
dotnet build .\src\Lt104TimeSync\Lt104TimeSync.csproj -c Release

dotnet publish .\src\Lt104TimeSync\Lt104TimeSync.csproj `
  -c Release `
  -r win-x64 `
  --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -o .\publish
```

发布后会生成 `publish\Lt104TimeSync.exe`。

## 手动检查设备

先运行只读检查：

```powershell
.\publish\Lt104TimeSync.exe inspect
```

正常情况下会看到类似结果：

```text
USAGE_PAGE 0xFF13 USAGE 0x0001 INPUT 65 OUTPUT 65 FEATURE 65
```

如果显示 `LT104 control interface not found.`，请检查键盘是否通过 USB 有线连接，并确认 Windows 已经识别设备。

## 试运行而不写入键盘

`dry-run` 只生成校时报文，不打开设备，也不会向键盘发送数据：

```powershell
.\publish\Lt104TimeSync.exe dry-run
```

## 手动执行一次校时

确认 `inspect` 能找到目标接口后执行：

```powershell
.\publish\Lt104TimeSync.exe sync
```

程序使用执行瞬间的 Windows 本地时间，完成一次校时后退出。日志位于 `%LOCALAPPDATA%\LT104-TimeSync\sync.log`。

日志中的 `TRANSPORT_ACK success` 表示 HID 控制接口完成了协议交互。请同时观察键盘彩屏，确认屏幕上显示的日期和时间已经更新。

## 设置登录后自动校时

先完成编译发布，然后用**管理员 PowerShell**在仓库根目录执行一次：

```powershell
.\install-task.ps1
```

安装脚本会创建名为 `LT104 TimeSync` 的计划任务，配置如下：

- 当前用户登录时触发
- 登录后随机延迟不超过 30 秒
- 隐藏运行
- 使用当前用户的普通权限
- 不使用“最高权限运行”
- 最长运行时间为 2 分钟
- 程序完成后自动退出
- 同名任务使用覆盖方式更新，不会重复创建

管理员权限只用于首次创建或修改计划任务。之后每次登录由任务按普通用户权限运行，不会因为校时程序本身弹出 UAC。

查看任务：

```powershell
Get-ScheduledTask -TaskName 'LT104 TimeSync'
Get-ScheduledTaskInfo -TaskName 'LT104 TimeSync'
```

立即测试任务：

```powershell
Start-ScheduledTask -TaskName 'LT104 TimeSync'
```

卸载任务：

```powershell
.\uninstall-task.ps1
```

## 命令说明

```text
Lt104TimeSync.exe inspect   只读枚举目标 HID 接口
Lt104TimeSync.exe dry-run   构造校时报文，不写入设备
Lt104TimeSync.exe sync      执行一次校时并退出
```

## 隐私说明

仓库不包含个人用户名、用户目录、设备实例路径、运行日志、编译后的 EXE 或本机配置文件。脚本会根据仓库所在目录动态定位程序，程序会在运行时使用 Windows 的本地应用数据目录保存日志。

项目中的审计报告只保留通用路径和公开设备信息。提交前已检查仓库文件列表和文本内容，没有发现本机用户标识或本地绝对路径。

## 协议与兼容性说明

本项目只对已经确认的 LT104 USB 有线接口执行校时。其他设备的 VID/PID 相同或相近，并不代表协议兼容。使用其他型号前必须重新确认 HID 接口和通信协议。

## 许可证

本项目采用 [MIT + No Capture License（MITNC-1.1）](LICENSE)。
