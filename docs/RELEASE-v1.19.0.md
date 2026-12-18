# Copilot Pulse v1.19.0

**2026-12-18 · Windows x64 / x86 / ARM64 (`.zip` & `.exe`)**

新增 **桌面灵动岛模式**、**Windows 任务栏预算进度条**、**本月 AI 战报 + 24 小时编程生物钟**，优化 `迷你 ▾` 防误触菜单与 `⋯` 三点菜单结构，并将默认皮肤切换为 **矩阵雨 · 精工（Matrix）**，同时集中修复唤醒误报、`.zip` 原子回滚、毛玻璃缓存、热力图阈值与任务并发等稳定性与性能问题。

Brings **Desktop Dynamic Island mode**, **Windows Taskbar budget progress**, **Monthly AI Digest + 24h Coding Rhythm**, mistake-proof mini & three-dot menus, **Matrix** as the default skin, and comprehensive reliability & performance fixes.

---

## 核心更新 / Highlights

### 1. 🏝️ 桌面灵动岛模式（Dynamic Island）
- 全新贴合屏幕顶部的 `32px` 超薄胶囊模式：实时显示状态点、本月累计、主力模型占比与当前消耗速率/今日增量；鼠标悬停丝滑展开 `86×86` 模型环形图、Top 4 模型明细与快捷操作按钮（可在「设置 → 外观」开关悬停自动展开）。
- 支持从 `迷你 ▾`、`⋯ → 显示与模式` 或系统托盘一键切换。

![灵动岛收起胶囊](screenshots/v1.19.0/v119-island-collapsed-zh-CN.png)
![灵动岛悬停展开模型抽屉](screenshots/v1.19.0/v119-island-expanded-zh-CN.png)

### 2. 🏆 本月 AI 战报 & 24 小时编程生物钟
- 在「用量预估」窗口新增 **AI 战报** 标签页（也可从托盘或 `⋯ → 洞察与记录` 直达）：自动汇总本月累计、主力模型、最高单日、活跃天数与任务数、24 小时消费时段柱状图与极客作息称号（如「深夜极客」「清晨架构师」）、以及咖啡杯数换算，支持一键复制战报图片与导出高清 PNG。

![本月 AI 战报与 24 小时编程生物钟](screenshots/v1.19.0/v119-ai-digest-zh-CN.png)

### 3. 📊 默认开启 Windows 任务栏预算进度条 & 菜单/皮肤优化
- **任务栏预算进度条**：默认在 Windows 任务栏显示图标与绿 / 黄 / 红预算消耗进度条（可在 `⋯ → 显示与模式` 或「设置 → 外观」随时关闭）。
- **防误触迷你菜单 & 精简三点菜单**：`迷你 ▾` 重构为「形态切换 + `主数字：... ▸` + `副指标：... ▸`」二级结构，直接回显当前选中项并内置灵动岛入口；`⋯` 菜单精简合并为四大分组。
- **默认矩阵雨皮肤**：新安装默认启用 `Matrix（矩阵雨 · 精工）` 皮肤。

![防误触迷你下拉菜单](screenshots/v1.19.0/v119-mini-menu-zh-CN.png)

### 4. 稳定性与性能优化
- **唤醒防误报**：锁屏/睡眠恢复时推进采样观察起点，避免唤醒瞬间误报「采样中断」；突增告警在「仅提醒一次」模式下按时间窗分段去重。
- **`.zip` 原子更新回滚**：覆盖安装前自动备份原有程序文件，失败时自动回滚并支持英文语言初始化。
- **渲染与数据一致性**：修复换肤后毛玻璃按钮缓存残留、热力图与历史曲线连续采样阈值（`Math.Max(180, cadence * 3 + 30)`）、任务列表并发快照与重载合并、`MoneyReadout` 英文模式多余重绘、渐变画刷缓存及 `TaskExport.Csv` $O(n)$ 优化；CI 增加 `win-x86` 构建校验与 Unix 换行 `SHA256SUMS.txt`。

---

## English Summary

- **Desktop Dynamic Island**: Top-edge `32px` pill showing live status, MTD total, top model share, and burn rate/today delta; hovers smoothly into a `86×86` model donut drawer with quick actions.
- **Monthly AI Digest & 24h Coding Rhythm**: New **AI Digest** tab with KPI tiles, 24-hour local spend histogram, chronotype badge, coffee equivalent, clipboard image copy, and PNG export.
- **Default Taskbar Progress, Menu Polish & Matrix Default**: Windows taskbar budget progress enabled by default; mistake-proof `Primary` / `Secondary` mini submenus with Dynamic Island shortcut; streamlined three-dot menu; `Matrix` set as the default skin.
- **Reliability & Perf**: Wake-resume false-alert fix, atomic `.zip` backup/rollback, frosted-glass invalidation, heatmap gap parity, thread-safe task snapshots, frozen gradient backdrop caching, $O(n)$ CSV export, and `win-x86` CI verification.

![Dynamic Island expanded (EN)](screenshots/v1.19.0/v119-island-expanded-en.png)
![Monthly AI Digest (EN)](screenshots/v1.19.0/v119-ai-digest-en.png)
