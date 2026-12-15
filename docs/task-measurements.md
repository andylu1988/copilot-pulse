# 任务计量与迷你双指标 / Task measurements & mini dual metrics

[项目主页](../README.md) · [v1.17.1 发布说明](RELEASE-v1.17.1.md) · [使用指南（中文）](USER-GUIDE.zh-CN.md)

### 一次任务，从开始到延迟结算与模板汇总

1. 点击 **开始任务计量**，填写任务名；可选择常用模板，或在计量记录中选择 **再测一次** 沿用备注。
2. 等待首个成功采样建立零基线后再工作。计量期间可在主面板或迷你右键菜单添加“开始跑测试”“切换模型”等时间线标记。
3. 点击 **结束并保存计量** 后，默认等待 3 次新的成功采样，最长 10 分钟，以观察源页面延迟更新。可以立即结束、跳过等待；超时结果标为未确认。
4. 在 **计量记录** 回看任务名、起止时间、增量、采样次数、失败与重试，复制摘要或导出 CSV / JSON / PNG。展开底部的 **按任务名称汇总统计 ▾**，还可按任务模板归并查看累计次数、总耗时、累计增量、单次均值与平均速率 `$/h`（开启「隐藏金额」时自动脱敏）。

适合测试观察单次 Bug 修复、代码审查、生成图片或方案准备期间的花费。增量包含源页面延迟及同期并行用量，不能当作精确单任务账单；时间线标记也不能自动识别模型花费。

![常用任务模板与清晰的勾选文字](screenshots/v1.17.1/task-name-templates.png)

![计量记录、再次计量与阶段标记](screenshots/v1.17.1/tasks-markers-matrix.png)

![计量记录：按任务名称汇总统计表](screenshots/v1.17.1/v117-tasks-aggregation-zh-CN.png)

### 迷你双指标：1 小时速率与快捷任务操作

主界面 **迷你 ▾** 或迷你面板右键菜单可选择主指标，开启双指标并选择副指标。可显示本月总用量、今天、滚动 24 小时、7 天、本月或已保存月份的观测增量；副指标还新增近 1 小时实时 **消耗速率（`$/h`）**，基于当前 UTC 配额月内近 1 小时观测变化计算，隐私模式下自动遮罩为 `••••`。有正在计量的任务时可选任务增量。

在迷你面板右键菜单底部可直接点击 **开始任务计量… / 结束并保存计量** 以及 **添加阶段标记…**，不用展开完整主窗口即可随时标记任务阶段。

**不需要开启任务计量，也能同时显示“本月累计＋今天 / 七天增量 / 1 小时速率”。** 任务结束后不再显示不可用的任务数字；尚无足够采样时显示等待状态。退出迷你恢复此前的紧凑或完整布局，选择保存在本机。

![迷你双指标：近 1 小时实时消耗速率 $/h](screenshots/v1.17.1/v117-mini-rate-zh-CN.png)

![迷你双指标：本月累计 $1,234.56，七天观测增量 +$399.05](screenshots/v1.17.1/mini-month-seven-days.png)

![迷你双指标：任务增量与本月累计](screenshots/v1.17.1/mini-dual-task.png)

![迷你右键菜单：主副指标与快捷任务操作](screenshots/v1.17.1/v117-mini-menu-zh-CN.png)

---

### Named tasks, delayed settlement & template aggregation

Start a measurement, enter a note or choose a saved template, and wait for the first successful sample before working. Add timeline markers such as “Run tests” or “Switch model” from the main widget or mini context menu. **End & save measurement** waits for 3 new successful samples, up to 10 minutes, to observe delayed source changes. Finish immediately to skip waiting; a timeout remains unconfirmed. **Measurement history** supports **Measure again**, renaming, summaries, sampling-health details, CSV / JSON / PNG exports, and an expandable **Aggregated stats by task name** table (runs, total duration, total delta, average delta, and `$/h` rate).

Use it to observe a bug fix, review, image-generation session, or proposal task. Source latency and concurrent activity affect the delta. Markers are time notes and do not identify model costs; observations are not exact task bills.

![Measurement history: aggregated stats by task name](screenshots/v1.17.1/v117-tasks-aggregation-en.png)

### Independent mini dual metrics, 1h burn rate & quick actions

Use **Mini ▾** or the mini panel context menu to choose the main metric, enable dual metrics, and choose the secondary metric. Monthly total, Today, rolling 24 hours / 7 days, current month, saved-month deltas, and live **1-hour burn rate (`$/h`)** are available without starting a task; **Task delta** is enabled while a measurement is active. Quick actions at the bottom of the mini menu let you **Start / End & save measurement** and **Add stage marker…** directly from mini mode.

![Mini mode: 1-hour burn rate ($/h) secondary metric](screenshots/v1.17.1/v117-mini-rate-en.png)

![Mini context menu with quick task actions](screenshots/v1.17.1/v117-mini-menu-en.png)
