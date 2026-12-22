# v1.20.8

**发布日期 / Release Date:** 2026-12-22  
**支持架构 / Architectures:** Windows `x64` · `ARM64`（双轨 `.zip` 便携包 + `.exe` 安装包）

---

## 本次更新亮点 / What's New

### 修复定时刷新触发 `InvalidOperationException (0x80131509)` 导致的重复「组件遇到错误」弹窗
- **安全访问 WebView2 实例**：在 `SourceMonitor` 中新增 `TryGetCoreWebView2()` 安全访问器，并为 `RefreshAsync`、`InitializeAsync`、`RefreshCoreAsync`、`ShowLoginAsync`、`WakeForNavigationAsync`、`ParkIdleCoreAsync` 与 `MainWindow.Tick` 补充异常捕获与自愈标记（`ready = false; needsRecreate = true`）。
- **静默重建自愈（x64 / ARM64 通用，零额外开销）**：当 WebView2 进程崩溃、后台更新或休眠唤醒导致控件状态失效时，自动记录日志、切换为重连状态并在下次刷新时静默重建恢复，彻底消除每 60 秒弹出一次「组件遇到错误」的干扰。

---

## 下载产物 / Release Artifacts

- `CopilotPulse-1.20.8-x64.zip` / `CopilotPulse-Setup-1.20.8-x64.exe`
- `CopilotPulse-1.20.8-arm64.zip` / `CopilotPulse-Setup-1.20.8-arm64.exe`
- `SHA256SUMS.txt`
