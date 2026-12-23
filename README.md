# Copilot Pulse

**把 Copilot 用量放在桌面上，让每一次增长都看得见。 / Copilot usage at a glance on your desktop.**

Windows 桌面小组件，读取 Microsoft 内部 Copilot Consumption 页面，显示 Overall 月度累计、模型分类 Cost 构成（矢量环形图）、24 小时编程生物钟 AI 战报、历史趋势、预算节奏、任务计量观测增量与短时突增预警。支持完整 / 紧凑 / 迷你 / 灵动岛四种形态、任务栏进度条、22 套皮肤（默认矩阵雨）、中英文界面、Webhook / 状态摘要导出与本机持久化记录。

**当前正式版：v1.20.9 · 2026-12-23 · Windows x64 / ARM64（提供 `.zip` 便携包与 `.exe` 安装包）**

[正式版下载](https://github.com/andylu1988/copilot-pulse/releases/latest) · [v1.20.9 发布说明](docs/RELEASE-v1.20.9.md) · [v1.20.8 发布说明](docs/RELEASE-v1.20.8.md) · [v1.20.7 发布说明](docs/RELEASE-v1.20.7.md) · [v1.20.6 发布说明](docs/RELEASE-v1.20.6.md) · [v1.20.5 发布说明](docs/RELEASE-v1.20.5.md) · [v1.20.4 发布说明](docs/RELEASE-v1.20.4.md) · [v1.20.3 发布说明](docs/RELEASE-v1.20.3.md) · [v1.20.2 发布说明](docs/RELEASE-v1.20.2.md) · [v1.20.1 发布说明](docs/RELEASE-v1.20.1.md) · [v1.20.0 发布说明](docs/RELEASE-v1.20.0.md) · [v1.19.2 发布说明](docs/RELEASE-v1.19.2.md) · [v1.19.1 发布说明](docs/RELEASE-v1.19.1.md) · [v1.19.0 完整特性](docs/RELEASE-v1.19.0.md) · [1.12.0 之后全部更新](docs/UPDATES-SINCE-v1.12.0.md) · [中文指南](docs/USER-GUIDE.zh-CN.md) · [English guide](docs/USER-GUIDE.en.md) · [English](#v120-highlights-clockwise-island-halo-ring-3-tier-drawer--geek-toolkit)

> 下方截图均由当前版本实际 WPF 控件结合 Matrix 皮肤与隔离虚构数据渲染。静态截图是动画的一帧；正式菜单没有只读演示入口。 / Screenshots use the actual WPF app, Matrix skin and isolated fictional data.

---

## v1.20 新特性：12 点顺时针灵动岛光圈、三段式悬浮仪表盘、极客战报徽章与终端集成

**v1.20.9 已发布。** 在 [v1.19.0](docs/RELEASE-v1.19.0.md) 的基础上全面打磨灵动岛交互、60 FPS 流光动效与极客生态，详见 [v1.20.9](docs/RELEASE-v1.20.9.md) / [v1.20.8](docs/RELEASE-v1.20.8.md) / [v1.20.7](docs/RELEASE-v1.20.7.md) / [v1.20.6](docs/RELEASE-v1.20.6.md) / [v1.20.5](docs/RELEASE-v1.20.5.md) / [v1.20.4](docs/RELEASE-v1.20.4.md) / [v1.20.3](docs/RELEASE-v1.20.3.md) / [v1.20.0](docs/RELEASE-v1.20.0.md) 发布说明：

- **灵动岛抽屉智能上下自适应翻转**：将灵动岛拖到屏幕下方且下方空间不足时，展开抽屉自动向上翻转显示在胶囊上方，保持胶囊原地锚定且收起/拖拽时自动还原坐标。

- **WebView2 定时刷新自愈防弹窗**：为 `SourceMonitor` 与定时刷新链路增加安全访问器与异常自愈重建，彻底解决 WebView2 控件失效时每 60 秒弹出「组件遇到错误」的问题。

- **ARM64 渲染线程崩溃修复 & 异常自愈重启**：修复 ARM64 灵动岛模式下 `UCEERR_RENDERTHREADFAILURE` 导致的「组件遇到错误」死循环与退出崩溃（软渲染下自动剥离 `DropShadowEffect` 与 `BitmapCache`，x64 硬件渲染效果不变），并在渲染线程失效时自动无感重启恢复。

- **不置顶始终保留任务栏图标**：窗口未置顶时，无论处于哪种形态或任务栏进度条模式，均保留显示 Windows 任务栏图标以便随时切回，切换置顶状态即时联动。

- **灵动岛防误触展开（悬停 2 秒 + 单击展开/收起）& 模型环 `T-1 · 89%` 标注**：鼠标划过不再瞬间弹出遮挡内容，默认悬停 2 秒自动展开并支持单击胶囊展开/收起（`< 4px` 判定点击与拖拽无冲突），设置页与右键菜单均可独立开关与调节 `0.5s–3s` 延迟；模型分布环在金额下方统一标示 `T-1 · 89%` 清晰区分前日归因与实时总计。

- **60 FPS 顺时针光圈流光 + 进度条呼吸 & 端点头灯**：灵动岛外圈从 12 点方向顺时针推进并带 60 FPS 彗星流光与端点头灯（100% 跟随当前皮肤色调）；完整/迷你模式进度条同步 60 FPS 斜向流光，且按可见形态与锁屏精准启停，右键菜单内置一键「动态效果」开关。
- **宝石色圆角模型环 & 三段式悬停仪表盘**：重绘 `ModelDonutChart` 为圆角分段弧 + 柔和外溢微光，悬停单模型聚光高亮；灵动岛悬停展开三段式仪表盘（本月用量与节奏条、零 I/O 可点击增长曲线、模型环图）与「已置顶 / 未置顶」按钮。
- **窄版 2 槽位预设 &「迷你与灵动岛」实时预览页**：灵动岛新增「窄版（金额 · 今日 / 模型）」预设；设置页新增 **`迷你与灵动岛`** 实时预览页，所见即所得定制指标与槽位；三形态坐标独立记忆且彻底移除 `GlassBackdrop` `LayoutUpdated` 卡顿源。
- **AI 战报极客成就徽章 & 终端集成**：自动解锁 `🦉 深夜炼丹师` 等成就徽章并支持切换趣味换算；新增一键复制 PowerShell / Oh My Posh / Starship 状态栏代码、昼夜自动换肤、下班每日微报与「预算与阈值 / 通知与提醒」设置分类。

![灵动岛顺时针光圈流光与 T-1 · 89% 模型环](docs/screenshots/v1.20.5/v1205-island-drawer-zh-CN.png)

![主页紧凑面板模型环 T-1 · 89% 标注](docs/screenshots/v1.20.5/v1205-home-donut-zh-CN.png)

![迷你模式底部唯一实时阈值流光进度条](docs/screenshots/v1.20.4/v1204-mini-pacing-zh-CN.png)

![设置：迷你与灵动岛实时预览页](docs/screenshots/v1.20.5/v1205-settings-mini-island-zh-CN.png)

![本月 AI 战报极客成就徽章与趣味换算](docs/screenshots/v1.20.3/v120-ai-digest-badges-zh-CN.png)

![设置：预算与阈值（支持默认 $1,000 参考与独立警告开关）](docs/screenshots/v1.20.3/v120-settings-budget-zh-CN.png)

---

## v1.19.0 新特性：桌面灵动岛、任务栏进度条、AI 战报与默认矩阵雨皮肤

**v1.19.0 已发布。** 新增顶边胶囊 **灵动岛** 模式、默认开启的 **Windows 任务栏预算进度条**、**本月 AI 战报 + 24 小时编程生物钟**、防误触迷你菜单与默认 **Matrix 矩阵雨** 皮肤，并完成全量稳定性与性能优化。详见 [v1.19.0 完整发布说明](docs/RELEASE-v1.19.0.md)。

- **桌面灵动岛模式（可自定义 3 槽位 + 三段式悬停抽屉）**：贴合屏幕顶部的 `32px` 超薄胶囊，默认显示 **本月累计 · 今日增量 · 主力模型**（右键胶囊可切换「极简 / 默认 / 专注」预设或自由定制三个槽位）；悬停自动展开三段式迷你仪表盘，一滑查看 **本月用量与预算节奏、可点击迷你增长曲线、`86×86` 模型占比环形图** 与快捷操作按钮。
- **本月 AI 战报 & 24 小时编程生物钟**：自动汇总本月消费、峰值时段、极客作息称号（如「深夜极客」）与拿铁换算，支持一键复制战报图片与导出高清 PNG。
- **任务栏预算进度条与菜单优化**：任务栏进度条默认「仅主面板显示」（切到迷你或灵动岛时自动隐藏任务栏按钮，也可设为始终显示/关闭）；`迷你 ▾` 拆分为防误触「主数字 / 副指标」二级菜单并内置灵动岛入口；新安装默认启用 `Matrix` 皮肤。

![灵动岛收起胶囊](docs/screenshots/v1.19.0/v119-island-collapsed-zh-CN.png)

![灵动岛悬停展开模型抽屉](docs/screenshots/v1.19.0/v119-island-expanded-zh-CN.png)

![本月 AI 战报与 24 小时编程生物钟](docs/screenshots/v1.19.0/v119-ai-digest-zh-CN.png)

![防误触迷你下拉菜单](docs/screenshots/v1.19.0/v119-mini-menu-zh-CN.png)

---

## v1.18.0 新特性：新版数据源适配、模型构成环图与 Proxima 支持

**v1.18.0 已发布。** 适配改版后的 GitHub Copilot Consumption 页面，新增原生矢量模型分布环形图、Proxima 账户识别与 `x64 / x86 / ARM64` 三架构安装包。详见 [v1.18.0 完整发布说明](docs/RELEASE-v1.18.0.md)。

- **新版数据源与 Proxima 账户支持**：兼容改版页面标题、后置徽章布局与异步加载的 `GitHub Copilot spend` 卡片；新增紫色 `PROXIMA` 徽章并展示 `Shared / Dedicated Proxima stamp`。
- **主面板「模型构成」左环右表玻璃卡片**：紧凑模式与完整模式均展示 `96×96` 矢量环形图与 5 项明细，悬停扇区微幅外扩高亮、点击直达详情，支持「设置 → 外观」开关与隐私脱敏。
- **洞察窗口「模型分布」与历史快照增量**：「用量预估」新增「模型分布」页，展示 `168×168` 环形图、实时总额 vs 前日归因差额、去重历史快照日变化及 PNG 报告导出。
- **迷你「主力模型」与三架构发布**：迷你副指标新增「主力模型」；`status-summary.json` 透出 `TopModelName` / `TopModelSharePercent` / `Models`；CI/Release 支持 Windows `x64`、`x86` 与原生 `ARM64` 安装包。

![紧凑面板：左环右表模型构成卡片](docs/screenshots/v1.18.0/v118-compact-model-donut-zh-CN.png)

![完整面板：模型构成卡片与 Proxima 账户](docs/screenshots/v1.18.0/v118-full-model-proxima-zh-CN.png)

![洞察窗口：模型分布环形图与快照变化](docs/screenshots/v1.18.0/v118-insights-models-zh-CN.png)

![迷你模式：主力模型副指标](docs/screenshots/v1.18.0/v118-mini-top-model-zh-CN.png)

---

## v1.17.1 特性回顾：预算节奏、短时突增告警与省电性能升级

**v1.17.1 已发布。** 在 [v1.16.0](docs/RELEASE-v1.16.0.md) 完成原子写入、结构化 DOM+文本双通道解析、XAML/MVVM 现代化重构与自动化双架构 CI/Release 的基础上，v1.17.1 进一步带来界面信息降噪、预算节奏把控、任务模板聚合、Webhook 与深度省电。详见 [v1.17.1 完整发布说明](docs/RELEASE-v1.17.1.md)。

- **界面精简与零用量企业折叠**：未开启警告且源站未提供具体数值配额（如 `Standard` 方案）时，自动隐藏无意义配额提示；完整面板按消费降序排列，并将零用量（`$0.00`）企业账户折叠到可展开按钮下（可在「设置 → 外观」开关，隐藏金额模式下同步脱敏为 `••••`）。
- **预算时间节奏条与 1 小时消耗速率（`$/h`）**：开启金额阈值（USD）后，主面板与「用量预估」同步展示本月时间进度白线 vs 金额消耗进度条、消耗快慢标签及剩余日均可用额；迷你副指标新增近 1 小时实时消耗速率 `$/h`，右键菜单新增任务快捷启停与添加阶段标记。
- **任务模板汇总统计与短时突增告警**：计量记录新增「按任务名称汇总统计」，汇总同名任务的次数、总耗时、累计增量、均值及 `$/h`；「设置 → 通知」支持 `10 / 15 / 30 / 60` 分钟突增阈值告警。
- **状态摘要导出与 Webhook 通知**：「设置 → 常规」支持导出只读脱敏 `status-summary.json`（供终端提示符与外部脚本读取）；「设置 → 通知」支持经过校验的 `https://` 或本机 `http://localhost` JSON POST Webhook 与一键测试。
- **锁屏省电、渲染缓存与 WebView2 冷休眠**：响应 Windows 锁屏与睡眠自动降至 `0 FPS` 并暂停轮询；主卡片数据未变跳过重绘并启用 `BitmapCache`；「设置 → 常规」可选后台空闲 ~15 秒释放 WebView2 进程释放内存并保留登录会话。

![完整面板：隐藏无配额杂音并折叠零用量账户](docs/screenshots/v1.17.1/v117-full-collapse-zero-zh-CN.png)

![紧凑面板：预算时间节奏条与剩余日均](docs/screenshots/v1.17.1/v117-compact-pacing-zh-CN.png)

![迷你双指标：近 1 小时实时消耗速率 $/h](docs/screenshots/v1.17.1/v117-mini-rate-zh-CN.png)

![设置 → 常规：WebView2 空闲冷休眠与状态摘要导出](docs/screenshots/v1.17.1/v117-settings-general-zh-CN.png)

---

## 核心功能与操作导览

以下特性在 v1.14.0–v1.17.1 持续演进；截图均由当前 v1.17.1 实际控件结合 Matrix 皮肤与隔离虚构数据生成。

### 一次任务，从开始到延迟结算与模板汇总

1. 点击 **开始任务计量**，填写任务名；可选择常用模板，或在计量记录中选择 **再测一次** 沿用备注。
2. 等待首个成功采样建立零基线后再工作。计量期间可以在主面板或迷你右键菜单添加“开始跑测试”“切换模型”等时间线标记。
3. 点击 **结束并保存计量** 后，默认等待 3 次新的成功采样，最长 10 分钟，以观察源页面延迟更新。可以立即结束、跳过等待；超时结果标为未确认。
4. 在 **计量记录** 回看任务名、起止时间、增量、采样次数、失败与重试，展开 **按任务名称汇总统计 ▾** 查看同类任务累计次数、耗时与 `$/h`，或复制摘要 / 导出 CSV、JSON、PNG。

适合观察单次 Bug 修复、代码审查、生成图片或方案准备期间的花费。增量包含源页面延迟及同期并行用量，不能当作精确单任务账单；时间线标记也不能自动识别模型花费。

![常用任务模板与清晰的勾选文字](docs/screenshots/v1.17.1/task-name-templates.png)

![计量记录：按任务名称汇总统计表](docs/screenshots/v1.17.1/v117-tasks-aggregation-zh-CN.png)

### 迷你双指标，主副数字独立选

主界面 **迷你 ▾** 或迷你面板右键菜单可选择主指标，开启双指标并选择副指标，并可在菜单底部快捷启停任务计量或添加阶段标记。可显示本月总用量、今天、滚动 24 小时、7 天、本月或已保存月份的观测增量；副指标还支持 **消耗速率（`$/h`）**，有正在计量的任务时可选任务增量。

**不需要开启任务计量，也能同时显示“本月累计＋今天 / 七天增量 / 1 小时速率”。** 任务结束后不再显示不可用的任务数字；尚无足够采样时显示等待状态。退出迷你恢复此前的紧凑或完整布局，选择保存在本机。

![迷你双指标：本月累计 $1,234.56，七天观测增量 +$399.05](docs/screenshots/v1.17.1/mini-month-seven-days.png)

![迷你双指标：任务增量与本月累计](docs/screenshots/v1.17.1/mini-dual-task.png)

![迷你右键菜单：主副指标与快捷任务操作](docs/screenshots/v1.17.1/v117-mini-menu-zh-CN.png)

### 月记录 / 热力图：每天花了多少

主界面 **月记录 / 热力图** 直接打开用量预估窗口中的对应页，也可从三点菜单进入。选择月份，色阶展示每日观测增量；每格显示金额，点击某天查看日期、精确增量和采样数。缺采样与真实零增长分别显示，今天与选中日期有独立高亮。

月度归档从已有采样整理月末累计、覆盖情况、活跃日期和保存的任务，可复制月度卡片图片。月度累计来自源页面；每日金额是已有采样之间的观测变化，缺失区间不会补造，因此每日金额之和不保证等于月度累计。

![每日热力图：点击日期查看金额与采样次数](docs/screenshots/v1.17.1/heatmap-archives-matrix.png)

### 用量预估、预算节奏、提醒与 Webhook

预估突出 **预计月末累计量 → 是否预计达到目标 → 进度条 → 时间节奏与统计依据**。仅按 Overall 本月累计及 UTC 配额月已过时长计算：本月累计 ÷ 已过时长 × 当月总时长。优先使用设置的金额提醒阈值；它是个人目标，不会修改服务额度。没有可用金额目标或完整数值额度时，不推断是否耗尽；过旧、上月和未来读数暂停预估。

![用量预估：同步展示时间节奏与剩余日均可用额](docs/screenshots/v1.17.1/v117-forecast-pacing-zh-CN.png)

金额阈值进度与时间节奏标线始终可见。示例 $1,234.56 / $2,000 = 61.73%；阈值为 $1,000 时为 123.46%，超出 $234.56。应用内警告在通知静音时仍显示。**设置 → 通知** 支持 10/15/30/60 分钟 **短时突增告警**、提醒冷却、免打扰、完全静默、重置前提醒、采样中断与恢复通知，以及经过 URL 校验的 `https://` / 本机 `http://localhost` Webhook JSON POST；Windows 通知送达受系统设置影响。

![超过金额阈值时的醒目警告](docs/screenshots/v1.17.1/release-warning-zh-CN.png)

![设置 → 通知：短时突增告警与 Webhook 外部通知](docs/screenshots/v1.17.1/v117-settings-notifications-zh-CN.png)

### 隐私、动画与桌面收纳

| 功能 | 操作与行为 |
| --- | --- |
| 隐藏金额 | 手动开启共享屏幕保护，主副金额、`status-summary.json` 数值与任务汇总同步脱敏；含金额的详情入口要求先关闭保护。不会自动检测屏幕共享。 |
| 折叠零用量卡片 | 在「设置 → 外观」控制，完整模式下将 `$0.00` 企业卡片折叠为单行展开按钮（默认开启）。 |
| 用量脉冲与新鲜度 | 读数增长时短暂强调数字与边框；可选按同步新鲜度切换边框色（正常/同步/延迟/异常/暂停）。 |
| 桌面收纳与预设 | 内置日常看板、专注计量、安静桌面、屏幕分享预设；支持一键靠左/靠右收纳（24 DIP 边条）、32 DIP 吸附、全屏隐藏与一键回中恢复。 |
| 桌面锁定 / 穿透 | 固定位置避免误拖；鼠标穿透可通过托盘或 `Ctrl+Alt+P` 恢复。 |
| 更新说明卡 | “这次改了什么”展示主要变化并直达相关设置。 |

![隐藏金额后的迷你面板](docs/screenshots/v1.17.1/mini-privacy.png)

### 设置、皮肤、图表与诊断

**⋯ → 设置** 包含九大分类页：**常规 / 皮肤 / 外观 / 警告 / 通知 / 快捷键 / 任务计量与时间 / 桌面与收纳 / 更新与链接**；主界面「换肤」直达设置的皮肤页。支持中英文、开机自启、WebView2 冷休眠、`status-summary.json` 导出、15–600 秒采样频率、数字字体、动画帧率与强度、自定义背景、22 套内置皮肤，以及双架构在线更新（[自动更新说明](docs/automatic-updates.md)）。历史与计量曲线保持实色背景方便读图。

![设置 → 桌面与收纳页](docs/screenshots/v1.17.1/desktop-presets-matrix.png)

![设置中的皮肤库](docs/screenshots/v1.17.1/release-skins-zh-CN.png)

历史趋势支持今天、24 小时、7 天、本月和指定月份，以及悬停读值、固定提示、滚轮缩放、框选、重置和变化标记。今天从 Windows 本机午夜开始；配额月按每月 1 日 UTC 00:00 重置，并换算系统时区显示。缺失起点不会假定为零，刷新保留缩放。

![历史趋势与精确采样提示](docs/screenshots/v1.17.1/release-hover-zh-CN.png)

可选全局快捷键 `Ctrl+Alt+T / M / R / H` 用于任务、迷你、刷新和最近任务；托盘支持暂停采样、恢复、快速打点/结束任务及悬停查看用量。**⋯ → 连接诊断** 独立检查系统时区、处理器架构与能效档案、浏览器会话、数据源、采样与存储状态，并支持导出匿名诊断报告。

![连接诊断：运行架构与能效档案](docs/screenshots/v1.17.1/diagnostics-arm64-runtime-matrix.png)

---

## 安装、登录与数据 / Installation, sign-in and data

1. 当前正式版为 [v1.20.9](https://github.com/andylu1988/copilot-pulse/releases/tag/v1.20.9)，支持 Windows 10 1809+ / Windows 11（提供 `x64` 与原生 `ARM64` 便携 `.zip` 包及 `.exe` 安装包；如浏览器拦截 `.exe` 下载，推荐直接下载 `.zip` 解压运行），需 WebView2。
2. 启动后点击 **连接 Microsoft 账户**，使用自己的、有源站权限的公司账户完成官方登录，等待首个成功同步。
3. WebView2 尝试 Windows 公司账户 SSO，不保证复用浏览器会话或 PRT。安装包不含作者账号、会话或密钥。
4. 正式版支持每小时检查、按系统架构（`x64` / `ARM64`）匹配下载、SHA-256 校验、48 小时提醒期及静默安装重启客户端；Windows 无需重启（Windows on ARM 上的旧版 x64 仿真安装会自动升级切换至原生 ARM64 版）。

![首次连接步骤](docs/screenshots/onboarding.png)

上图中间栏是操作说明，不是登录页截图。每位用户使用自己的登录会话；安装器尚未做发布者代码签名。

本机数据目录为 `%USERPROFILE%\Documents\Codex\CopilotPulse-data`：`history/yyyy-MM.jsonl` 为历史、`sampling/yyyy-MM.jsonl` 为采样事件、`tasks.json` 为任务、`preferences.json` 为设置、`reminders.json` 为提醒状态、`status-summary.json` 为可选导出的脱敏状态摘要、`logs/` 为脱敏诊断错误日志。升级和卸载保留数据，备份前正常退出应用。历史从采样开始积累，未运行期间的数据无法回补。

这是个人开发的非官方辅助工具，金额为源页面 INTERNAL USD，请以源站为准。本地文件未额外加密；匿名任务导出仍含时间、金额和任务 ID，分享前应检查。诊断报告、状态摘要及 Webhook 负载均排除账户、登录名、凭据、Cookie 和网页正文。

Install the stable `x64` or native `ARM64` release ([v1.20.9](https://github.com/andylu1988/copilot-pulse/releases/tag/v1.20.9) — portable `.zip` recommended if browsers block `.exe` downloads, or `.exe` installer), connect your own authorized corporate account, and wait for synchronization. WebView2 attempts Windows-account SSO; browser-session/PRT reuse is not guaranteed. No author credentials are included. Stable clients support hourly architecture-aware update checks (`x64` / `arm64`, migrating emulated ARM64 installs to native `arm64`), preferring `.zip` packages with SHA-256 checksum verification and safe in-place rollback (with `.exe` fallback); unopened notices trigger unattended installation after 48 hours. Local unencrypted history, task, sampling, preference, and optional `status-summary.json` files survive upgrades and uninstalls; missing gaps cannot be backfilled. This is an unofficial observation tool; source readings remain authoritative.

---

## v1.20 highlights: Clockwise Island Halo Ring, 3-Tier Drawer & Geek Toolkit

**v1.20.9 is available.** Builds on [v1.19.0](docs/RELEASE-v1.19.0.md) with 60 FPS GPU animations, refined visualizations, and developer integrations ([v1.20.9](docs/RELEASE-v1.20.9.md) / [v1.20.8](docs/RELEASE-v1.20.8.md) / [v1.20.7](docs/RELEASE-v1.20.7.md) / [v1.20.6](docs/RELEASE-v1.20.6.md) / [v1.20.5](docs/RELEASE-v1.20.5.md) / [v1.20.4](docs/RELEASE-v1.20.4.md) / [v1.20.3](docs/RELEASE-v1.20.3.md) / [v1.20.0](docs/RELEASE-v1.20.0.md)):

- **Auto-Flipping Dynamic Island Drawer**: Automatically opens the Island drawer above the pill when positioned near the bottom of the screen with insufficient room below, keeping the pill anchored and restoring its collapsed position on close, drag, or mode switch.

- **WebView2 Self-Healing Refresh**: Adds `TryGetCoreWebView2()` and exception guards across `SourceMonitor` and `MainWindow.Tick` so invalid WebView2 states silently mark `needsRecreate` and recover instead of raising 60-second error dialogs.

- **ARM64 Render-Thread Stability & Auto-Recovery**: Fixes the ARM64 `UCEERR_RENDERTHREADFAILURE (0x88980406)` error loop in Dynamic Island mode by applying `SoftwareOnly` before `base.OnStartup`, stripping `DropShadowEffect` and `BitmapCache` under software rendering (x64 hardware visuals unchanged), and adding guarded one-shot auto-recovery if the WPF render thread fails.

- **Keep Taskbar Icon When Unpinned**: Whenever `Always on top` is off, the Windows taskbar button remains visible across every mode (Full, Compact, Mini, Dynamic Island) and taskbar progress setting, updating immediately on pin toggle.

- **Smart Island Trigger (2s Hover + Click-to-Expand) & `T-1 · 89%` Model Ring Label**: Prevents accidental hover popups when brushing past the pill—defaults to a 2s hover delay plus click-to-toggle drawer (`< 4px` threshold preserves smooth dragging), with independent toggles and `0.5s–3s` delay options in both **Settings → Mini & Island** and the Island context menu; prior-day model donut attribution is clearly labeled `T-1 · 89%` below the attributed spend.

- **60 FPS Clockwise Skin Halo Ring & Shimmer Pacing Bars**: Vector halo sweeps clockwise from 12 o'clock with a 60 FPS comet shimmer and endpoint headlight; Full and Mini pacing bars glide smoothly with zero background CPU when hidden or locked, plus a 1-click Motion toggle in context menus.
- **Jewel-Tone Rounded Model Ring & 3-Tier Drawer**: `ModelDonutChart` upgraded with `PenLineCap.Round` arcs, soft ambient bloom, and hover spotlight; Island drawer shows MTD + pacing, zero-I/O sparkline, model ring, and `Pinned / Unpinned` toggle.
- **2-Slot Compact Island & Live-Preview Settings**: Adds 2-slot compact Island presets (`amount · today`, `amount · model`), a dedicated **Mini & Island** live-preview Settings page, per-mode position memory, and UI-thread optimizations removing `GlassBackdrop` `LayoutUpdated` overhead.
- **AI Digest Badges & Geek Toolkit**: Unlocks achievement pills, switchable fun equivalents, 7-day model share shifts, **PowerShell / Oh My Posh / Starship** prompt snippets, day/night auto-skin, and daily wrap-up recap.

![Dynamic Island clockwise shimmer and T-1 · 89% model ring (EN)](docs/screenshots/v1.20.5/v1205-island-drawer-en.png)

![Compact home model ring with T-1 · 89% label (EN)](docs/screenshots/v1.20.5/v1205-home-donut-en.png)

![Mini mode single live shimmer pacing bar (EN)](docs/screenshots/v1.20.4/v1204-mini-pacing-en.png)

![Settings: Mini & Island live preview (EN)](docs/screenshots/v1.20.5/v1205-settings-mini-island-en.png)

![Monthly AI Digest with geek achievement badges (EN)](docs/screenshots/v1.20.3/v120-ai-digest-badges-en.png)

## v1.19.0 highlights: Dynamic Island, taskbar progress & Monthly AI Digest

**v1.19.0 is available.** Introduces the top-edge **Dynamic Island** mode, default-on **Windows taskbar budget progress**, **Monthly AI Digest + 24h Coding Rhythm**, mistake-proof mini submenus, **Matrix** as the default skin, and reliability/performance fixes ([full v1.19.0 release notes](docs/RELEASE-v1.19.0.md)).

- **Desktop Dynamic Island**: Top-edge `32px` pill showing live status, MTD total, top model share, and burn rate/today delta; hovers into an `86×86` model donut drawer with quick actions.
- **Monthly AI Digest & 24h Coding Rhythm**: New **AI Digest** tab in Insights with KPI tiles, 24-hour local spend histogram, chronotype badge, coffee equivalent, clipboard copy, and PNG export.
- **Default Taskbar Progress & UX Polish**: Green/yellow/red Windows taskbar progress enabled by default; mistake-proof `Primary` / `Secondary` mini submenus with Dynamic Island shortcut; streamlined three-dot menu; `Matrix` default skin.

![Dynamic Island expanded (EN)](docs/screenshots/v1.19.0/v119-island-expanded-en.png)

![Monthly AI Digest (EN)](docs/screenshots/v1.19.0/v119-ai-digest-en.png)

![Mistake-proof mini dropdown (EN)](docs/screenshots/v1.19.0/v119-mini-menu-en.png)

## v1.18.0 highlights: redesigned source, model spend donut & Proxima support

**v1.18.0 is available.** Native Windows `x64`, `x86`, and `ARM64` self-contained installers are published on GitHub with automated multi-architecture Releases and SHA-256 manifests ([full v1.18.0 release notes](docs/RELEASE-v1.18.0.md)).

- **Redesigned source & Proxima support**: Adapts to the updated consumption headings, post-login account badges, `Proxima account` (`Shared/Dedicated Proxima stamp`), and waits for async `GitHub Copilot spend` rendering.
- **Main-panel Model Breakdown donut card**: Both compact and full modes display a skin-native `96×96` vector donut + 5-row legend with hover slice highlight and click-to-open details (toggleable in **Settings → Appearance**, masked under **Hide amounts**).
- **Insights Models tab & deduplicated history**: `168×168` vector donut chart comparing live MTD vs prior-day attributed spend and unattributed delta, per-model snapshot delta, and PNG report export.
- **Mini Top Model & integrations**: New `Top model` secondary metric in mini mode and `TopModelName` / `TopModelSharePercent` / `Models` fields in `status-summary.json`.

![Compact panel: Model Breakdown donut card](docs/screenshots/v1.18.0/v118-compact-model-donut-en.png)

![Full panel: Model Breakdown and Proxima account](docs/screenshots/v1.18.0/v118-full-model-proxima-en.png)

![Insights window: Models donut chart and snapshot delta](docs/screenshots/v1.18.0/v118-insights-models-en.png)

## v1.17.1 highlights: budget pacing, spike alerts & power optimizations

**v1.17.1 is available.** Native Windows `x64` and `ARM64` self-contained installers are published on GitHub with automated dual-architecture Releases and SHA-256 manifests. Following [v1.16.0](docs/RELEASE-v1.16.0.md)'s reliability, DOM/ARIA parser, XAML/MVVM, and CI modernization, **v1.17.1** adds practical daily refinements, real-time pacing, and deeper power efficiency ([full v1.17.1 release notes](docs/RELEASE-v1.17.1.md)).

- **Clean UI & zero-usage folding**: Hides missing-quota messages (`Standard` accounts) when warnings are off; sorts active accounts descending and collapses `$0.00` enterprise cards behind an expandable toggle (**Settings → Appearance**).
- **Budget pacing bar & 1h burn rate (`$/h`)**: Visualizes UTC month-elapsed marker vs spend ratio and remaining daily allowance; mini dual metrics gain a live **1-hour burn rate (`$/h`)** option plus mini context-menu quick task toggles and markers.
- **Task template aggregation & short-term spike alerts**: Collapsible summary table in **Measurement history** grouped by task name (runs, duration, total, average, `$/h`); configurable `10/15/30/60`-minute spend spike alerts in **Settings → Notifications**.
- **Sanitized integrations & lock/sleep power savings**: Optional atomic `status-summary.json` export (**Settings → General**), validated `https://` / local `http://localhost` JSON POST webhooks with test delivery, Windows lock/suspend throttling (`0 FPS` + paused polling), unchanged card skip caching (`BitmapCache`), and optional background WebView2 idle cold-sleep (~15s).

![Full widget: clean summary with zero-usage enterprise cards collapsed](docs/screenshots/v1.17.1/v117-full-collapse-zero-en.png)

![Compact panel: budget pacing bar and remaining daily allowance](docs/screenshots/v1.17.1/v117-compact-pacing-en.png)

![Settings → Notifications: spike alerts and webhook setup](docs/screenshots/v1.17.1/v117-settings-notifications-en.png)

### Core capabilities at a glance

- **Task measurements & template aggregation**: Delayed settlement (up to 3 samples / 10 min), timeline markers, CSV/JSON/PNG exports, and per-template rollup stats. ![Measurement history aggregation](docs/screenshots/v1.17.1/v117-tasks-aggregation-en.png)
- **Independent mini dual metrics**: Combine Monthly total, Today, 24h, 7d, monthly, historical, live **1h burn rate (`$/h`)**, or active task deltas, with privacy masking and edge-tuck controls. ![Mini 1h burn rate](docs/screenshots/v1.17.1/v117-mini-rate-en.png) ![Mini quick menu](docs/screenshots/v1.17.1/v117-mini-menu-en.png)
- **Forecast, pacing, heatmap & archives**: Overall UTC month-end forecast with amount threshold risk, budget pacing comparison, clickable local daily heatmap, and monthly card image copy. ![Overall forecast with pacing](docs/screenshots/v1.17.1/v117-forecast-pacing-en.png)
- **22 skins, interactive history & diagnostics**: Custom image backgrounds, power-aware FPS pacing (`TieredPGO`), hover/pin/zoom/box-select charts, global shortcuts, and privacy-filtered connection diagnostics. ![Interactive history](docs/screenshots/v1.17.1/release-hover-en.png)

## Build & Verify

- **Node parser tests**: `node --test tests/parser.test.cjs` (**22/22**)
- **xUnit unit tests**: `dotnet test tests/CopilotPulse.Tests/CopilotPulse.Tests.csproj -c Release` (**54/54**)
- **Windows publish**: `dotnet publish CopilotPulse.csproj -c Release -r win-x64 --self-contained true` (or `-r win-arm64`), or run `powershell -ExecutionPolicy Bypass -File .\scripts\Verify-Local.ps1` on Windows to verify tests, multi-arch builds, GUI captures, Review Harnesses, WebView2 SSO, and Inno Setup packaging. Do not distribute local profiles, account sessions, personal history, or credentials.
