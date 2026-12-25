# FocusIsland · Windows 灵动岛

**[下载 Windows 版](https://github.com/Formxlity/FocusIsland/releases/latest/download/FocusIsland.exe)** · [English](README.md)

当前界面默认为英文。常用菜单有「Pin」固定、「Collapse」收起、「Focus」专注、「Open cards folder」打开小组件目录和「Quit FocusIsland」退出。

0.1.0 便携测试版。适用于 Windows 10/11 x64、.NET Framework 4.8。打开 FocusIsland.exe，主屏幕顶部出现悬浮胶囊。单个 EXE 即可运行，未签名，不安装后台服务，不设置开机启动。

![收起状态](docs/small.png)

![展开状态](docs/open.png)

## 操作

- 悬停展开，移开收起。单击顶部一行固定或取消固定，横向拖动调整位置，双击回到中央。
- 右键打开菜单，可以关闭悬停、切换硬件数据、预览电源与 Codex 通知、隐藏或退出。单击托盘图标显示或隐藏，再次运行 EXE 也会唤回窗口。各设置只在本次运行有效。
- 选择专注开始 25 分钟计时，再点暂停或继续，右键可重置。电源接通或断开时出现短暂提示。隐藏到托盘时暂停硬件更新和通知显示，关闭频谱，专注计时继续。
- 桌面上存在「白龙桌宠.lnk」时显示入口。点它会打开已有的桌宠，检测到 BailongEnhanced 正在运行时仅显示提示。不会安装或修改桌宠，也不控制它的动作。

## 音乐与硬件

- 歌曲信息、专辑封面和播放控制取决于播放器是否支持 [Windows 系统媒体会话](https://learn.microsoft.com/en-us/uwp/api/windows.media.control.globalsystemmediatransportcontrolssessionmanager)。无会话时控制键置灰。右键可隐藏歌曲信息。
- 右键可开启「系统输出频谱」。使用 [WASAPI 回环](https://learn.microsoft.com/en-us/windows/win32/coreaudio/loopback-recording) 分析默认输出设备上的所有声音，包括通话与通知。只在本地内存计算 12 个频段，不用麦克风，不保存音频。切换输出设备后请重新开关。仅支持浮点混音格式。
- CPU 和物理内存来自 Windows。第一块 NVIDIA 显卡的负载与温度来自系统 NVML，查询独显可能增加笔记本耗电，可右键关闭。CPU 温度需要已运行的 LibreHardwareMonitor 或 OpenHardwareMonitor 提供对应 WMI 传感器。无法读取时显示「—」。
- 帧率是可选输入。右键选择 [PresentMon](https://github.com/GameTechDev/PresentMon/blob/main/README-ConsoleApplication.md) 正在写入的单游戏 CSV，根据最近约一秒的 MsBetweenPresents 或 FrameTime 估算提交帧率。文件超过 5 秒未更新即显示「—」。程序不安装采集工具，不向游戏进程注入代码，独占全屏可能遮挡悬浮窗。

## 可选的 Codex 通知与小组件

FocusIsland.exe --codex-done 只向当前 Windows 会话中正在运行的岛发送一个本地完成信号，不读取对话或日志。可在岛运行时先手动执行此命令验证。未连接 Codex 时不会自动收到任务状态。

如需在 Codex 每次回合结束时提示，可参考 [Codex Hooks 文档](https://learn.chatgpt.com/docs/hooks)，将 examples/hooks.example.json 的命令路径替换成实际 EXE 的绝对路径，将 Stop 项合并到自己的 hooks.json。保留已有配置，在支持钩子的客户端审核并信任该配置。Stop 表示回合结束，无法判定工作是否成功。默认不修改 Codex 设置。

右键「打开小组件目录」后，将 examples/card.json 复制到 EXE 同级的 cards 文件夹即可试用。其他程序也能定期更新这个本地 JSON 文件。中间区域显示 label 和 value，合计不超过 60 个字符，单文件不超过 4 KB。最多扫描 16 份，选择其中最新有效的一份。移走文件可恢复默认显示。仅解析文本，不执行脚本。

## 开发

在 Windows 的 64 位 PowerShell 中运行 `.\build.ps1` 生成 bin/FocusIsland.exe，或运行 `.\build.ps1 -Test` 编译并测试。测试会短暂创建透明窗口和托盘图标，读取本机硬件、探测媒体会话，用合成数值测试频谱，验证通知、收展和退出。不会播放音频或修改系统设置。
