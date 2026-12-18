# Copilot Pulse v1.18.1

**2026-12-18 · Windows x64 / x86 / ARM64 (`.zip` & `.exe`)**

在 [v1.18.0](RELEASE-v1.18.0.md) 适配新版数据源、模型分类 Cost 矢量环形图与三架构支持的基础上，**v1.18.1** 正式新增 **`.zip` 便携压缩包发布** 与 **`.zip` 优先在线自动更新**，解决部分浏览器与网络环境下未签名 `.exe` 安装包下载失败的问题。

Building on [v1.18.0](RELEASE-v1.18.0.md), **v1.18.1** adds **portable `.zip` releases** alongside `.exe` installers and upgrades in-app auto-updates to **prefer `.zip` packages** with safe in-place extraction.

---

## 核心更新 / Highlights

- **双轨发布（`.zip` + `.exe`）**：GitHub Release 同时提供 `CopilotPulse-{version}-{arch}.zip`（推荐手动下载）与 `CopilotPulse-Setup-{version}-{arch}.exe`（供旧版客户端平滑自动升级），均附带独立 `.sha256` 与 `SHA256SUMS.txt`。
- **`.zip` 优先在线更新**：客户端检查更新时优先匹配当前架构的 `.zip` 包，若缺失则回退至 `.exe` 安装包；更新器内置 Zip-Slip 路径穿越防护、解压前版本与 Authenticode 签名校验、以及保留用户数据的覆盖替换。
- **三架构覆盖**：全面覆盖 Windows `x64`、`x86` 与原生 `ARM64`。

![紧凑面板：左环右表模型构成卡片](screenshots/v1.18.0/v118-compact-model-donut-zh-CN.png)
![洞察窗口：模型分布环形图与快照变化](screenshots/v1.18.0/v118-insights-models-zh-CN.png)
