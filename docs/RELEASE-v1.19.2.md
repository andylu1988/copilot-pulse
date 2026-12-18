# Copilot Pulse v1.19.2 发布说明 / Release Notes

**发布日期 / Release Date:** 2026-12-18  
**支持架构 / Architectures:** Windows `x64` · `ARM64`（双轨 `.zip` 便携包 + `.exe` 安装包）

---

## 本次更新亮点 / What's New

### 灵动岛三段式悬停抽屉 / 3-Tier Dynamic Island Hover Drawer

将灵动岛悬停抽屉宽度微调至 `364px`（窗口 `380px`），把原本仅展示模型环形图的抽屉升级为紧凑的三段式迷你仪表盘，常驻顶部胶囊即可一滑查看全貌：

1. **本月用量 + 预算节奏条**：顶部展示本月内部累计金额（严格遵循隐藏金额隐私模式 `••••`）及右上角轻量状态胶囊（优先显示今日增量，其次燃速 `$/h` 或月份标签）；开启预算阈值时展示带时间进度标记的极细进度条及剩余日均可用额，未设阈值时展示企业账户数。
2. **可点击迷你增长曲线**：直接复用主页已缓存的 `HistoryChart` 序列与净增长文案，悬停展开零额外磁盘 I/O；点击整张曲线卡片即可打开历史趋势窗口。
3. **模型占比 + 快捷操作**：保留 `86×86` 原生矢量环形图与 Top 4 模型图例（点击环形图或右侧图例均可直达洞察窗口模型分布页），底部提供 `展开面板 / 开始计量 / AI 战报 / 换肤` 四个快捷按钮。

Upgrades the Dynamic Island hover drawer (`364px` wide, `380px` window) into a compact 3-tier mini dashboard:

1. **Monthly Usage + Budget Pacing**: Displays Month-To-Date internal usage (respecting `HideAmounts` privacy masking `••••`), a compact status pill (Today delta, burn rate `$/h`, or month label), and a thin budget progress bar with a time-elapsed marker and remaining daily allowance.
2. **Clickable Mini Growth Sparkline**: Reuses cached `HistoryChart` series and net growth text with zero extra disk I/O on hover; clicking the card opens the History window.
3. **Model Breakdown + Quick Actions**: Keeps the `86×86` native vector donut and Top 4 legend (both clickable to open the Insights Models tab), followed by four quick action buttons (`Expand`, `Start/End task`, `Digest`, `Skins`).

---

## 下载产物 / Release Artifacts

- `CopilotPulse-1.19.2-x64.zip` / `CopilotPulse-Setup-1.19.2-x64.exe`
- `CopilotPulse-1.19.2-arm64.zip` / `CopilotPulse-Setup-1.19.2-arm64.exe`
- `SHA256SUMS.txt`
