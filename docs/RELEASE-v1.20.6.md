# v1.20.6

**发布日期 / Release Date:** 2026-12-19  
**支持架构 / Architectures:** Windows `x64` · `ARM64`（双轨 `.zip` 便携包 + `.exe` 安装包）

---

## 本次更新亮点 / What's New

### 1. 不置顶时始终保留 Windows 任务栏图标
- **切窗随时找回小组件**：当窗口处于**未置顶**（`Topmost == false`）状态时，无论处于完整 / 紧凑 / 迷你 / 灵动岛哪种形态、也无论任务栏进度条设置为何种模式（包括「仅主面板」或「关闭」），Windows 任务栏都会保留显示图标，方便在任务栏点击切回（「关闭」模式仅关闭进度条着色，不隐藏未置顶图标）。
- **置顶状态即时联动**：点击「置顶 / 取消置顶」按钮或右键菜单项时，任务栏图标立即同步显隐；切回置顶后恢复遵循任务栏设置（如「仅主面板」模式下迷你与灵动岛置顶时自动隐藏任务栏图标）。

### 2. 月度归档原子替换稳定性加固
- 为 `MonthlyArchiveService` 的 `File.Move` 原子替换增加短暂重试，规避 Windows 防病毒软件或索引器导致的瞬时文件锁异常。

---

## 下载产物 / Release Artifacts

- `CopilotPulse-1.20.6-x64.zip` / `CopilotPulse-Setup-1.20.6-x64.exe`
- `CopilotPulse-1.20.6-arm64.zip` / `CopilotPulse-Setup-1.20.6-arm64.exe`
- `SHA256SUMS.txt`
