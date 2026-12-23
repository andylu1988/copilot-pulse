# 变更记录 / Changelog

## v1.20.9 · 2026-12-23

新增灵动岛抽屉智能上下自适应翻转：当灵动岛位于屏幕下方且下方空间不足时，自动将抽屉向上展开在胶囊上方并保持胶囊原地锚定（支持多屏与负坐标）；收起、拖拽或从抽屉切换其他模式时自动还原原始坐标，不污染位置记忆。[发布说明](docs/RELEASE-v1.20.9.md)。

Automatically flips the Dynamic Island drawer above the pill when dragged near the bottom of the screen with insufficient space below, keeping the pill anchored in place (multi-monitor & negative-coordinate aware) and restoring the collapsed `Top` coordinate cleanly on close, drag, or mode switch. [Release notes](docs/RELEASE-v1.20.9.md).


## v1.20.8 · 2026-12-22

修复 WebView2 控件状态失效时 `SourceMonitor.RefreshAsync` / `MainWindow.Tick` 抛出 `InvalidOperationException (0x80131509)` 导致每 60 秒弹「组件遇到错误」的问题：新增 `TryGetCoreWebView2()` 安全访问器并在定时刷新链路中统一捕获异常与触发静默重建自愈（x64 与 ARM64 通用，零性能开销）。[发布说明](docs/RELEASE-v1.20.8.md)。

Fixes the recurring 60-second `InvalidOperationException (0x80131509)` error dialog from `SourceMonitor.RefreshAsync` / `MainWindow.Tick` when WebView2 becomes invalid: adds `TryGetCoreWebView2()` and self-healing exception guards across refresh, login, wake, and idle-park paths so WebView2 silently marks `needsRecreate` and recovers without interrupting the user (x64 & ARM64, zero overhead). [Release notes](docs/RELEASE-v1.20.8.md).


## v1.20.7 · 2026-12-21

修复 ARM64 平台在灵动岛模式下因 `DropShadowEffect` / `BitmapCache` 触发 WPF `UCEERR_RENDERTHREADFAILURE (0x88980406)` 导致的无限「组件遇到错误」弹窗与退出崩溃问题（提前应用 `SoftwareOnly`、软渲染下剥离 `DropShadowEffect` 与 `BitmapCache` 并降至 20 FPS，x64 硬件渲染视觉保持不变）；同时为渲染线程失效新增一次性自动无感重启与防循环守卫。[发布说明](docs/RELEASE-v1.20.7.md)。

Fixes the ARM64 WPF `UCEERR_RENDERTHREADFAILURE (0x88980406)` render-thread failure and repeated component-error loop in Dynamic Island mode (applies `SoftwareOnly` before `base.OnStartup`, strips `DropShadowEffect` and `BitmapCache` under software rendering while capping Island halo animation at 20 FPS, leaving x64 hardware rendering visuals unchanged), and adds guarded one-shot automatic process recovery if the WPF render thread fails. [Release notes](docs/RELEASE-v1.20.7.md).


## v1.20.6 · 2026-12-19

优化未置顶状态下的任务栏可用性：窗口处于**未置顶**时，无论完整 / 紧凑 / 迷你 / 灵动岛哪种形态或任务栏进度条设置（含「仅主面板」与「关闭」），均始终保留 Windows 任务栏图标以便随时切回，切换置顶状态即时生效；同时为月度归档 `MonthlyArchiveService` 的 `File.Move` 增加瞬时文件锁重试。[发布说明](docs/RELEASE-v1.20.6.md)。

Keeps the Windows taskbar button visible whenever the window is **unpinned** (`Topmost == false`) across all display modes (Full, Compact, Mini, Dynamic Island) and taskbar progress modes (`auto`, `always`, `off`, where `off` only disables the progress overlay), updating immediately on pin toggle; also hardens `MonthlyArchiveService` `File.Move` with a short retry for transient Windows file locks. [Release notes](docs/RELEASE-v1.20.6.md).


## v1.20.5 · 2026-12-19

优化桌面灵动岛展开防误触交互：默认启用**悬停 2 秒自动展开**与**单击胶囊展开/收起抽屉**（`< 4px` 判定点击与拖拽无冲突，双击展开主面板），并在「设置 → 迷你与灵动岛」与灵动岛右键菜单提供「单击展开 / 悬停展开 / 延迟（0.5s–3s）」多选配置；同时在主页紧凑模型环、灵动岛抽屉模型环与洞察弹窗金额下方统一标示 **`T-1 · 89%`** 前日归因与覆盖率。[发布说明](docs/RELEASE-v1.20.5.md)。

Refines Dynamic Island drawer triggering to prevent accidental hover popups: defaults to **2s hover auto-expand** plus **click-to-toggle drawer** (`< 4px` click threshold preserving smooth dragging, double-click expands main panel), with multi-option toggles and `0.5s–3s` delay selector in both **Settings → Mini & Island** and the Island context menu; also labels prior-day model donut attribution cleanly as **`T-1 · 89%`** across home, Island drawer, and Model Insights. [Release notes](docs/RELEASE-v1.20.5.md).


## v1.20.4 · 2026-12-19

升级 60 FPS GPU 流光动效（灵动岛 12 点顺时针光圈彗星流光 + 端点头灯、完整/迷你模式阈值进度条流光，并移除迷你模式矩阵雨重复绿条），重绘宝石色圆角 `ModelDonutChart` 模型分布环，新增灵动岛 2 槽位「窄版」预设、菜单一键「动态效果」开关、设置页「迷你与灵动岛」实时预览页，并移除 `GlassBackdrop` `LayoutUpdated` 风暴与冗余设置页重建，大幅提升切换流畅度。[发布说明](docs/RELEASE-v1.20.4.md)。

Upgrades 60 FPS GPU shimmer animations (clockwise Dynamic Island halo comet + endpoint headlight, Full & Mini pacing bar shimmers, and removes the duplicate static Matrix line in Mini mode), redesigns `ModelDonutChart` with jewel-tone rounded-cap arcs and ambient bloom, adds 2-slot compact Island presets, 1-click Motion toggles in context menus, a live-preview `Mini & Island` Settings page, and UI-thread optimizations removing `GlassBackdrop` `LayoutUpdated` overhead. [Release notes](docs/RELEASE-v1.20.4.md).


## v1.20.3 · 2026-12-19

新增灵动岛 12 点方向顺时针皮肤同色光圈、默认 `$1,000` 参考阈值进度（已设自定义阈值时严格优先）、主/迷你/灵动岛三形态独立窗口位置记忆（含多屏负坐标）、Win32 `HWND_TOPMOST` 置顶加固与置顶/未置顶明确图标、灵动岛抽屉「迷你模式」快捷切换，并重构设置页「预算与阈值 / 通知与提醒」（中英文同步）及修复 `GlassButtonStyle` 圆角重影与按钮间距问题。[发布说明](docs/RELEASE-v1.20.3.md)。

Adds the clockwise 12-o'clock skin-harmonized Dynamic Island halo ring, default `$1,000` reference threshold pacing (strictly honoring custom thresholds), true per-mode window position memory across Main/Mini/Island (including negative multi-monitor coordinates), Win32 `HWND_TOPMOST` reinforcement with unmistakable Pinned/Unpinned icons, a `Mini` quick switch in the Island drawer, redesigned `Budget & limits` vs `Notifications` Settings pages (ZH/EN), and fixes for the `GlassButtonStyle` rounded-corner bleed bug. [Release notes](docs/RELEASE-v1.20.3.md).


## v1.20.2 · 2026-12-18

修复打开「设置 / 换肤」时因重复添加 `snippetStatus` 控件导致的崩溃问题并优化昼夜自动换肤下拉框可读性；同时将主面板首页顶部按钮精简为纯一键直达的 **`灵动岛 | 迷你 | 换肤`**（去掉首页下拉菜单，进入对应模式后所见即所得定制内容）。[发布说明](docs/RELEASE-v1.20.2.md)。

Fixes the crash when opening Settings or Skins caused by duplicate `snippetStatus` child insertion and improves contrast on the Day/Night auto-skin dropdowns; streamlines the main panel header into direct 1-click **`灵动岛 | 迷你 | 换肤`** buttons without a home dropdown. [Release notes](docs/RELEASE-v1.20.2.md).


## v1.20.1 · 2026-12-18

为灵动岛右键菜单补齐「检查更新 / 发现新版本」在线更新入口，并优化数字迷你模式到灵动岛的切换体验（悬停工具栏新增一键「灵动岛」按钮、迷你右键菜单置顶「切换至灵动岛」与「展开主面板」、精简 `指标 ▾` 冗余项）。[发布说明](docs/RELEASE-v1.20.1.md)。

Adds `Check for updates` / `Update available` to the Dynamic Island context menu and streamlines Mini-to-Island switching (adds a 1-click `灵动岛` button to the Mini hover bar, promotes `Switch to Dynamic Island` & `Expand main panel` to the top of the Mini right-click menu, and hides the redundant `Enter mini mode` item inside Mini mode). [Release notes](docs/RELEASE-v1.20.1.md).


## v1.20.0 · 2026-12-18

全面打磨灵动岛与极客体验：新增灵动岛专属「脉搏脉冲」增长动效、位置记忆与快捷阶段打点、任务空闲防呆提醒、AI 战报极客成就徽章与可切换趣味换算、近 7 天模型偏好变化、终端状态栏（PowerShell / Oh My Posh / Starship）一键复制片段、昼夜自动换肤，以及每日下班消耗微报。[发布说明](docs/RELEASE-v1.20.0.md)。

Polishes the Dynamic Island and geek workflows: adds Dynamic Island growth pulse pill & border flash, independent position memory & EdgeTuck guard, quick stage markers & idle-task reminder, AI Digest achievement badges & switchable fun equivalents, 7-day model share shift, one-click PowerShell / Oh My Posh / Starship prompt snippets, day/night auto-skin switching, and optional daily wrap-up recap notifications. [Release notes](docs/RELEASE-v1.20.0.md).


## v1.19.2 · 2026-12-18

升级灵动岛悬停抽屉为三段式迷你仪表盘：新增本月用量与预算节奏条、零额外 I/O 可点击迷你增长曲线卡片，以及可点击直达详情的 `86×86` 模型占比环形图与图例。[发布说明](docs/RELEASE-v1.19.2.md)。

Upgrades the Dynamic Island hover drawer into a 3-tier mini dashboard with monthly usage & budget pacing, a zero-extra-I/O clickable mini growth sparkline card, and an `86×86` model breakdown donut + clickable legend. [Release notes](docs/RELEASE-v1.19.2.md).


## v1.19.1 · 2026-12-18

新增灵动岛 3 槽位自定义显示（默认 `本月累计 · 今日增量 · 主力模型`）与独立专属右键菜单（含极简/默认/专注预设），升级任务栏预算进度条为 3 档智能模式（默认「仅主面板显示」，迷你与灵动岛模式下自动隐藏任务栏按钮），并将发布产物精简聚焦为 Windows `x64` 与 `ARM64`。[发布说明](docs/RELEASE-v1.19.1.md)。

Adds customizable 3-slot Dynamic Island display (defaulting to `Monthly total · Today · Top model`) with a dedicated context menu and presets, upgrades Windows taskbar budget progress to a 3-state smart mode (defaulting to Main Panel Only, auto-hiding in Mini and Island modes), and focuses CI/Release builds on Windows `x64` and `ARM64`. [Release notes](docs/RELEASE-v1.19.1.md).


## v1.19.0 · 2026-12-18

新增桌面灵动岛模式、Windows 任务栏预算进度条、本月 AI 战报 + 24 小时编程生物钟，重构防误触迷你菜单与精简三点菜单，默认皮肤切换为矩阵雨（Matrix），并集中修复唤醒误报、`.zip` 原子回滚、毛玻璃缓存、热力图阈值对齐、任务并发与渲染/CSV 性能问题。[完整介绍与截图](docs/RELEASE-v1.19.0.md)。

Adds Desktop Dynamic Island mode, default-on Windows taskbar budget progress, Monthly AI Digest with 24h coding rhythm & PNG export, mistake-proof mini submenus, streamlined three-dot menu, Matrix as the default skin, and reliability/performance fixes (wake-resume false alert, atomic `.zip` rollback, frosted-glass invalidation, heatmap gap parity, task concurrency, brush caching, $O(n)$ CSV export, and `win-x86` CI). [Full release notes & screenshots](docs/RELEASE-v1.19.0.md).


## v1.18.1 · 2026-12-18

新增双轨 `.zip` + `.exe` 发布与 `.zip` 优先在线自动更新：GitHub Release 同时发布 `CopilotPulse-{version}-{arch}.zip` 便携压缩包与 `.exe` 安装包；在线更新优先拉取 `.zip` 并通过 Zip-Slip 防护安全解压、校验版本与签名后覆盖程序目录（保留用户数据），找不到 `.zip` 时自动回退 `.exe`。[发布说明](docs/RELEASE-v1.18.1.md)。

Adds dual-track `.zip` + `.exe` releases and `.zip`-first in-app auto-updates: GitHub Releases now publish portable `CopilotPulse-{version}-{arch}.zip` archives alongside `.exe` installers; in-app updates prefer `.zip` with zip-slip protection, version/Authenticode verification, and safe in-place replacement (preserving user data), falling back to `.exe` when needed. [Release notes](docs/RELEASE-v1.18.1.md).


## v1.18.0 · 2026-12-18

适配新版 GitHub Copilot Consumption 数据源页面，新增模型分类 Cost 矢量环形图与 Proxima 账户支持：支持新版页面标题与异步加载等待、`Proxima account` 紫色徽章与 `Shared/Dedicated Proxima stamp`；主面板（紧凑/完整模式）新增左环右表「模型构成」玻璃卡片（悬停扇区高亮、点击直达详情、可配置开关）；用量预估窗口新增「模型分布」标签页（`168×168` 矢量环形图、实时 vs 前日归因差额、去重历史快照日变化、PNG 导出）；迷你模式新增「主力模型」副指标、`status-summary.json` 扩展模型字段，并新增 Windows `x86` 安装包构建与发布（`x64 / x86 / ARM64`）。[完整介绍与截图](docs/RELEASE-v1.18.0.md)。

Adapts to the redesigned GitHub Copilot Consumption source page and adds model-category cost donut visualizations and Proxima account support: resilient parsing + async model-card wait, `PROXIMA` badge with stamp subtitle, compact & full main-panel left-donut/right-legend Model Breakdown card, Insights Models tab with live vs prior-day delta and deduplicated history snapshots, PNG report export, Mini Top Model secondary metric, `status-summary.json` model fields, and `x86 / x64 / ARM64` Windows installers. [Full release notes & screenshots](docs/RELEASE-v1.18.0.md).


## v1.17.1 · 2026-12-09

聚焦日常实用性与功耗优化：未开启警告时隐藏无配额干扰文案、完整面板默认折叠零用量（`$0.00`）企业账户并按消费降序展示、金额阈值下新增预算时间节奏条与剩余日均可用额、迷你模式新增 1 小时消耗速率（`$/h`）与快捷任务启停/打点菜单；设置新增 10/15/30/60 分钟短时突增告警、脱敏 `status-summary.json` 导出及 `https://`/`http://localhost` Webhook 通知（含测试按钮）；计量记录新增按任务名称汇总统计表；新增锁屏/睡眠自动停动画与暂停采样、主卡片无变化跳过重绘及 `BitmapCache`、以及可选的后台 WebView2 空闲冷休眠。[完整介绍与截图](docs/RELEASE-v1.17.1.md)。

Focuses on day-to-day polish, insights, and power savings: hides missing-quota clutter when warnings are off, collapses zero-usage (`$0.00`) enterprise cards while sorting active spend first, adds a budget time-pacing bar with remaining daily allowance, adds a 1-hour burn rate (`$/h`) secondary mini metric and mini quick task actions, adds 10/15/30/60-minute short-term spend spike alerts, sanitized `status-summary.json` export, `https://`/`http://localhost` JSON POST webhooks with test delivery, task aggregation by template name, lock/sleep throttling, unchanged-card skip caching, and optional background WebView2 cold-sleep. [Full release notes & screenshots](docs/RELEASE-v1.17.1.md).


## v1.16.0 · 2026-12-09

围绕数据可靠性、性能功耗、XAML/MVVM 架构、测试与自动化发布全面重构：偏好/状态原子写入与增量目录迁移、`extract-consumption.js` 结构化 DOM/ARIA 解析回退、WebView2 指数退避恢复与脱敏错误日志；时间窗历史/采样查询、按需定时器与冻结缓存；版本统一至 `Directory.Build.props`；独立窗口 XAML + MVVM 化与标准 `.resx` 多语言资源；新增 35 项 xUnit 单元测试（及 18 项 Node 解析测试）、Authenticode 策略校验与 GitHub Actions Windows CI / 双架构自动化 Release。[发布说明](docs/RELEASE-v1.16.0.md)。

Comprehensive reliability, performance, architecture, and release-automation upgrade: atomic writes and incremental migration, structured DOM/ARIA fallback parser in `extract-consumption.js`, exponential-backoff WebView2 recovery, redacted error logs, time-windowed history/sampling reads, on-demand timers, unified versioning in `Directory.Build.props`, XAML + MVVM sub-windows with `.resx` localization, 35 xUnit + 18 Node parser tests, Authenticode policy verification, and automated Windows CI / dual-architecture Releases. [Release notes](docs/RELEASE-v1.16.0.md).


## v1.15.1 · 2026-11-29

修复 Windows ARM64 上 WebView2 频繁异常与缓存数据长期不刷新的问题：ARM64 默认保留嵌入式 WebView2，改用稳定的软件渲染、受控浏览器进程和空闲页挂起策略；登录入口不再因已有缓存被跳过，数据页恢复后可重新同步。同步优化矩阵皮肤资源加载、渲染缓存和托盘更新，降低空闲内存与重复界面工作。[发布说明 / Release notes](docs/RELEASE-v1.15.1.md)。

Fixes ARM64 WebView2 crashes and stale cached-data refreshes. Embedded WebView2 remains enabled by default with stable software rendering, serialized navigation and low-memory idle parking; login opens even when cached data exists. Matrix assets, render caches and tray updates are also tightened to reduce idle memory. [Release notes](docs/RELEASE-v1.15.1.md).


## v1.15.0 · 2026-11-16

原生 Windows ARM64 / x64 双架构安装包与在线更新自动切换原生 ARM64；`TieredPGO`、冻结渲染缓存、电源感知自适应帧率（最小化/失焦 `0 FPS`、电池与节电限帧）与后台 WebView2 低内存模式；一键左右贴边收纳（24 DIP 可交互裁剪边条、拖动保护、32 DIP 吸附、一键回中恢复）、可见用量增长脉冲与非计费预览、四种桌面显示预设、数据新鲜度状态外框、开机自启与分类设置整理。[完整介绍与截图](docs/RELEASE-v1.15.0.md) · [1.12.0 后全部更新](docs/UPDATES-SINCE-v1.12.0.md)。

Native `win-arm64` and `win-x64` installers with automatic emulated-x64 to native-ARM64 in-app upgrades, `TieredPGO`, frozen render caches, power-aware FPS pacing, idle WebView2 low-memory target, immediate edge tuck & center recovery, visible growth pulse preview, desktop display presets, data freshness frame, and launch at Windows sign-in. [Full release notes](docs/RELEASE-v1.15.0.md).


## v1.14.0 · 2026-10-23

延迟结算、迷你独立双指标、任务模板与阶段标记、每日热力图、月度归档、金额保护、桌面收纳与锁定、增长脉冲、更新说明卡。[详细内容及 1.12.0 后完整回顾](docs/UPDATES-SINCE-v1.12.0.md)。正式版支持在线更新至 v1.14.0。任务记录保存增加短暂文件占用重试，最终失败保留旧记录。


## 1.13.1：计量与外观整理 / Measurement and interface refinement

- 包含 1.13.0 的任务备注、采样健康、导出、通知、快捷操作和图表功能。
- 统一“任务计量 / 计量记录 / 迷你显示任务增量”；未开始任务禁用迷你增量，结束后立即恢复月度 Overall。
- 用量预估缩为独立小窗口，仅以 Overall 本月累计按 UTC 月均速度推算；优先读取金额提醒阈值，不再依赖历史文件或分账户。
- 移除区间对比和预估内的连接操作；连接诊断从主菜单独立打开。
- 关于、在线更新、任务命名套用当前皮肤和玻璃按钮，更新仓库下拉适配深色；更新中英文说明与矩阵截图。
- Retain prior task notes, health, exports, alerts, shortcuts and interactive charts.
- Disable mini task delta without an active measurement; restore monthly Overall immediately on ending.
- Simplify forecasts to Overall UTC monthly average and prioritize configured amount thresholds. Remove comparison and move diagnostics into a standalone window.
- Theme About, Update and task naming consistently; refresh bilingual documentation and Matrix screenshots.
- [完整介绍 / Full release notes](docs/RELEASE-v1.13.1.md).


## 1.13.0：任务观察与用量预估 / Task observations and usage forecasts

- 命名任务、采样健康、持久化任务记录、匿名 CSV / JSON、摘要与 PNG；迷你任务增量由主界面手动选择，默认月度累计。
- 双任务对比、用量预估、UTC 重置本地显示；无上限不假定金额配额，延迟和不足数据暂停预测。
- 冷却与免打扰、静默、重置 / 中断 / 恢复通知；可选全局快捷键、托盘用量、多显示器位置与窗口拖动。
- 图表悬停 / 固定 / 缩放 / 框选 / 边界和异常标记，连接诊断与隐私过滤报告。
- 四个等大毛玻璃按钮、高清圆角图标、宽版分类设置与合并皮肤页；历史窗口保持实色，移除公开演示入口。
- 矩阵雨改为单帧合成，复用毛玻璃背景，减少窗口切换卡顿；测试程序缺少参数时输出用法而非崩溃。
- Add named tasks, sampling health, saved task records, anonymous CSV / JSON, summaries and PNG reports; mini task delta is opt-in.
- Add task comparison, usage forecasts with localized UTC reset times, notification controls, optional global shortcuts, tray usage, interactive charts and privacy-filtered diagnostics.
- Refresh glass buttons, rounded high-resolution icon and categorized Settings with integrated skins; retain opaque history windows and remove public demo entry.
- Composite Matrix rain into one frame and share frosted surfaces to reduce long rendering stalls. Add test-runner argument validation.
- Screenshots, workflows and limitations: [中文 / English](docs/RELEASE-v1.13.0.md).
## 1.12.0：记录区间增量 / Recorded period delta

- 新增单次任务用量观察场景：任务前增加记录点，待首个成功采样后运行任务，源页面更新后查看增量；数据可能延迟，包含并行用量，不代表精确单任务账单。
- 主界面增加“增加记录点 / 删除记录点”，历史趋势下新增独立“记录区间增量”卡片及图表，支持总用量、单个账户、累计增量和单次采样变化。
- 点击时建立计量起点，刷新成功后保存采样；首个有效读数从零开始。记录点与采样重启、升级保留，删除记录点不删除历史。
- 设置支持输入本机时间自定义起点，按系统时区转换并保存 UTC；跨月按各 UTC 配额月实际观测变化累加，缺失或不可比数据明确提示，不推算漏采用量。
- 迷你模式恢复先前的紧凑或完整模式，重启保留选择；修正负向采样变化图表裁切。
- Observe a single task: add a point, wait for the first successful sample, run the task, then inspect the delta after the source updates. Source latency and concurrent usage apply; this is not precise per-task billing.
- Add or delete a record point directly on the widget. A separate card and chart show total/per-account cumulative delta and individual sample changes.
- Successful samples and the record point persist across restarts and upgrades. The first valid sample starts at zero; deleting the point preserves history.
- Custom local start times are converted to UTC. Cross-month totals sum observed within-month changes only; missing or incompatible data is explained without estimating unseen usage.
- Leaving mini mode restores the previous compact/full layout. Negative sample changes render without clipping.
- Validation: 130 history/settings/update checks and isolated UI checks for mode restoration, persistence, independent recording charts and sample retention.

## 1.11.2：版本识别修复与一键更新 / Version fix and one-click updates

- 修复 1.11.1 的显示与更新比较仍写死为 1.11.0：统一读取实际程序集版本，避免升级后重复提示。
- 一键自动检查、下载、SHA256 校验、静默安装和客户端重启；安装后核对目标版本，失败提示并保留重试入口。
- Corrects the hardcoded 1.11.0 version in 1.11.1. Display and comparisons now use the running assembly.
- Update and restart completes download, verification, silent installation and restart in one click; the helper verifies the installed version.


## 1.11.1：更醒目的用量警告

- 完整和紧凑面板在金额下方显示固定琥珀色警告条、警告图标、标题与高对比正文，避免警告混入皮肤背景。达到阈值时主面板进度及迷你进度采用琥珀色，迷你增加警告标识。
- 修正内存示例趋势：从 UTC 月初零金额增长到 $1,234.56，与示例主卡片一致；更新阈值截图及通知示意。真实历史计算和记录不变。

## 1.11.0：自动更新与关于

- 每小时检查正式版本，新版本提醒按钮显示在“迷你”左侧。首次发现时间保存到本机，跨重启继续计时；未打开提醒满 48 小时后自动安装并重启客户端。
- 后台预下载并校验 SHA256，通过安装目录外的独立更新进程等待客户端退出，再运行按用户安装程序并重新打开。检查或校验失败不会启动安装。
- 三个点和托盘菜单新增“关于”，显示作者、项目链接、本地版本、云端最新正式版、检查时间及更新入口，支持中英文。查询失败明确显示无法检查。
- 保留七种数字字体选项、设置预览及主界面、迷你和账户金额即时切换。更新保留历史、登录与偏好设置。

## 1.10.0：在线更新、阈值进度与数字字体

- 设置和主菜单新增在线更新窗口，支持选择个人 / EMU 仓库、检查正式版本、下载、SHA256 校验、点击安装。默认从个人公开仓库检查和下载，无需 GitHub 登录；EMU 私有镜像可使用本机已有 GitHub CLI 登录，不内置访问令牌。
- 主卡片和迷你模式持续显示阈值进度；金额模式按本月合计 / 金额阈值计算，配额模式显示最高账户用量比例与警告线。账户没有数字限额时明确显示不可计算。
- 新增跟随皮肤及六种数字字体，应用到总额、迷你金额和账户金额，即时生效并保存。跟随皮肤保留液晶、像素及辉光管数字效果。
- 更新保留本机历史、偏好设置和 WebView2 登录状态。

## 1.9.9：偏好设置、中英文与用量警告

- 新增独立偏好设置窗口，主卡片 ⋯、迷你框右键及托盘菜单均可进入。
- 中英文切换覆盖主卡片、历史图表、换肤与菜单；选择立即生效并保存。
- 刷新间隔扩展为 15/30/60/120/300/600 秒；皮肤动画帧率为 10/15/20/30/60 FPS，默认 20。
- 新增可选用量警告，支持各账户数字配额百分比或本月合计 USD 金额；阈值验证后保存，成功同步触发系统通知，卡片同时显示提示。未知限额不计算百分比。本次运行中按 UTC 月份和阈值去重，重启可再次提醒。
- 设置显示 Windows 系统时区、UTC 偏移及下次 UTC 月初重置对应的本机时间；运行中检测时区变化，保留本机午夜“今天”和 UTC 配额月份计算。
- 扩展主窗口、历史、换肤和设置窗口拖动区域，保留按钮、滑块、输入框及图表交互。
- 提供用量网页、使用文档及 EMU 项目链接，修正深色设置窗口的勾选项文字颜色。
- 验证：79 项历史/设置逻辑检查，27 项隔离界面检查，安装包安装、升级与卸载保留数据检查。

## 1.9.8：UTC 配额月份与历史月份选择

配额月按 UTC 每月 1 日 00:00 划分；中国时区对应 08:00，今天仍按本机自然日。旧记录按采样时间判定月份，原始历史不改写。本月净变化排除本机凌晨尚未重置的上月读数。用“月份 ▾”替代“全部”，列出已保存月份，选择重启后保留，主卡片趋势与净增长同步。新增首次连接的三步图文，说明点击登录、验证自己的账户和等待自动同步。通过 69 项检查及本机历史只读回放。


## 1.9.7：修复七天和本月净变化显示横线

零金额企业加入或移出不会改变总用量比较口径，曲线及区间净变化继续计算。仍按完整企业名称和登录名区分账户，非零金额企业加入或移出、跨月及记录不足时不强算，并显示具体原因。负净变化增加源页面归零或金额修正提示；历史文件不改写。通过 60 项检查，包括本机保存历史的五个区间只读回放。

## 1.9.6：主界面显示区间净增长

历史趋势卡片新增一行小字，显示所选时间区间总用量的净增长，与小曲线使用相同记录和计算口径。新采样、切换区间及每分钟的时间更新同步刷新；记录不足、跨月重置或账户集合变化时显示 —。保留负增长与皮肤配色。

## 1.9.5：今天的用量趋势

历史图表新增“今天”，按本机时区从当天 00:00 到当前时间筛选记录，并固定横轴为这一时间区间。没有采集的时段留空，不补造午夜金额；累计用量和单次变化沿用现有统计口径。跨午夜后自动切换日期，选择重启后恢复，主窗口迷你趋势同步使用这一范围。夏令时切换日使用午夜实际对应的时区偏移。窄窗口的筛选按钮与时间说明分行显示。

当前版本：**1.9.9**。提供按用户安装的 Windows x64 安装包，保留 C「用量刻度」图标和全部动态皮肤。

一个 Windows 桌面用量小组件，读取你登录后的 [Copilot Consumption 页面](https://copilot.github.microsoft.com/?section=limits&tab=consumption)，展示本月内部 USD 总额，以及每个企业的金额、已用百分比和 Monthly limit。

## 使用

1. 打开发布文件夹里的 `CopilotPulse.exe`。
2. 首次使用点击“连接 Microsoft 账户”，在官方页面完成企业登录和 MFA。登录后会自动读取 Consumption 页面。
3. 登录窗口可以关闭；组件继续在后台同步。右下角 ↗ 可随时重新打开原页面或登录。

默认每 **60 秒**重新读取页面，可在右上角 `…` 中改成 30 秒或 5 分钟。显示值与源页面一致；源系统自身的统计延迟不会因组件刷新而消失。

- 拖动顶部空白处：移动窗口，退出时记住位置。
- 图钉：切换始终置顶。
- `…`：紧凑模式、刷新频率、暂停自动刷新、系统浏览器入口、退出。
- 顶部减号：收起到系统托盘；双击托盘图标恢复。
- 右下角刷新：立即同步。
- 退出：设置菜单或托盘菜单中的“退出”。

## 数据和登录

组件通过 Microsoft Edge WebView2 打开指定页面，读取页面上可见的 Consumption 文本。只读此用量页面，不申请 Graph/GitHub API token，不调用计费写入接口。登录、MFA、访问策略都由网站和 WebView2 正常处理。

用量、偏好、皮肤和历史统一保存在 `%USERPROFILE%\Documents\Codex\CopilotPulse-data`。WebView2 登录配置继续保存在原本的本机登录目录。不会导出、复制现有浏览器的 Cookie，也不会把用量上传到其他服务。WebView2 会正常保存本组件的登录会话；不保存用户输入的密码。组件不会添加开机启动项。

无法刷新时保留上次成功数据并提示；首次未登录时不显示示例金额。页面字段缺失、账户数不完整或总额与账户金额不符时，本次结果不会覆盖缓存。月份标签对应最近一次成功采集时间，旧月份数据仍会保留原月份和更新时间。

Monthly limit 是页面给出的使用上限，不是预算；组件不会把它解释为预算。

## 运行环境

Windows 10（1809 或更新）/11 x64、Microsoft Edge WebView2 Runtime。1.9.6 安装包自带 .NET 8 Desktop Runtime；安装时检查 WebView2，缺少时运行随包附带的微软官方引导程序（该步骤需要联网）。需要能正常访问 Microsoft 企业登录和 Copilot 内部页面的网络环境。

如果访问策略不允许嵌入式 WebView2 登录，组件会停留在官方登录页面，不能绕过该策略。页面布局变更也可能需要更新 `extract-consumption.js`。

## 构建和验证

```powershell
dotnet publish .\CopilotPulse.csproj -c Release -r win-x64 --self-contained false -o .\publish
node --test .\tests\parser.test.cjs
```

开发辅助模式（示例和自检不覆盖真实用量缓存）：

```powershell
.\CopilotPulse.exe --demo
.\CopilotPulse.exe --demo --capture C:\path\preview.png
.\CopilotPulse.exe --smoke
.\CopilotPulse.exe --login
```

`--demo` 明确显示“示例预览”标识，使用虚构账号和金额，仅用于检查外观。`--smoke` 启动 WebView2 进行一次连接检查，在当前目录生成不含身份和令牌的 `smoke-result.json`，随后退出。

技术：.NET 8 WPF 原生悬浮窗 + Microsoft.Web.WebView2；所有界面资源在本地，没有远程字体、分析或遥测代码。

## 1.1：深色菜单与 Windows 账户 SSO

主菜单、刷新间隔子菜单、工具提示和系统托盘菜单现在使用统一深色配色。背景、正文、选中、勾选、箭头、分隔线和禁用状态都显式绘制，不再混用系统浅色菜单模板。

组件启用 WebView2 的 `AllowSingleSignOnUsingOSPrimaryAccount`。系统通过 Windows 主账户与 PRT 完成支持的 SSO；组件本身不读取、导出或保存 PRT。

1.1 通过 Windows 的公开身份接口取得当前用户 UPN，并仅在本网站的 Microsoft Entra 授权请求中补充标准 `login_hint`，减少重复选择账户。只允许本网站已有的 client_id 和回调地址；网站已设置 login_hint 或 prompt 时保持原样，state、nonce 和其他认证参数不变。账户提示不等于令牌，也不能绕过 MFA 或条件访问要求。

“在系统浏览器打开页面”使用 Windows 默认浏览器及其自身的 SSO/登录会话查看原页面。数据采集仍在独立 WebView2 中进行；默认浏览器的 Cookie 不会被导入组件。要从浏览器页面持续向组件供数，需要另做浏览器扩展或使用该网站正式支持的接口。

官方说明：
- https://learn.microsoft.com/en-us/dotnet/api/microsoft.web.webview2.core.corewebview2environmentoptions.allowsinglesignonusingosprimaryaccount
- https://learn.microsoft.com/en-us/entra/identity/devices/concept-primary-refresh-token

附加检查：

```powershell
dotnet run --project .\tests\SsoPolicy\SsoPolicy.csproj
.\CopilotPulse.exe --review-menus C:\path\menu-preview
.\CopilotPulse.exe --sso-check C:\path\new-empty-profile
```

SSO 自检应使用新建的专用空目录，不要指定个人浏览器或正常运行组件的配置目录。结果仅记录状态标志，不包含 UPN、Cookie 或令牌。
## 1.2：用量历史与变化图表

点击组件中的“历史趋势”卡片，或者设置/托盘菜单里的“用量历史”，即可打开独立图表窗口。图表支持最近 24 小时、7 天和本月；可选择总用量或单个企业，切换累计折线和单次变化柱状图，鼠标悬停查看精确时间、金额及变化。

每次成功刷新都会记录一个真实样本，包括金额没有变化的刷新。启用本版本时会保留旧版缓存中的最后一次真实读数作为起点；启用前未采集的历史不会补造。退出期间不采集，重启后继续追加。

记录位于 `%USERPROFILE%\Documents\Codex\CopilotPulse-data\history\YYYY-MM.jsonl`，按月追加，不会自动删除旧记录。单次变化只在同月、账户可比且采样间隔较短时计算。较长中断、跨月重置和企业集合变化会分段；金额回调保留负数。区间净变化是同月可比首末读数之差，可能覆盖采样中断，不代表只在在线期间发生的变化。

所有历史只保存在本机；图表随成功刷新更新。记录数不足时显示空状态或单点，不生成假曲线。读写异常会提示，已有日志保留，单条不完整记录不会导致其他历史被丢弃。历史图表中的月份来源与组件一致，按采集时页面展示的当月数据记录。

验证：

```powershell
dotnet run --project .\tests\HistoryTests\HistoryTests.csproj -- C:\path\history-tests
.\CopilotPulse.exe --review-history C:\path\history-preview
.\CopilotPulse.exe --history
```

`--review-history` 使用标注为示例的内存数据，验证折线、柱状图、断线、金额修正、空记录和单点显示，不写入真实历史。
## 1.3：巴依老爷图片背景

使用用户提供的图片作为组件和历史窗口背景。素材已在本地去掉左侧文字并裁去外侧白边，圆角外侧透明，保留人物及帽子细节。无需在线图片服务；处理后的 PNG 已嵌入程序资源，移动程序文件夹后仍可使用。

背景按窗口比例取景，兼容普通和紧凑模式，并加深色遮罩保护数据可读性。图表绘图区保持深色底。1.4 起，在顶部“换肤”选择“巴依老爷”或纯色皮肤，选择会保存在本机。

此次改动仅涉及外观，不改变登录方式、自动刷新或历史记录位置。
## 1.4：换肤与自定义背景

点击组件顶部“换肤”，或者右上角菜单 →“换肤”打开选择面板。托盘也有“换肤与背景…”入口。

内置深海蓝、曜石黑、松林绿、暮光紫和巴依老爷五种皮肤；卡片、文字、图表、菜单和托盘同步配色。选择立即生效，偏好自动保存，重启后恢复。旧版图片开关会迁移为对应的巴依老爷或深海蓝皮肤。

“选择图片…”支持本机 PNG、JPG、BMP，单文件不超过 25 MB。图片会在本机解码、按需缩小并保存为独立 PNG 副本，原文件不被修改；可调照片遮罩、水平与垂直取景。内置图片和自定义图片分别记住取景位置。无效图片不会替换当前选择。

自定义图片副本位于 `%USERPROFILE%\Documents\Codex\CopilotPulse-data\skins`，选择及参数位于同目录上一级的 `preferences.json`。缺失或损坏的自定义图片会退回深色底并在换肤面板提示重新选择。重新导入相同图片会复用或修复对应副本。

运行 `CopilotPulse.exe --skins` 可直接打开换肤面板。开发验证 `--review-skins C:\path\skin-preview` 会在独立示例模式中检查旧设置迁移、图片导入、异常恢复和全部皮肤显示，不改动真实登录或历史。
## 1.5：修复重启后历史看似丢失

Windows 在 Codex 启动环境中会将旧 AppData 文件路径重定向到 Codex 包目录，普通桌面启动则读写另一份本地文件，导致两种启动方式显示不同历史。

现在用量、设置、皮肤和历史固定存放于 `%USERPROFILE%\Documents\Codex\CopilotPulse-data`。每次正常启动都会扫描旧的 AppData 位置与 Codex 包的 LocalCache 位置，按采样时间去重合并。原目录不删除；如果合并需要改写现有目标日志，会先备份到统一目录中的 `migration-backups`。首次恢复有新记录时自动打开历史窗口。

图表默认显示本月，新增“全部”范围，并保存所选范围及累计/单次变化模式；组件迷你趋势与历史窗口使用相同范围。窗口右上角“历史文件夹”可打开实际存储目录。WebView2 登录配置不参与历史迁移。
## 1.6：迷你数字框与动态皮肤

显示模式新增“迷你数字”，窗口约 244×112 个 Windows 逻辑像素，以本月总金额为主体。拖动数字框移动，双击展开，右键打开模式、换肤、刷新和历史菜单；鼠标移入后出现快捷按钮。模式和动效选择会保存，紧凑和完整模式继续保留。

新增掌上液晶（七段数字）、霓虹协议（赛博朋克扫光）、绿磷终端（CRT 点阵扫描）、琥珀辉光（玻璃数字管）、极光玻璃（流动光晕）、像素街机（像素字和星点）、电子墨水（纸张质感、静态）七套皮肤。原有皮肤、自定义背景同样支持迷你模式。皮肤改变数字字形、边框和纹理，并应用到完整界面和历史窗口。

动画以 20 FPS 为上限；隐藏到托盘或对应视图不可见时停止。右键“减少动态效果”或换肤面板的动态效果开关可关闭，Windows 的减少动画设置也会被尊重。数字更新时只做轻微光效，显示值始终是实际金额，不滚动生成中间数值。缓存、离线和登录状态用小字及状态点提示，悬停查看更新时间。

启动选项：`--mini` 直接使用迷你模式；`--skin cyber` 选择皮肤。`--review-mini <目录>` 使用隔离示例数据验证全部样式、窗口尺寸、金额格式、缓存状态和动画停止，并生成渲染帧，不写入真实历史。

## 1.7：动态皮肤实验室

新增全息雷达（旋转扫掠、回波光点）、机甲 HUD（反向环轨、能量灯带）、落日合成波（条纹落日、纵深网格）、星际穿梭（向外飞行的星流）、等离子流（双色光带、追光粒子）、矩阵雨（滚动字符瀑布）。霓虹协议增加电路追光和双向扫描。现在共有 18 套内置皮肤，并保留自定义图片。

右键 → 换肤 →「皮肤预览与图片设置…」打开面板，顶部实时预览使用明确标注的示例金额。特效强度可调 35%–150%，动画速度可调 0.50×–1.50×；选择立即生效，写入统一数据目录的 `preferences.json`，重启恢复。静态皮肤保留静态外观。

所有动效使用本地矢量绘制，最多 20 FPS。关闭动态效果、Windows 关闭动画或开启高对比度时冻结动画；组件收起、预览窗口隐藏或关闭时停止对应计时器。金额始终直接显示实际读数，装饰特效不改变数值。数据位置、自动刷新和登录方式沿用 1.5/1.6。

皮肤启动参数：`--skin radar`、`--skin mecha`、`--skin synthwave`、`--skin warp`、`--skin plasma`、`--skin matrix`。

1.7 的 `--review-mini <目录>` 增加强度/速度边界、旧配置默认值、偏好往返序列化、实时预览停止、静态像素一致性、速度相位与新皮肤渲染检查；生成每套动效的 48 帧预览。

## 1.8：极客风格

新增极客终端（黑白等宽字、呼吸光标）、琥珀工作站（七段数码、单色扫描）、矢量示波器（绿色点网、李萨如磷光轨迹）、调试面板（代码行号、选中行、插入光标）。迷你数字框使用各自布局；完整界面和历史窗口同步使用配色、字体和细边框。共 22 套内置皮肤，保留自定义图片。

右键 → 换肤，即可选择。新皮肤在预览列表顶部，沿用强度、速度与减少动画设置。底部显示真实同步状态和最近成功采样时间；离线标为 `CACHED / STALE`，待连接时显示破折号，示例预览明确标注 `EXAMPLE`。光标和标有 `VECTOR FX` 的矢量轨迹属于装饰，金额与历史由真实采样驱动。

启动参数：`--skin shell`、`--skin amber`、`--skin scope`、`--skin debug`。负数在琥珀皮肤下切换为等宽文字，完整保留金额符号。

1.8.1：矩阵雨迷你模式从 18 列增加到 28 列，完整模式从 27 列增加到 42 列；拖尾从 10 个字符增至 16/20 个，较高窗口中连续铺满字符流。保留金额区域遮罩，沿用特效强度、速度与减少动画设置。

## 1.9：GPT Image 2.5 美术更新

矩阵皮肤升级为「矩阵雨 · 精工」。使用用户指定的 Azure `gpt-image-2.5-flare` 与 `gpt-image-2.5-sunburst` 各生成一张高质量素材，再在本地处理为迷你、竖版与宽版背景。深色金属、曜石面板和翡翠微光与原有加密字符雨组合，迷你框新增真实同步状态和更新时间，完整界面调整留白与企业卡片圆角，历史窗口使用配套宽版背景。

素材已嵌入程序，运行时不调用图像服务、不保存或使用 API Key。金额、状态、图表和动画仍由 WPF 渲染，生成图片中没有财务数据。完整提示词与素材来源见 `Assets/MATRIX-ART.md`，处理后文件和哈希见 `Assets/matrix-art-provenance.json`。

1.9.1：桌面图标由 GPT Image 2.5 Sunburst 生成，保留原始 PNG，并导出透明背景、多尺寸 ICO；来源与提示词见 `Assets/GPT-ICON.md`。矩阵雨使用片假名（部分镜像）、拉丁字母、数字与符号，字符随时间缓慢变化，亮色头部和绿光拖尾连续下落。字形只在首次加载时构建并缓存，保留动画开关、速度和强度控制，真实金额不参与字符变换。

1.9.2：桌面快捷方式、EXE、各窗口和系统托盘统一为用户选择的 C「用量刻度」图标。托盘直接加载嵌入图标，避免沿用旧版 EXE 图标缓存。

1.9.3：兼容数据源将月度限额金额改为 `Standard` 方案标签的页面变化，恢复用量刷新。该标签原样显示，具体美元限额保存为 null，不推断为零或无限额；仍检查企业数量、金额合计及每个账户的完整性。旧缓存中的数字限额继续兼容。只读 `--smoke` 诊断增加解析失败原因与固定页面标签，不采集凭据。

## 1.9.4：可分享安装包

将 `CopilotPulse-Setup-1.9.4-x64.exe` 发给同事，双击即可按当前用户安装，无需管理员权限。默认安装到 `%LOCALAPPDATA%\Programs\CopilotPulse`，创建开始菜单入口，可选创建桌面快捷方式；不会添加开机启动项。通过 Windows“已安装的应用”卸载，升级及卸载保留历史、设置和本机登录配置。升级前从托盘退出组件。

默认尝试使用接收者当前 Windows 主账号进行 SSO，并在可取得企业 UPN 时提供账户提示。已保存的本机 WebView2 会话也可能决定当前登录账号；Windows 登录为个人/本地账号、多账号、MFA 或条件访问要求时，可能需要点击“连接 Microsoft 账户”手动完成企业登录。不是所有 corp 账号都有此内部站点权限，不能保证静默登录。安装包不包含制作者的登录会话、真实用量、历史或 API Key。

安装源码位于 `installer/CopilotPulse.iss`，重复构建使用 `installer/Build-Installer.ps1 -CompilerPath <ISCC.exe> -WebViewBootstrapper <MicrosoftEdgeWebview2Setup.exe>`。编译器使用 Inno Setup 6.7.3，WebView2 引导程序必须有有效的 Microsoft 签名。
