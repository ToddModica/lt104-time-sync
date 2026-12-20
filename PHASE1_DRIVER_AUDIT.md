# LT104 彩屏版键盘自动校时项目：Phase 1 官方驱动审计

审计日期：2026-12-20  
目标设备：狼途 LANGTU LT104 彩屏版  
系统：Windows 11  
官方驱动目录：`官方驱动安装目录`

## 1. 结论

**结论等级：C**

官方驱动目录中未发现可直接配置的自动校时启动项、Windows 服务、计划任务或独立的命令行校时辅助程序。当前可复用的证据来自一个明确针对 LT104、VID/PID 为 `0C45:8009` 的开源项目。该项目给出了与官方驱动校时一致的 HID Feature Report 过程。

因此，项目采用最小化的 Windows 原生 C# 单文件程序，通过 `hid.dll` 访问已经确认的 LT104 控制接口。程序只运行一次并退出，由 Windows 计划任务在用户登录后延迟执行。

尚未把“传输层收到 ACK”视为屏幕更新的充分证明。第一次真实同步后仍需要人工观察键盘屏幕是否显示当前时间。

## 2. 官方驱动文件与结构

| 文件 | 作用判断 | 证据 |
|---|---|---|
| `DeviceDriver.exe` | 官方主程序 | PE 文件版本 `1.0.1.2` |
| `DisableWinKey.exe` | Win 键禁用辅助程序 | 文件名和 PE 元数据 |
| `device.xml` | 设备配置 | 明确写有 `product_name="LT104" vid="0C45" pid="8009"` |
| `KeyboardLayout.xml` | 键盘按键布局 | 内容为键位和布局数据 |
| `language\*.lan` | 多语言资源 | 文件扩展名和目录结构 |
| `skins\...`、`font\...`、`led\0.gif` | 界面、字体和灯效资源 | 目录结构 |
| `mfc140u.dll`、`msvcp140.dll`、`vcruntime140.dll`、`mui.dll` | 程序运行库或系统组件 | 文件名及目录位置 |
| `unins000.exe`、`unins000.dat` | 卸载程序 | PE 产品名为 `LT104 Driver V1.0` |

没有发现独立的 `clock`、`time`、`sync` 命令行程序，也没有发现日志目录或明显的配置文件表明校时可在启动时自动执行。

本次检查只读文件属性、目录内容和文本配置，没有修改官方驱动目录。

## 3. 开机自动校时机制审计

| 检查项 | 结果 |
|---|---|
| 官方驱动启动项 | 未发现指向 `官方驱动安装目录` 的启动项 |
| 官方驱动 Windows 服务 | 未发现名称或路径匹配 LT104/Langtu 的服务 |
| 官方驱动计划任务 | 未发现名称匹配 LT104/Langtu 的计划任务 |
| 当前匹配后台进程 | 未发现从官方驱动目录运行的进程 |
| 独立静默校时 EXE | 未发现 |
| 明确的启动校时配置 | 未发现 |
| 明确的设备重连自动校时配置 | 未发现 |

这些结果只能证明当前系统没有发现上述注册项和活动进程。它们不能单独证明 `DeviceDriver.exe` 内部没有隐藏参数。静态文件名、配置文件和当前运行状态中也没有找到可验证的静默入口，因此没有把官方驱动判为 A 或 B。

## 4. 设备枚举和 HID 接口

| 项目 | 值 |
|---|---|
| VID | `0x0C45` |
| PID | `0x8009` |
| 设备型号 | `LT104` |
| 控制接口 | `MI_03` |
| 控制 Usage Page | `0xFF13` |
| 控制 Usage | `0x0001` |
| Input Report | 65 字节 |
| Output Report | 65 字节 |
| Feature Report | 65 字节 |

还发现一个屏幕数据接口 `MI_02`，其 Usage Page 为 `0xFF68`、Usage 为 `0x0061`，Output Report 为 4097 字节。当前校时程序没有使用该屏幕数据接口。

校时程序只筛选 `VID/PID + Usage Page + Usage + Feature Report 长度` 完全匹配的控制接口，避免把屏幕图像接口当成校时接口。

当前证据只覆盖 USB 有线模式。2.4G 接收器和蓝牙模式没有被认定为兼容。

## 5. GitHub 开源项目复核

### 5.1 直接可借鉴

`iiaiiappa/lt104-keyboard-linux`  
地址：<https://github.com/iiaiiappa/lt104-keyboard-linux>

该项目明确针对 LangTu LT-104 和 USB `0c45:8009`，源码包含校时 CLI 和 `sync_clock()` 实现。其项目说明将接口 3 识别为 Vendor Control Endpoint，并描述了 LT104 的时钟校准过程。它是本项目最重要的协议参考。

本项目没有直接依赖 Python、Linux hidraw 或 systemd，而是把已经确认的 LT104 报文改写为 Windows 原生 `hid.dll` Feature Report 调用。

### 5.2 只能借鉴结构或方法

| 项目 | 设备 | 接口/协议 | 结论 |
|---|---|---|---|
| `codedgar/gmk87-node` | `320F:5055` GMK87 | Usage Page `0xFF1C`，64 字节帧和校验 | 可借鉴 CLI 和设备打开关闭结构，不能套用报文 |
| `aflat/keyboard-clockset` | `320F:5055` GMK104 | GMK104 专用时钟格式 | 可借鉴一次性校时流程，不能套用 VID/PID 或时间字段 |
| `parsiya/f108-pro` | `0C45:800A` F108 | 另一型号的控制接口 | PID 不同，不能直接发送 |
| `fpb/time-util-ak820pro` | 包含 `0C45:8009` 规则 | AK820/QMK 固件使用的 `FF60:0061` raw HID | 设备标识重叠，但接口、固件和目标用途不同，不能作为 LT104 校时协议 |
| `justsomeon123/langtucontroller` | Langtu L98，`1A2C:7FFF` | 其他型号 | 不能套用 |

GitHub 项目之间的 VID/PID 重叠不足以证明协议兼容。当前实现仅采纳 LT104 专用项目和本机 HID 描述符共同支持的接口信息。

## 6. 已实现的最小程序

项目目录：`项目目录`

源码：[Program.cs](D:/LT104%20Time/src/Lt104TimeSync/Program.cs)

程序支持 `inspect`、`dry-run` 和 `sync`。它使用 Windows 本地 `DateTime.Now`，通过 `HidD_SetFeature` 发送 65 字节 Feature Report，通过 `HidD_GetFeature` 检查握手、开始和提交阶段的回显，并写入 `%LOCALAPPDATA%\LT104-TimeSync\sync.log`。

协议报文只来自 LT104 专用项目的已知校时过程，包括 `04 18` 握手、`04 28` 开始配置、年/月/日/时/分/秒字段、末尾 `55 AA` 和 `04 02` 提交。传给 Windows `hid.dll` 的缓冲区第 0 字节为 Report ID `00`。

程序按 Windows `SP_DEVICE_INTERFACE_DETAIL_DATA_W` 的实际字符串偏移读取设备路径，并已用本机 `inspect` 重新验证。

## 7. 计划任务方案

计划任务脚本：[install-task.ps1](D:/LT104%20Time/install-task.ps1)

任务名为 `LT104 TimeSync`，触发条件为当前用户登录后随机延迟不超过 30 秒，执行 `publish\Lt104TimeSync.exe sync`。任务设置为隐藏、系统可用时运行，最长运行 2 分钟。程序完成后退出，不创建服务、托盘图标或常驻进程。

卸载脚本为 [uninstall-task.ps1](D:/LT104%20Time/uninstall-task.ps1)。安装脚本使用 `-Force` 注册同名任务，重复执行不会创建重复任务。

## 8. 推荐路线

先发布并手动运行单文件程序，确认日志出现 `TRANSPORT_ACK success`，再观察键盘屏幕是否显示运行时的 Windows 本地时间。屏幕更新确认后安装登录任务，最后回读任务、日志和进程状态。

## 9. 仍需用户配合或当前未验证事项

- 尚未在本次审计中发送真实 HID 校时写入，因此尚未声称屏幕已经更新。
- 第一次真实同步需要用户观察键盘屏幕，确认显示的日期和时间。
- 当前实现只验证 USB 有线 `0C45:8009`。
- 尚未验证 2.4G 或蓝牙模式。
- 未安装 USBPcap、未抓取 USB 流量，也未修改系统配置。
- 计划任务安装属于系统配置变更，报告只准备脚本，尚未执行安装。
- 官方驱动内部是否存在未公开命令行参数，静态审计没有得到足够证据。

## 10. 审计结论分类

**C：官方没有发现可复用的自动校时接口，当前采用经过 LT104 专用项目和本机 HID 描述符交叉确认的独立校时工具。**

该结论不是基于其他键盘的协议推断，也不是基于发送成功就推断屏幕已经更新。屏幕实际更新仍需一次人工视觉验收。

