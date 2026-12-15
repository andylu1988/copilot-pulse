# User guide · v1.17.1

[Project overview](../README.md) · [v1.17.1 release notes](RELEASE-v1.17.1.md) · [Version history](UPDATES-SINCE-v1.12.0.md)

## Installation, sign-in & data

1. The current stable release is [v1.17.1](https://github.com/andylu1988/copilot-pulse/releases/tag/v1.17.1), supporting Windows 10 1809+ and Windows 11 (`win-x64` and native `win-arm64` self-contained installers; requires WebView2).
2. Click **Connect Microsoft account**, sign in on the official Microsoft prompt using your own authorized corporate account, and wait for initial synchronization.
3. WebView2 attempts Windows-account SSO (`AllowSingleSignOnUsingOSPrimaryAccount` and `login_hint` where available), though existing browser cookies or PRT reuse are not guaranteed. No author accounts, cookies, or secrets are bundled.
4. Stable builds check GitHub hourly, automatically select the matching `x64` or native `ARM64` installer (migrating emulated x64 installs on Windows on ARM to native `ARM64`), verify SHA-256 checksums, silently install after 48 hours if unacknowledged, and restart the client without rebooting Windows. See [Automatic updates](automatic-updates.md).

![First-time onboarding steps](screenshots/onboarding.png)

Your local data lives in `%USERPROFILE%\Documents\Codex\CopilotPulse-data`: `history/yyyy-MM.jsonl` (samples), `sampling/yyyy-MM.jsonl` (sampling health events), `tasks.json` (measurements), `preferences.json` (settings), `reminders.json` (notification state), optional `status-summary.json` (sanitized machine-readable status), and `logs/` (redacted diagnostic exceptions). Upgrades and uninstalls preserve your personal data. This is an unofficial observation tool; readings on the source site remain authoritative.

---

## What's new in v1.17.1

Following [v1.16.0](RELEASE-v1.16.0.md)'s reliability, DOM/ARIA parser fallback, XAML/MVVM sub-windows, and automated CI/Release modernization, **v1.17.1** adds practical UI decluttering, pacing visibility, burn rate insights, template aggregation, external notifications, and deeper Windows power efficiency:

- **UI decluttering & zero-usage folding**: Hides missing-quota notes (`Standard` plans) when warnings are off; sorts active spend accounts first and collapses `$0.00` enterprise cards behind an expandable toggle (**Settings → Appearance**).
- **Budget pacing bar & 1h burn rate (`$/h`)**: Visualizes UTC month-elapsed marker vs spend ratio and remaining daily allowance; mini dual metrics gain a live **1-hour burn rate (`$/h`)** secondary metric plus quick task toggles/markers in the mini menu.
- **Task template aggregation**: **Measurement history** summarizes runs, total duration, cumulative delta, average delta, and `$/h` burn rate by normalized task name.
- **Spike alerts, webhooks & status export**: **Settings → Notifications** adds `10 / 15 / 30 / 60`-minute USD spend spike alerts and validated `https://` / local `http://localhost` JSON POST webhooks with test delivery; **Settings → General** adds optional `status-summary.json` export and ~15s idle background WebView2 cold-sleep.
- **Lock/sleep power savings & render caching**: Automatically sets animations to `0 FPS` and pauses background polling on Windows lock or suspend (~3s resume refresh), skips redundant card rebuilds, and caches `AccountCards` via `BitmapCache`.

![Full widget: clean summary with zero-usage enterprise cards collapsed](screenshots/v1.17.1/v117-full-collapse-zero-en.png)

![Settings → General: WebView2 cold-sleep and status summary export](screenshots/v1.17.1/v117-settings-general-en.png)

---

## Task observations and desktop controls

Screenshots below use the actual v1.17.1 WPF controls with the Matrix skin and isolated fictional data.

### Named tasks, delayed settlement & template aggregation

Start a measurement, enter a note or choose a saved template, and wait for the first successful sample before working. Add timeline markers such as “Run tests” or “Switch model” from either the main widget or mini context menu. **End & save measurement** waits for 3 new successful samples, up to 10 minutes, to observe delayed source changes (or finish immediately to skip waiting; timeouts are labeled unconfirmed). **Measurement history** supports **Measure again**, renaming, summaries, sampling-health details, CSV / JSON / PNG exports, and an expandable **Aggregated stats by task name** table.

Use it to observe a bug fix, review, image-generation session, or proposal task. Source latency and concurrent activity affect the delta. Markers are time notes and do not identify model costs; observations are not exact task bills.

![Measurement history: aggregated stats by task name](screenshots/v1.17.1/v117-tasks-aggregation-en.png)

### Independent primary and secondary mini metrics

Use **Mini ▾** or the mini panel context menu to choose the main metric, enable dual metrics, and choose the secondary metric. Monthly total, Today, rolling 24 hours / 7 days, current month, saved-month deltas, and live **1-hour burn rate (`$/h`)** are available without starting a task. **Task delta** and quick **Add stage marker… / End & save measurement** shortcuts in the mini menu are available while a task is active.

![Mini mode: 1-hour burn rate ($/h) secondary metric](screenshots/v1.17.1/v117-mini-rate-en.png)

![Mini context menu with quick task actions](screenshots/v1.17.1/v117-mini-menu-en.png)

### Daily heatmap and monthly archive cards

The main **Months / Heatmap** action opens the corresponding tab inside **Usage forecast**. Choose a month; each cell shows daily observed change. Click a date for its exact amount and sample count. Missing samples are distinct from zero; today and the selection are highlighted. Monthly cards summarize available month-end usage, coverage, busiest day, and saved tasks and can be copied as an image. Daily observed changes may not sum to the source monthly total because gaps are not fabricated.

![Clickable daily heatmap; Chinese preview UI](screenshots/v1.17.1/heatmap-archives-matrix.png)

### Overall forecast, budget pacing, alerts & webhooks

The compact forecast prioritizes projected month-end total, target risk, progress, budget pacing, and concise statistics. It uses Overall month-to-date usage ÷ elapsed UTC quota-month time × total month time. With a USD amount alert enabled, the **Budget Pacing Bar** displays elapsed month time vs spend ratio (`Under pace`, `On track`, `Ahead of pace`, or `Above target`) and remaining daily allowance in both the widget and **Usage forecast**.

![Compact panel: budget pacing bar and remaining daily allowance](screenshots/v1.17.1/v117-compact-pacing-en.png)

![Overall month-end forecast with pacing](screenshots/v1.17.1/v117-forecast-pacing-en.png)

Amount threshold progress remains visible even with muted notifications. Under **Settings → Notifications**, configure cooldowns, local quiet hours, silent mode, reset/interruption/recovery alerts, `10/15/30/60`-minute **short-term spend spike alerts**, and `https://` / local `http://localhost` **webhook notifications** (with a one-click test button).

![Threshold warning](screenshots/v1.17.1/release-warning-en.png)

![Settings → Notifications: spike alerts and webhook setup](screenshots/v1.17.1/v117-settings-notifications-en.png)

### Privacy, animation and desktop placement

Manually hide amounts before sharing a screen: mini values, `status-summary.json` amounts, and task aggregation metrics are masked while progress and status remain; amount-detail views require protection to be turned off. Toggle **Collapse zero-usage enterprise cards** in **Settings → Appearance**, enable growth pulses or freshness frames, pick one of the four **Desktop display presets**, or use **Desktop & tuck** for left/right **24 DIP** edge tucking, **32 DIP** snapping, fullscreen hiding, desktop position lock, and click-through (restore from tray or `Ctrl+Alt+P`).

### Settings, skins, charts & diagnostics

**⋯ → Settings** organizes **General / Skins / Appearance / Warnings / Notifications / Shortcuts / Tasks & time / Desktop & tuck / Updates & links**. Choose language, startup launch, WebView2 cold-sleep, `status-summary.json` export, sampling interval (`15–600s`), digit font, animation FPS/intensity, custom backgrounds, and any of the 22 skins. History retains local Today, rolling 24h/7d, and UTC quota months with hover, pin, zoom, box selection, and change markers. Optional global shortcuts `Ctrl+Alt+T / M / R / H`, tray controls, and independent **⋯ → Connection diagnostics** remain available.

![Settings → Appearance: zero-usage card collapse and display controls](screenshots/v1.17.1/v117-settings-appearance-en.png)

![Integrated skin settings](screenshots/v1.17.1/release-skins-en.png)

![Interactive history](screenshots/v1.17.1/release-hover-en.png)
