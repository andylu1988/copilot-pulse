# Copilot Pulse v1.20.2 发布说明 / Release Notes

**发布日期 / Release Date:** 2026-12-18  
**支持架构 / Architectures:** Windows `x64` · `ARM64`（双轨 `.zip` 便携包 + `.exe` 安装包）

---

## 本次更新亮点 / What's New

- **修复打开「设置 / 换肤」报错崩溃**：修复 `MainWindow.Settings.cs` 中 `snippetStatus` 被重复添加到容器引发异常的问题，并优化「昼夜自动换肤」皮肤下拉框的明暗主题可读性。
- **首页顶部切换按钮精简为纯一键直达**：主面板顶部操作栏更新为 **`灵动岛 | 迷你 | 换肤`**，去掉首页的 `▾` 下拉菜单；进入迷你模式后可通过悬停工具栏 `指标 ▾` 或右键所见即所得调整指标，进入灵动岛后通过右键胶囊调整三槽位与预设。

- **Fixed Settings / Skins crash**: Resolved the duplicate visual child exception (`snippetStatus`) when opening Settings or Skins, and improved contrast on the Day/Night auto-skin dropdowns.
- **Streamlined main panel header buttons**: Replaced the home `迷你 ▾` dropdown with direct 1-click **`灵动岛 | 迷你 | 换肤`** buttons, keeping metric/slot customization inside Mini mode (`指标 ▾` / context menu) and Dynamic Island (capsule context menu).

---

## 下载产物 / Release Artifacts

- `CopilotPulse-1.20.2-x64.zip` / `CopilotPulse-Setup-1.20.2-x64.exe`
- `CopilotPulse-1.20.2-arm64.zip` / `CopilotPulse-Setup-1.20.2-arm64.exe`
- `SHA256SUMS.txt`
