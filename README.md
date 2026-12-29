# System Performance

Windows x64 桌面监控小窗，界面统一使用英文，进程与设备名称保留原文。采用 C#、WPF、.NET 10 自包含发布、Windows API 和 LibreHardwareMonitorLib 0.9.6。无需 HWiNFO，不启动外部 GPU 命令，不上传读数。当前硬件目标是 Intel Core i7-7700 和第一张 NVIDIA 显卡。

## 运行与主要功能

从 dist/SystemPerformance 启动 SystemPerformance.exe，保留同目录的 DLL 和运行时。主程序使用普通权限。

- Memory 每秒采样 RAM、提交量及提交上限。悬停 Committed 查看分页文件用量，滚动 Top apps 或聚焦列表后用方向键看后续进程，悬停看最多 15 个 PID。RAM 用私有工作集，Committed 用私有字节，按名称分组，每 3 秒更新。进程条以首名为满格。进程之和不等于系统总量。
- Sensors 每 2 秒采集 GPU 核心、热点、板卡功耗、使用率和显存。CPU 使用率来自 GetSystemTimes。CPU Package 需要 [PawnIO 官方签名版](https://pawnio.eu/) 和权限。点击「Enable CPU temperature」并允许 UAC，仅启动本次会话的 CPU 辅助进程。拒绝不影响其他功能，温度显示 —，改画使用率。主程序退出后辅助进程随管道断开结束，驱动仍安装在 Windows 中，可通过已安装的应用卸载。
- 切换页面后历史持续记录，图表固定最近 5 分钟，按时间从右向左填充，悬停读数。冷启动的空白属于未采样时间。悬停显示操作区，拖动标题移动，双击切换 Dashboard 与 Status Bar。两种布局各记位置，共用 Edit Metrics 中的顺序。按住六点手柄拖动，Esc 取消，也可用 Alt + ↑ / ↓。横条超宽时滚轮横滚。点击指标查看 Memory 或 Sensors。滑杆按钮打开 Preferences，可切换 Always on top、System theme 和 90% opacity，也可启用 CPU 温度。System theme 实时跟随 Windows 应用模式，新安装默认开启，旧配置保留原配色。关闭时固定当前配色，点击太阳或月亮会退出跟随并切换深浅主题。点击空白处或按 Esc 收起。— 隐藏到托盘，单击托盘图标恢复，× 退出。右键托盘菜单始终跟随主窗口主题。开启 System theme 时两者一起跟随 Windows，关闭后两者一起使用手动选择的配色。Show / Hide 切换窗口可见性，Switch to Status Bar 或 Switch to Dashboard 切换模式并显示窗口，分隔线下的 Quit 退出程序。
- RAM 警戒档为 75/90/95%，提交量为 85/95/98%。仅用于实时状态和配色，峰值从本次启动开始计算。

## 数据存储与隐私

偏好保存在 `%LOCALAPPDATA%\SystemPerformance\settings.json`，不保存进程历史。测试输出可能包含进程名，分享前需检查截图和日志。进程采集依赖 Windows x64 的 `SYSTEM_PROCESS_INFORMATION` 布局，系统版本变化后应复测。

## 构建与测试

PowerShell 7 和 .NET 10 SDK。使用项目 .build/dotnet 中的 SDK 或 PATH 上的 dotnet。依赖由 packages.lock.json 锁定。首次运行 build.ps1 需要 NuGet 网络访问，已还原后可传 -Offline。

```powershell
./build.ps1
$p = Start-Process ./dist/SystemPerformance/SystemPerformance.exe -ArgumentList '--test' -WindowStyle Hidden -Wait -PassThru
$p.ExitCode
```

普通自测不触发提权验证。仅在已获授权且需要验证 CPU 辅助进程时，才在参数列表中追加 `--test-helper`。退出码 0 表示断言通过。检查 checks 下的 live.txt、layout.txt、result.txt 和渲染图。测试在本机采样，不写正常设置。fixture 使用模拟历史，empty 模拟硬件初始化，light 和 fixture 为 125% 和 150% 离屏输出，不替代物理多屏测试。截图可能包含本机进程名。

## 视觉与依赖

项目内含 [Monitor 系列参数快照](assets/design-tokens.json)，对应本机同级目录的 `common-spec/monitor-series/MONITOR_SERIES.md`。构建时若存在同级 Monitor v1 参数文件，会校验两份快照的哈希，运行时仅使用嵌入资源。为保证对比度，WPF 默认使用同色不透明背景，可选 90% 整窗透明，无背景模糊。icon.ps1 为图标可编辑绘制源，按 9 个目标尺寸直接生成 PNG 帧及 ICO。

传感器库使用 [LibreHardwareMonitor 0.9.6](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/tree/v0.9.6) 官方未修改的 NuGet 二进制，许可 [MPL 2.0](https://www.mozilla.org/MPL/2.0/)。完整依赖版本见 packages.lock.json。驱动由系统独立安装，不包含在发布目录中。

点击同一指标、Esc 或关闭按钮收起详情。详情中的 + 临时加入 Watching，− 移除，Clear 清空，图钉转为常驻。Watching 仅保留到退出。编辑器中点击可选指标名称可直接查看详情。

## Codex

首次查看或启用 Codex 后，每分钟独立刷新。通过 PATH 中的原生 codex.exe（支持 npm vendor）启动 app-server --listen stdio://，使用 account/rateLimits/read。官方 CLI 负责认证和访问后端，本程序不读取凭证、不扫描会话、不持久化响应。5h 和 Weekly 显示剩余百分比。Weekly 短线为一周剩余时间比例，悬停查看差值和消耗倍率。失败时 ~ 表示 Last known，隐藏时间刻度。
