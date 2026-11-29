# v1.15.1：ARM64 WebView2 稳定性与内存修复

## 修复

- ARM64 默认保留嵌入式 WebView2，使用软件渲染避免旧版 WebView2 子进程异常。
- 串行化刷新、登录和页面停靠操作，避免并发导航导致崩溃或状态竞争。
- `--login` 和“连接 Microsoft 账户”即使已有缓存数据也会打开登录页。
- 采样成功后将浏览器页面停靠到空白页并启用低内存目标，下次刷新再恢复数据页。
- 延迟矩阵资源初始化，复用冻结画刷与渲染缓存，减少空闲期间重复图形工作。

## 验证

- 原生 ARM64 Release 构建：0 warnings / 0 errors。
- 页面解析测试 12/12 通过，SSO 路由测试 9/9 通过。
- 本机正式安装验证数据状态从缓存变为 `live`，并写入新用量快照。
- 60 秒观察期间进程保持响应，无新 WebView2 崩溃弹窗。

升级不会删除历史、偏好设置或 WebView2 登录目录。如果公司网络或 VPN 不可用，内部数据域名仍无法解析；应用会保留最近一次成功数据并自动重试。

## ARM64 stability and memory fix

This patch keeps embedded WebView2 enabled on ARM64, uses stable software rendering, serializes browser work, and parks the page at `about:blank` after a successful refresh. Login now opens even when cached usage exists. Matrix assets, frozen brush caches and tray updates are also reduced to lower idle memory and repeated UI work.

Validation: ARM64 Release build with zero warnings/errors; 12 parser tests and 9 SSO tests passing; installed copy reached `live` and refreshed its consumption snapshot without a WebView2 crash during a 60-second observation.
