# ADR-0005 UI 线程模型与生命周期（STA / FormClosing / 无持久化 / 版本探测）

状态：Accepted（grilling 2026-09-11 锁定，design.md K13、K14、K15、K16）

## Context

`BindingList<ConversionJob>` + `DataGridView` 在线程池线程改 `PropertyChanged` 会抛 `InvalidOperationException`。关窗若在 `IsRunning` 时 Dispose，孤儿 ofdpipe 会继续写用户 PDF，晚到的 UI 延续会碰到已 Dispose 的控件。

## Decision

- **线程模型**：
  - `Program.Main` 同步 `[STAThread]` → `Application.Run(new MainForm())`。禁止 naked `async void Main`。
  - `Progress<ConversionJob>` **必须**在 UI/STA 线程构造（捕获 `SynchronizationContext`）。
  - Start 处理器 `async void` + `try/catch (when !_closing)` → `MessageBox`（退出中静默，J4）。`await _session.RunAsync(...)` **禁止** `ConfigureAwait(false)`；**禁止** `Task.Run(session.RunAsync)`。
  - `ConversionSession` 在 await 后于 UI 线程给 `ConversionJob` 赋值 + `progress.Report`。Runner 只返回 `FileConversionResult`，**绝不**在 `Task.Run` 里写绑定属性。`Task.Run` 只包 `WaitForExit` 循环。
  - `ConversionJob : INotifyPropertyChanged`；被网格/详情读到的每个 set 都 raise。
  - `DataGridView`：必须设置 `SelectionMode = FullRowSelect`、`ReadOnly = true`、`AllowUserToDeleteRows = false`，防止按 Delete 破坏运行中列表，防止点 Cell 时取首行抛越界（J7）。
- **单实例（grilling 2026-09-11，H1 / R4，J10）**：`Program` 类以静态类字段持有命名 `Mutex`（`private static Mutex _appMutex;`，防止 Release 优化导致局部变量在 `Application.Run` 期间被提前 GC 回收，`createdNew` 判定；本地/用户会话名即可，不必 `Global\` 前缀），第二个实例弹「OfdPipe.Gui 已在运行」即退出。两个 GUI 并行转换同一输入/输出会互踩出残破 PDF——比 K23 更糟且无取消确认框背书。
- **FormClosing（PR2 必做）**：`async void OnFormClosing` + `_forceClose` 守卫。
  1. `!IsRunning` → 允许关闭。
  2. 运行中选「否」→ `e.Cancel=true`。
  3. 选「是」→ `_closing=true` → `_cts.Cancel()` → 先禁用整个 UI（`this.Enabled=false`，等待期间禁止再点任何控件，防关闭风暴里重入点击）→ `while(_session.IsRunning) await Task.Delay(50)`（使用 50ms 退避消除 Task.Yield 造成的 100% 单核 CPU 忙等待，J3）→ `_forceClose=true` → `Close()`。不另设 5s 墙钟（Kill 已有 3s 封顶，I1 终结；卡死活进程为已接受风险，但**不得**在 Session 还在写 job 时 Dispose 窗体）。**重入守卫（grilling R3，I4）**：等待期（`_closing` 已 true）再次关闭 → 直接 `e.Cancel=true`，不再弹第二个 MessageBox。
  4. `_closing` 语义（grilling R3，I2）：窗体 Dispose 发生在 `IsRunning==false` 之后，Session 的 job 赋值与 `progress.Report` 全部先于 `Close()` 完成 → **安全，无需 no-op**；真正可能迟到的是已入队的 progress 回调与版本探测 continuation → `MainForm` 的 `OnJobUpdated` handler 与 `TryGetVersionAsync` continuation 以 `if (_closing || IsDisposed) return` 自守卫。Core `RunAsync` 签名不变。
- **运行控制防重入（grilling 2026-09-11，G1）**：`RunAsync` 入口必须防重入——若 `IsRunning` 已为 true，直接返回（不启动第二个会话），使能逻辑不得只靠 finally 里刷新按钮兜底。Start 处理器**第一行**就同步禁用「开始」（及相关控件），等不得 `IsRunning` 生效，消除双击竞态。这是 ADR-0002「并发=1」的执行保障。
- **单轮 CTS（grilling 2026-09-11，I3）**：每次「开始」新建 `CancellationTokenSource`；取消 / FormClosing 作用于**本轮** CTS；`RunAsync` 结束后 dispose。已取消的 token 不可复用，否则下一轮在 `ConvertAsync` 前立即 break、静默空转（全部行保持 Pending）。
- **拖放守卫（grilling 2026-09-11，H2）**：运行期 `IsRunning` 时拖放 drop handler 直接 return（可选叠加 `AllowDrop=false`）——按钮禁用不等于窗口不接 drop，防止运行中改列表。
- **无持久化（K14）**：V1 不写 AppData 设置。每次启动：sidecar、不跳过、输出目录空。避免 U 盘拷走后仍读本机 AppData。
- **版本探测（K15）**：`Shown` 启动 `TryGetVersionAsync`（best-effort，不 `Wait`，3s 超时 TryKill，读 stdout）；失败/空串 → 状态栏「版本未知」，永不阻止启动。失败/超时不抛给 UI。
- **未处理异常（K16）**：Start 处理器 `try/catch (when !_closing)`；其余走 WinForms 默认。无日志服务；结果在网格；可「复制错误到剪贴板」。
- **取消确认（grilling R5，L1）**：工具栏「取消」先弹确认框，文案与 FormClosing 同等点名「覆盖已有 PDF 时原文件可能已损坏」，动词为「确定取消？」。否 → 不 `cts.Cancel()`。是 → `cts.Cancel()`。确认时**不**禁用整个窗体（取消后用户还要看网格；这与 FormClosing 的 `this.Enabled=false` 不同）。
- **打开所在文件夹（grilling R5，L3）**：右键菜单对规划的 **输出 PDF** 路径执行 `explorer.exe /select`。不是源 OFD。文件可不存在；父目录不存在才 MessageBox。

## Consequences

- 正面：绑定安全；关窗不遗孤进程；xcopy无 AppData 残留。
- 代价：关窗等待至多 ≈ Kill 3s 封顶 + 当前进程收尾（I1 保证 kill 路径无无限挂起）；`async void` handler 异常处理靠局部 try/catch（已接受，V1 范围）。

## 关联

design.md §线程模型；§运行控制与按钮使能；§FormClosing / 进程寿命；§Key Decisions K13/K14/K15/K16。
