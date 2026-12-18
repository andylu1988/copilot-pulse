# v1.20.4

**发布日期 / Release Date:** 2026-12-19  
**支持架构 / Architectures:** Windows `x64` · `ARM64`（双轨 `.zip` 便携包 + `.exe` 安装包）

---

## 本次更新亮点 / What's New

### 1. 60 FPS GPU 流光动效 & 灵动岛端点头灯
- **灵动岛 12 点顺时针光圈流光 + 进度端点头灯**：新增基于 GPU `RotateTransform` 的 60 FPS 渐变扫光与外发光呼吸，并在顺时针进度末端绘制微光端点头灯。
- **完整 / 紧凑 / 迷你模式阈值进度条流光**：主面板节奏条升级为皮肤渐变 + 60 FPS 斜向流光扫过；迷你模式底部新增 `3px` 圆角微型进度条（带流光呼吸），并移除矩阵雨皮肤在迷你模式下多余的静态装饰绿线，保留唯一一条实时进度条。
- **一键「动态效果」开关**：在 `⋯` 菜单「显示与模式」与灵动岛右键「灵动岛显示」中均加入 `动态效果（光圈 / 流光 / 背景）` 勾选开关。

### 2. 宝石色圆角流光模型分布环
- 重绘 `ModelDonutChart`：采用 `PenLineCap.Round` 圆角分段弧、柔和外溢微光、中心玻璃表盘内舱与强调色百分比，悬停单模型时其余扇区自动淡出聚光；升级 `ModelSpendAnalytics` 宝石色系。

### 3. 灵动岛「窄版（2 项）」预设 & 设置「迷你与灵动岛」实时预览页
- 灵动岛右键「灵动岛显示」新增 **`窄版（金额 · 今日）`** 与 **`窄版（金额 · 模型）`** 两项 2 槽位预设。
- 设置窗口新增 **`迷你与灵动岛` / `Mini & Island`** 专属页面，提供实时渲染的灵动岛胶囊预览与迷你数字卡片预览，支持所见即所得定制预设、槽位、光圈与副指标。

### 4. 无损性能与界面流畅度优化
- 移除 `GlassBackdrop` 的全局 `LayoutUpdated` 坐标风暴，仅在 `Loaded / SizeChanged / 换肤` 时更新；
- 固定外发光 `BlurRadius` 并改用 GPU `Opacity` 动画，按当前可见形态与锁屏状态精准启停动效；
- 设置窗口左侧导航启用 `BitmapCache`，点击预设原地刷新不再重建全部设置页。

---

## 实机预览 / Screenshots

![灵动岛顺时针光圈流光与宝石色圆角模型环](screenshots/v1.20.4/v1204-island-drawer-zh-CN.png)

![迷你模式底部唯一实时阈值流光进度条](screenshots/v1.20.4/v1204-mini-pacing-zh-CN.png)

![设置：迷你与灵动岛实时预览页](screenshots/v1.20.4/v1204-settings-mini-island-zh-CN.png)

---

## 下载产物 / Release Artifacts

- `CopilotPulse-1.20.4-x64.zip` / `CopilotPulse-Setup-1.20.4-x64.exe`
- `CopilotPulse-1.20.4-arm64.zip` / `CopilotPulse-Setup-1.20.4-arm64.exe`
- `SHA256SUMS.txt`
