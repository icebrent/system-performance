# System Performance

System Performance 是一款 Windows x64 桌面监控工具。用纵向面板查看 CPU、GPU、内存和进程，或切换到单行状态栏，只保留关心的指标。还可以按需显示 Codex 额度和用量。

## 快速开始

在 Windows x64 上安装 PowerShell 7 和 .NET 10 SDK，进入仓库根目录执行以下命令。首次构建需要访问 NuGet。

```powershell
./build.ps1
./dist/SystemPerformance/SystemPerformance.exe
```

主程序以普通权限运行。查看 CPU 使用率和内存无需安装温度驱动。需要 CPU 温度或 Codex 数据时，分别参阅[硬件与内存](#硬件与内存)和 [Codex](#codex)。

界面使用英文，进程与设备名称保留原文。程序基于 C#、WPF 和 Windows API，以 .NET 10 自包含方式发布。硬件采样不依赖 HWiNFO 或外部 GPU 命令，不上传读数。当前硬件目标是 Intel Core i7-7700 和第一张 NVIDIA 显卡。

## 桌面使用

将程序复制到其他位置时，请保留整个 `dist/SystemPerformance` 目录，包括 DLL 和运行时。

- **Dashboard** 采用 268 逻辑像素宽的纵向布局，高度随内容变化。**Status Bar** 单行横排，标签紧邻读数，类别间以短竖线分隔，超宽时使用滚轮横滚。悬停显示操作区，拖动标题左端移动窗口，双击或点击切换按钮改变形态。两种形态分别记忆位置，共用采样、历史和指标顺序。
- **Edit Metrics** 中的 Pin 和 − 添加或移除常驻指标。拖动类别标题的六点手柄可移动整组，缩进的指标手柄只在本组内排序。只有一项时该项手柄置灰。靠近列表边缘自动滚动，松开保存，Esc 取消。聚焦手柄可用 Alt + ↑ / ↓。点击可选指标名称可先看详情。允许清空常驻列表。
- 单击指标打开 CPU（紫）、GPU（蓝）、Memory（青）或 Codex（薄荷绿）的独立详情，点击另一项直接切换。重复点击、Esc 或关闭按钮收起。Dashboard 优先向左展开，Status Bar 按上下空间展开。切换形态保留详情。在 Available Metrics 点击 Watch，或在详情中点击未常驻指标旁的 +，可临时加入 **Watching**。有内容才显示该区域，按添加顺序排列。− 或 Stop 移除，Clear 清空，图钉转为该类末尾的常驻项。退出清空临时列表。
- **Preferences** 提供 Always on top、System theme、90% opacity 和 CPU 温度授权。新安装跟随 Windows 应用模式。关闭跟随后固定当前配色，太阳或月亮按钮直接手动切换。点击外部或 Esc 关闭设置。
- — 隐藏到托盘，单击托盘图标恢复，× 退出。右键菜单跟随当前生效主题，提供 Show / Hide、形态切换和 Quit。启用 Codex 后增加 Refresh Codex。

## 硬件与内存

- Memory 每秒采样 RAM、提交量及提交上限。悬停 Committed 查看分页文件用量，滚动 Top apps 或聚焦列表后用方向键看后续进程，悬停看最多 15 个 PID。RAM 用私有工作集，Committed 用私有字节，按名称分组，每 3 秒更新。进程条以首名为满格。进程之和不等于系统总量。
- 硬件传感器每 2 秒采集 GPU 核心、热点、板卡功耗、使用率和显存。CPU 使用率来自 GetSystemTimes。CPU Package 需要 [PawnIO 官方签名版](https://pawnio.eu/) 和权限。点击「Enable CPU temperature」并允许 UAC，仅启动本次会话的 CPU 辅助进程。拒绝不影响其他功能，温度显示 —，仍显示使用率曲线。主程序退出后辅助进程随管道断开结束，驱动仍安装在 Windows 中，可通过已安装的应用卸载。
- 切换页面后历史持续记录，图表固定最近 5 分钟，按时间从右向左填充，悬停读数。冷启动的空白属于未采样时间。
- RAM 警戒档为 75/90/95%，提交量为 85/95/98%。仅用于实时状态和配色，峰值从本次启动开始计算。

## Codex

**Codex Plan** 可单独 Pin 或 Watch。Dashboard 显示指标名和订阅徽章，Status Bar 只显示订阅徽章。它随额度一起刷新，缺失时显示 `—`，刷新失败时用 `~` 标记上次已知的等级。点击可打开 Codex Usage。

Codex 默认不加入布局。首次查看或启用后，每分钟在独立任务中通过 PATH 上的原生 `codex.exe`（支持 npm vendor）启动或复用 `app-server --listen stdio://`。官方 CLI 负责登录与后端网络。应用不读取登录凭证、不扫描会话、不持久化响应。请求超时 30 秒，可从详情或托盘手动刷新。CLI 缺失时安装官方 CLI 并检查 PATH，未登录时在 CLI 完成登录。

展开详情使用额度圆环、Token usage、Activity 和统计卡片。悬停本月、累计或峰值的缩写数字可查看完整数值，悬停趋势图最右一列可查看今天的用量。底栏汇总更新时间，悬停可分别查看两个接口的状态。出现 Refresh failed、Limit reached 或 Credits 时点击底栏提示展开详情。

- `account/rateLimits/read` 优先读取分桶额度。5h 与 Weekly 对应 300 和 10080 分钟。剩余量为 100 减去使用率，限制在 0–100%。超过 30% 为 Healthy，超过 10% 至 30% 为 Low，其余为 Critical。相邻的两项额度在 Dashboard 并排显示。Weekly 短线表示距重置的时间占 168 小时的比例，悬停查看本地重置时间、差值和平均消耗倍率。过期、超出一周、缺失或 Last known 时隐藏刻度。按返回值展示订阅、限制、非零余额、Unlimited 及重置次数。
- `account/usage/read` 提供官方日桶与汇总。Month to date 仅合计本地本月截至今天已提供的日期，缺日标 partial，无数据或超出安全整数时隐藏。Lifetime、峰值、连续天数、最长回合直接使用官方值。28 日趋势按平方根缩放，零值为灰线，缺测留空。Activity 按六个日历月翻页，颜色按页内峰值分四档，空框为缺测，灰格为零，只计有正用量的活跃天数。
- 两个接口独立保留成功时间和最近一次有效响应。失败时显示 Last known（常驻读数前加 ~），无可用值显示 —。故障不阻塞硬件采样。

## 数据存储与隐私

偏好保存在 `%LOCALAPPDATA%\SystemPerformance\settings.json`，旧设置沿用主题、置顶、透明度和位置，按原 Memory 或 Sensors 页初始化常驻列表。已有交错列表按类别首次出现顺序归组，组内保留原相对顺序。此后使用已保存的类别顺序和有序 ID，新增指标需主动启用。无读数仍保留该项。正常运行不保存进程历史。进程采集依赖 Windows x64 的 `SYSTEM_PROCESS_INFORMATION` 布局，系统版本变化后应复测。

## 构建与测试

PowerShell 7 和 .NET 10 SDK。使用项目 .build/dotnet 中的 SDK 或 PATH 上的 dotnet。依赖由 packages.lock.json 锁定。首次运行 build.ps1 需要 NuGet 网络访问，已还原后可传 -Offline。

```powershell
./build.ps1 -Offline
$p = Start-Process ./dist/SystemPerformance/SystemPerformance.exe -ArgumentList '--test' -WindowStyle Hidden -Wait -PassThru
$p.ExitCode
```

自测失败时，`checks/failure.txt` 只记录测试阶段和错误类别，断言失败时还会标明 `Tests.cs` 行号。保存设置失败的跟踪警告也只记录错误类别。两者均省略原始异常消息、路径与堆栈。

普通自测不触发提权验证。仅在已获授权且需要验证 CPU 辅助进程时，才在参数列表中追加 `--test-helper`。退出码 0 表示断言通过。检查 checks 下的 live.txt、layout.txt、result.txt 和渲染图。测试在本机采样，不写正常设置。fixture 使用模拟历史，empty 模拟硬件初始化，light 和 fixture 为 125% 和 150% 离屏输出，不替代物理多屏测试。进程列表截图使用模拟名称，Codex 图使用模拟响应。live.txt 含本机信息，请勿直接分享。

`checks/bar-startup.png` 使用模拟数据。启动回归测试检查 Codex Plan 异步返回后状态栏能否显示套餐和额度，并在不切换模式的情况下持续更新 CPU 温度与使用率。

可选联网检查使用 `--check-codex`，仅将两个接口的成功或错误状态写到 `checks/codex.txt`。`--test --soak` 运行约 70 秒的隔离检查，发起两轮真实 CLI 请求，在 `checks/soak.txt` 记录采样数、主进程累计 CPU 毫秒、私有提交字节、工作集字节、句柄数和接口可用性，不含子进程。详见[架构与验收](ARCHITECTURE.md)。

## 视觉与依赖

项目内含 [Monitor 系列参数快照](assets/design-tokens.json)，对应本机同级目录的 `common-spec/monitor-series/MONITOR_SERIES.md`。构建时若存在同级 Monitor v1 参数文件，会校验两份快照的哈希，运行时仅使用嵌入资源。为保证对比度，WPF 默认使用同色不透明背景，可选 90% 整窗透明，无背景模糊。icon.ps1 为图标可编辑绘制源，按 9 个目标尺寸直接生成 PNG 帧及 ICO。

传感器库使用 [LibreHardwareMonitor 0.9.6](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/tree/v0.9.6) 官方未修改的 NuGet 二进制，许可 [MPL 2.0](https://www.mozilla.org/MPL/2.0/)。完整依赖版本见 packages.lock.json。驱动由系统独立安装，不包含在发布目录中。

## 许可证

本项目的原创代码采用 [MIT License](LICENSE)。第三方依赖沿用各自的许可，传感器库的版本、源码和许可见[视觉与依赖](#视觉与依赖)。
