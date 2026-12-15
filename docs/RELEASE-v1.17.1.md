# v1.17.1 · 预算节奏、短时突增告警与省电性能升级 / Budget pacing, spike alerts & power optimizations

> 2026-12-09 · [下载安装包 / Download](https://github.com/andylu1988/copilot-pulse/releases/tag/v1.17.1) · 提供 `win-x64` 与 `win-arm64` 原生安装包，支持客户端按架构自动升级 / Dual `win-x64` & `win-arm64` installers with architecture-aware auto updates.

---

## v1.17.1：更清爽的面板、更及时的新增洞察与更低功耗

**v1.17.1 已发布。** 在 [v1.16.0](RELEASE-v1.16.0.md) 完成底层可靠性与自动化发布升级的基础上，v1.17.1 聚焦日常使用频率最高的面板信息降噪、预算节奏把控、任务模板聚合、短时突增告警、外部工具集成以及 Windows 锁屏/睡眠深度省电。以下截图均由当前 v1.17.1 实际 WPF 控件结合 Matrix 皮肤与隔离虚构数据渲染。

![v1.17.1 更新说明卡](screenshots/v1.17.1/whats-new-matrix.png)

### 1. 界面精简与零用量企业折叠

- **无警告时隐藏无效配额杂音**：当数据源账户为 `Standard` 等未暴露具体美元限额、且尚未启用警告时，主卡片和迷你面板不再反复提示“页面未提供具体配额”，保持面板清爽；仅当主动开启百分比警告且无法计算时，才提示切换为金额阈值。
- **自动折叠零用量（`$0.00`）企业账户**：完整面板将消费大于 `$0.00` 的活跃账户按消费额从高到低排在前方，其余零用量企业账户自动收纳到「展开其余 N 个零用量账户 · $0.00 ▾」按钮下（支持在「设置 → 外观」关闭，并在隐藏金额隐私模式下自动脱敏为 `••••`）。

![完整面板：隐藏无配额杂音并折叠零用量账户](screenshots/v1.17.1/v117-full-collapse-zero-zh-CN.png)

### 2. 预算时间节奏条、1 小时消耗速率与迷你快捷操作

- **预算时间节奏条（Pacing Bar）**：开启「金额阈值（USD）」后，主面板在金额下方显示消耗进度条与一条白色「本月 UTC 已过时间百分比」参考标线，一目了然地判断当前花销属于「低于时间进度 / 节奏均衡 / 消耗偏快 / 已超出参考金额」，并实时换算本月剩余日均可用额度；「用量预估」窗口同步展示对应节奏数据。
- **迷你 1 小时实时消耗速率（`$/h`）**：迷你双指标的副指标新增「消耗速率（`$/h`）」，基于当前 UTC 配额月内最近 1 小时的实际观测变化自动换算小时速率（开启隐藏金额保护时自动遮罩为 `••••`）。
- **迷你右键快捷启停与阶段标记**：无需切回大面板，在迷你框右键菜单即可直接触发「开始任务计量 / 结束并保存计量」，活跃任务期间还可直接「添加阶段标记…」。

![紧凑面板：预算时间节奏条与剩余日均](screenshots/v1.17.1/v117-compact-pacing-zh-CN.png)

![用量预估：同步展示时间节奏与剩余日均可用额](screenshots/v1.17.1/v117-forecast-pacing-zh-CN.png)

![迷你双指标：近 1 小时实时消耗速率 $/h](screenshots/v1.17.1/v117-mini-rate-zh-CN.png)

![迷你右键菜单：支持快捷启停计量与添加阶段标记](screenshots/v1.17.1/v117-mini-menu-zh-CN.png)

### 3. 任务模板按名称汇总统计

- 在「计量记录」窗口底部新增可折叠的「按任务名称汇总统计 ▾」表格，按标准化后的任务名称自动归并同类任务（例如多次执行的“代码审查”“修复登录 Bug”），直观查看累计运行次数、总耗时、累计增量、单次均值与平均速率（`$/h`）。开启「隐藏金额」时敏感列自动脱敏为 `••••`。

![计量记录：按任务名称汇总统计表](screenshots/v1.17.1/v117-tasks-aggregation-zh-CN.png)

### 4. 短时突增告警与 Webhook / 状态摘要集成

- **短时突增告警**：在「设置 → 通知」新增短时用量突增提醒，可选择统计最近 `10 / 15 / 30 / 60` 分钟内的金额增量，设定 USD 突增阈值防异常跑飞；复用现有的通知冷却、免打扰时段与隐私脱敏规则。
- **Webhook JSON POST 通知**：支持在警告、突增、恢复与采样异常提醒触发时自动推送结构化 JSON Webhook；仅放行 `https://` 地址或本机 `http://localhost` / `127.0.0.1` / `::1` 回环地址，不含账户名或登录凭据，支持保存与一键「发送测试」。
- **导出只读脱敏状态摘要（`status-summary.json`）**：在「设置 → 常规」可选开启，使用临时文件原子写入 `%USERPROFILE%\Documents\Codex\CopilotPulse-data\status-summary.json`，供终端提示符（Starship / Oh My Posh / PowerShell）、脚本或外部状态栏读取月度总额、今天增量、小时速率与活跃任务；不含账户名、登录名或凭据，隐藏金额开启时所有金额字段置为 `null`。

![设置 → 通知：短时突增告警与 Webhook 外部通知](screenshots/v1.17.1/v117-settings-notifications-zh-CN.png)

![设置 → 常规：WebView2 空闲冷休眠与状态摘要导出](screenshots/v1.17.1/v117-settings-general-zh-CN.png)

### 5. 锁屏/睡眠深度省电、零变化跳过重绘与 WebView2 冷休眠

- **Windows 锁屏 / 休眠感知节能**：监听 `SystemEvents.SessionSwitch`（锁屏/远程断开/解锁）与 `PowerModeChanged`（系统挂起/恢复），锁屏或休眠期间将动画降为 `0 FPS` 并跳过后台采集轮询，避免笔记本在合盖或锁屏后无谓耗电；解锁或唤醒后约 3 秒自动衔接恢复刷新（应用退出时完整解绑事件）。
- **零变化跳过重绘与 GPU `BitmapCache`**：主面板 `AccountCards` 基于签名比较，仅在账户数据、语言、皮肤、字体或折叠状态真实发生变化时重建卡片树，并在硬件渲染模式下启用 `BitmapCache` 位图缓存。
- **可选 WebView2 后台空闲冷休眠**：在「设置 → 常规」开启后，后台采样完成约 15 秒无操作自动释放嵌入式浏览器实例以大幅降低常驻内存，保留 `WebView2` 登录目录与会话状态，下次刷新自动重新拉起（适合长刷新间隔或轻薄本设备）。

![设置 → 外观：折叠零用量企业账户与动画字体控制](screenshots/v1.17.1/v117-settings-appearance-zh-CN.png)

![在线更新：1.17.1 双架构自动匹配升级](screenshots/v1.17.1/update-arm64-runtime-matrix.png)

### 验证范围

- **Node.js DOM 与文本解析测试**：**18/18** 全部通过（`node --test tests/parser.test.cjs`）。
- **xUnit 核心逻辑单元测试（Release）**：**42/42** 全部通过（`CopilotPulse.Tests`，含 v1.17.1 新增的突增告警、节奏计算、1 小时速率、任务汇总、Webhook URL 校验与脱敏摘要 7 项单元测试）。
- **构建矩阵**：`Release win-x64`、`Release win-arm64`、`Debug win-x64` 全部 0 警告 / 0 错误通过（全局开启 `TreatWarningsAsErrors`）。
- **Windows 真机实测（`Verify-Local.ps1`）**：Demo 截图、6 项 Debug Review Harness（`menus` / `settings` / `history` / `tasks` / `workspace` / `appearance`）、以及全新隔离配置下的真实 WebView2 SSO 5 账户（含 5 条 `Standard` 限额）实时提取冒烟全部通过；`win-x64` 与 `win-arm64` 双架构安装包已由 GitHub Actions `release.yml` 自动打包并附带 SHA-256 校验发布。

---

## v1.17.1: Budget pacing, spike alerts & power optimizations

**v1.17.1 is available.** Building on [v1.16.0](RELEASE-v1.16.0.md)'s reliability and automated release foundation, v1.17.1 brings UI decluttering, budget pacing visibility, 1-hour burn rates, task template aggregation, spend spike alerts, webhook & sanitized status integrations, and deeper Windows power savings. Screenshots below are rendered with the actual WPF controls using the Matrix skin and isolated fictional data.

### Highlights

1. **Cleaner UI & zero-usage enterprise folding**:
   - Missing numeric source quotas (such as `Standard` plans) stay hidden when warnings are off instead of cluttering the widget and mini view.
   - The full widget sorts active spending accounts first and collapses `$0.00` enterprise cards behind an expandable toggle (`Show N zero-usage accounts · $0.00`), controllable in **Settings → Appearance** and masked under **Hide amounts**.
   - ![Full widget: clean summary with zero-usage enterprise cards collapsed](screenshots/v1.17.1/v117-full-collapse-zero-en.png)

2. **Budget pacing bar, 1h burn rate (`$/h`) & mini quick task actions**:
   - With an USD amount threshold enabled, a **Budget Pacing Bar** compares spend ratio against an elapsed UTC quota-month tick marker and calculates your remaining daily allowance in both the main widget and **Usage forecast**.
   - Mini dual metrics add a live **1-hour burn rate (`$/h`)** secondary option, and the mini context menu adds quick actions to **Start / End & save measurement** and **Add stage marker…**.
   - ![Compact panel: budget pacing bar and remaining daily allowance](screenshots/v1.17.1/v117-compact-pacing-en.png)
   - ![Usage forecast: pacing progress and remaining daily allowance](screenshots/v1.17.1/v117-forecast-pacing-en.png)
   - ![Mini mode: 1-hour burn rate ($/h) secondary metric](screenshots/v1.17.1/v117-mini-rate-en.png)
   - ![Mini context menu: quick measurement toggle and marker](screenshots/v1.17.1/v117-mini-menu-en.png)

3. **Task template aggregation**:
   - **Measurement history** includes an expandable **Aggregated stats by task name** table summarizing run count, total duration, cumulative delta, average delta, and burn rate (`$/h`) per task name (redacted when **Hide amounts** is active).
   - ![Measurement history: aggregated stats by task name](screenshots/v1.17.1/v117-tasks-aggregation-en.png)

4. **Short-term spike alerts, Webhook notifications & `status-summary.json` export**:
   - Configure `10 / 15 / 30 / 60`-minute USD spend spike alerts in **Settings → Notifications**, respecting cooldowns, quiet hours, and privacy masking.
   - Optional JSON POST webhooks (strictly restricted to `https://` or local `http://localhost` / `127.0.0.1` / `::1`) with a built-in **Send test** button and zero credentials/account names in payloads.
   - Optional atomic `status-summary.json` export in **Settings → General** for shell prompts and external status tools (omits account names and credentials; sets amounts to `null` when **Hide amounts** is enabled).
   - ![Settings → Notifications: spike alerts and webhook setup](screenshots/v1.17.1/v117-settings-notifications-en.png)
   - ![Settings → General: optional WebView2 cold-sleep and status summary export](screenshots/v1.17.1/v117-settings-general-en.png)

5. **Windows lock/sleep power savings, render caching & optional WebView2 cold-sleep**:
   - Automatically drops animations to `0 FPS` and pauses background polling on Windows session lock or system suspend, scheduling an automatic refresh ~3s after unlock/resume.
   - Skips redundant `AccountCards` visual rebuilds when rendered inputs are unchanged and caches the card container via hardware `BitmapCache`.
   - Optional **Release background WebView2 process when idle** (~15s after background refresh) frees browser memory while retaining sign-in profiles.
   - ![Settings → Appearance: zero-usage card collapse and display controls](screenshots/v1.17.1/v117-settings-appearance-en.png)

### Validation summary

- **18/18** Node.js DOM & text parser tests (`tests/parser.test.cjs`)
- **42/42** xUnit unit tests (`CopilotPulse.Tests`)
- Zero warnings / zero errors across `Release win-x64`, `Release win-arm64`, and `Debug win-x64`
- Verified on real Windows (`Verify-Local.ps1`): Demo capture, all **6 Debug Review Harnesses**, and live isolated WebView2 SSO smoke test (5 enterprise accounts extracted live)
- Automated dual-architecture installers (`CopilotPulse-Setup-1.17.1-x64.exe` & `CopilotPulse-Setup-1.17.1-arm64.exe`) and SHA-256 checksums published via GitHub Actions `release.yml`.
