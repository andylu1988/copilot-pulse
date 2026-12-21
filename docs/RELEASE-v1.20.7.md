# v1.20.7

**发布日期 / Release Date:** 2026-12-21  
**支持架构 / Architectures:** Windows `x64` · `ARM64`（双轨 `.zip` 便携包 + `.exe` 安装包）

---

## 本次更新亮点 / What's New

### 1. 修复 ARM64 渲染线程崩溃（`UCEERR_RENDERTHREADFAILURE 0x88980406`）
- **提前启用软件渲染模式**：将 `RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly` 提前到 `base.OnStartup(e)` 之前执行，确保 WPF 渲染管线在初始化阶段即处于一致的软件渲染状态。
- **软渲染下剥离易崩着色器特效（x64 硬件渲染 100% 不变）**：在 `SoftwareOnly`（ARM64 默认）下自动清空 `SurfaceShadow.CacheMode`、设置页导航 `BitmapCache` 以及灵动岛光圈上的 `DropShadowEffect` 60 FPS 着色器动画，并将光圈动画帧率平滑降至 `20 FPS`（完整保留 12 点顺时针皮肤同色光圈、流光与呼吸透明度变化）。x64 硬件渲染视觉效果与 60 FPS 动效完全不受影响。

### 2. WPF 渲染线程异常自动无感重启兜底
- 当系统休眠唤醒、显卡驱动重置（TDR）或显示切换导致 WPF 渲染线程失效（`0x88980406`）时，不再吞掉异常变成无限弹「组件遇到错误」的僵尸进程，而是记录 `render-thread` 日志后释放单实例锁、自动以 `--review-software` 拉起新实例并干净退出旧进程（带防循环环境变量守卫），彻底避免点击/右键死循环报错与退出崩溃 `0xe0434352`。

---

## 下载产物 / Release Artifacts

- `CopilotPulse-1.20.7-x64.zip` / `CopilotPulse-Setup-1.20.7-x64.exe`
- `CopilotPulse-1.20.7-arm64.zip` / `CopilotPulse-Setup-1.20.7-arm64.exe`
- `SHA256SUMS.txt`
