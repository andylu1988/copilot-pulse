# Copilot Pulse v1.18.0

**2026-12-18 · Windows x64 / x86 / ARM64**

适配新版 GitHub Copilot Consumption 数据源页面，新增模型分类 Cost 矢量环形图、Proxima 账户支持、`x86 / x64 / ARM64` 三架构安装包与迷你主力模型指标。

Adapts to the redesigned GitHub Copilot Consumption page and brings native vector model-spend donut charts, Proxima account support, `x86 / x64 / ARM64` installers, and a Mini Top Model metric.

---

## 核心更新 / Highlights

### 1. 新版数据源适配与 `Proxima account` 支持
- **双版本兼容解析**：兼容 `Your month-to-date [GitHub Copilot] consumption`、`Month-to-date consumption by [GitHub] enterprise`、`across N GitHub enterprise accounts` 及卡片内后置账户类型徽章。
- **Proxima 账户与 Stamp 展示**：识别 `Proxima account`（紫色 `PROXIMA` 徽章）以及 `Shared Proxima stamp` / `Dedicated Proxima stamp` 副标题。
- **异步模型卡片等待**：`SourceMonitor` 在主数据就绪后额外等待异步加载的 `GitHub Copilot spend` 区块（最多 8 轮采样间隔），避免模型明细尚未渲染时提前休眠 WebView2。

### 2. 主面板「模型构成」左环右表玻璃卡片
- 紧凑模式与完整模式均在主面板展示 **左环右表** 对称玻璃卡片：左侧 `96×96` 原生矢量环形图（支持悬停扇区微幅外扩高亮、点击直达详情），右侧展示各模型圆点、名称、占比与金额，底部清晰标注前日已归因总额及覆盖率。
- 严格区分 **T-1 前一日部分覆盖数据** 与 **实时本月总额**，不强行对账；支持在「设置 → 外观」独立开关，并全面兼容 `HideAmounts` 隐私脱敏。

![紧凑面板：左环右表模型构成卡片](screenshots/v1.18.0/v118-compact-model-donut-zh-CN.png)

![完整面板：模型构成卡片与 Proxima 账户徽章](screenshots/v1.18.0/v118-full-model-proxima-zh-CN.png)

### 3. 洞察窗口「模型分布」标签页与历史快照增量
- 在「用量预估」窗口新增 **模型分布** 标签页，展示 `168×168` 矢量环形图、实时总额 vs 前日已归因 vs 今日/未归因差额、各模型占比条与同月历史快照日变化，支持一键打开 `My AI Spend` 与导出模型报告 PNG。
- `HistoryRepository` 按模型签名去重写入 `.jsonl` 快照，既保留跨日变化轨迹，又避免每分钟重复写入膨胀磁盘。

![洞察窗口：模型分布环形图与快照变化](screenshots/v1.18.0/v118-insights-models-zh-CN.png)

### 4. 迷你「主力模型」指标、`status-summary.json` 扩展与三架构发布
- 迷你双指标副指标新增 **主力模型**（如 `主力 Gemini 59%`），隐私模式下仅展示模型名与占比。
- `status-summary.json` 透出 `TopModelName`、`TopModelSharePercent` 与 `Models`（隐私模式自动脱敏 `Models`）。
- 新增 Windows `x86` 自包含安装包支持（与 `x64`、`ARM64` 共同构成三架构自动化 Release）。

![迷你模式：主力模型副指标](screenshots/v1.18.0/v118-mini-top-model-zh-CN.png)

---

## English Summary

- **Redesigned source & Proxima support**: Parses the updated consumption headings, post-login badges, `Proxima account` (`Shared/Dedicated Proxima stamp`), and waits for async `GitHub Copilot spend` rendering without blocking live totals when model cards are absent or T-1 partial coverage differs from live MTD.
- **Main-panel Model Breakdown donut card**: Compact & full modes display a skin-native `96×96` vector donut + 5-row legend with hover slice highlight and click-to-open details (toggleable in **Settings → Appearance**, masked under **Hide amounts**).
- **Insights Models tab & deduplicated history**: `168×168` vector donut chart comparing live MTD vs prior-day attributed spend and unattributed delta, per-model snapshot delta, and PNG report export.
- **Mini Top Model, integrations & x86/x64/ARM64**: New `Top model` secondary metric in mini mode, `TopModelName` / `TopModelSharePercent` / `Models` in `status-summary.json`, and automated Windows `x64`, `x86`, and `ARM64` installers.

![Compact panel (EN)](screenshots/v1.18.0/v118-compact-model-donut-en.png)
![Insights Models tab (EN)](screenshots/v1.18.0/v118-insights-models-en.png)
