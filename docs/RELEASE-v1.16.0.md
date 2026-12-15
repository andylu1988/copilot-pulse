# v1.16.0 · 稳定性修复、性能优化与自动化发布 / Reliability fixes, performance & CI/Release

> 2026-12-09 · [下载安装包 / Download](https://github.com/andylu1988/copilot-pulse/releases/tag/v1.16.0) · [PR #1](https://github.com/andylu1988/copilot-pulse/pull/1) · 提供 `win-x64` 与 `win-arm64` 原生安装包 / Dual `win-x64` & `win-arm64` installers

---

## v1.16.0：稳定性、能效与工程化全面升级

**v1.16.0 已发布。** 本版本围绕数据可靠性、性能功耗、XAML/MVVM 架构现代化以及自动化 CI/Release 流水线进行系统性重构与加固（完整更新详见 [1.12.0 后全部变更](UPDATES-SINCE-v1.12.0.md)）。

### 1. 更稳的数据同步与存储

- **原子文件写入与迁移加固**：所有偏好设置、用量缓存、更新状态均通过临时文件 + `File.Move(..., true)` 原子写入；启动迁移改为按目录增量对比，避免重复全量扫描与覆盖损坏。
- **结构化 DOM + 文本双通道解析**：`extract-consumption.js` 新增基于 DOM / ARIA 卡片的结构化解析回退通道，即使页面内联文本（`innerText`）格式变化或隐藏节点干扰也能稳定提取账单数据，并准确区分加载中、总量校验失败与登录表单页。
- **WebView2 指数退避恢复与脱敏错误日志**：WebView2 进程异常崩溃后采用指数退避重建策略，并在 `%USERPROFILE%\Documents\Codex\CopilotPulse-data\logs` 下写入按规则脱敏的诊断异常日志（自动剔除账户名、金额、凭据与网址路径）。

### 2. 更轻更快的启动、查询与渲染

- **时间窗按需查询与采样健康索引**：`HistoryRepository` 与 `SamplingRepository` 改为按时间窗定位月度 `.jsonl` 日志文件；`TasksWindow`、`MainWindow` 仅读取关联月份区间，大幅减少海量历史积累时的 I/O 与内存占用。
- **按需低开销定时器与零分配缓存**：主刷新定时器、桌面收纳检测定时器与动画循环全面改为按需启停；冻结画刷、文本字体与渲染表面统一缓存，减少 GC 分配与空闲 CPU 唤醒。

### 3. 架构现代化、本地化与测试体系升级

- **统一版本来源**：所有项目版本号统一收口到 [Directory.Build.props](../Directory.Build.props)，消除版本漂移与构建不一致。
- **独立窗口 XAML + MVVM 化**：`AboutWindow`、`DiagnosticsWindow`、`UpdateWindow` 全面重构为 XAML 视图 + `AboutViewModel` / `DiagnosticsViewModel` / `UpdateViewModel` 数据绑定模型，支持并发加载去重（Reload Coalescing）。
- **标准 `.resx` 多语言资源**：中英文界面词条迁移至标准 `Resources/UiStrings.resx` / `UiStrings.en.resx` 资源管理。
- **xUnit 单元测试 + Node 解析单测**：新增 35 项 xUnit 单元测试（覆盖预测、历史/迁移、任务/采样健康、提醒、SSO 策略、Authenticode 校验与 ViewModel）与 18 项 Node.js DOM/文本解析测试，Review Harness 仅在 `Debug` 下编入，隔离发行包。

### 4. 发布安全加固与自动化双架构流水线

- **更新包 Authenticode 签名策略校验**：在 `AuthenticodePolicy` 中加入安全校验策略，并与无签名社区分发说明保持清晰提示。
- **GitHub Actions CI 与 Release 自动化**：新增 `.github/workflows/ci.yml`（Windows 上自动执行 JS 解析测试、xUnit 测试与 `win-x64` / `win-arm64` / `Debug` 全量构建）与 `.github/workflows/release.yml`（推送 `v*` 标签后自动校验版本号、打包双架构安装包及生成 `SHA256SUMS.txt` 并发布 GitHub Release），并提供 `scripts/Verify-Local.ps1` 一键本机全量验证脚本。

---

## v1.16.0: Reliability fixes, performance & automated CI/Release

**v1.16.0 is available.** This release systematically hardens data reliability, runtime performance, XAML/MVVM architecture, localization, and automated dual-architecture Windows CI/Release workflows ([PR #1](https://github.com/andylu1988/copilot-pulse/pull/1)).

### Highlights

- **Stronger reliability & storage**: Atomic temporary-file writes (`File.Move`) for preferences, state, and caches; incremental directory migration; resilient structured DOM/ARIA + text fallback consumption parser in `extract-consumption.js`; exponential-backoff WebView2 recovery; and redacted local diagnostic error logging.
- **Faster & lighter**: Time-windowed history/sampling journal queries, on-demand timers (auto-paused when unneeded), and frozen render brush/text caches to eliminate redundant allocations.
- **Architecture & localization**: Unified version metadata in [Directory.Build.props](../Directory.Build.props); migrated `AboutWindow`, `DiagnosticsWindow`, and `UpdateWindow` to XAML + MVVM ViewModels with reload coalescing; moved UI translations to standard `.resx` resource files; migrated core tests to **35 xUnit unit tests** + **18 Node.js parser tests**; and compiled Review Harness exclusively in `Debug`.
- **Release security & CI/Release pipelines**: Added Authenticode verification policy checks (`AuthenticodePolicy`), `scripts/Verify-Local.ps1` local end-to-end validation, and GitHub Actions workflows (`.github/workflows/ci.yml` & `.github/workflows/release.yml`) for dual-architecture `win-x64` and `win-arm64` builds, SHA-256 manifests, and Release publishing.

### Validation summary

- **18/18** Node.js consumption & DOM parser tests passing
- **35/35** xUnit unit tests passing at release (`0` warnings / `0` errors across `Release win-x64`, `Release win-arm64`, and `Debug win-x64`)
- Windows `Verify-Local.ps1` full verification: Demo capture, all 6 Debug Review Harnesses, 25/25 Inno Setup installer install/upgrade/uninstall & data-preservation checks, and real WebView2 5-account SSO smoke test passing.
