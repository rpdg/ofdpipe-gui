# OfdPipe GUI — 术语表

状态：Draft（grill-with-docs 2026-09-11 起维护，R5 收口）。随 ADR 更新。

| 术语 | 定义 |
|------|------|
| **ofdpipe** | 本工具的转换引擎：Rust 编写的 x64 console 程序（`0.1.0-beta.2`），把 OFD 转 PDF。GUI 不解析 OFD，只监督其进程。 |
| **OfdPipe.Gui（Gui）** | 本仓库交付的 WinForms x64 WinExe。作业列表 + 进程监督器，不是 OFD 解析器。 |
| **OfdPipe.Core（Core）** | 无 WinForms 依赖的逻辑源码集（classlib 供测试单独编译）。**运行时不存在 `OfdPipe.Core.dll`** —— Core 的 `.cs` 被 Compile-Link 编入 `OfdPipe.Gui.exe`。 |
| **ConversionJob** | 一个输入文件的工作行。持有 `Id`、`SourcePath`、`OutputPath`、`Status` 与结果字段，实现 `INotifyPropertyChanged`，绑定进 `BindingList`。 |
| **JobStatus** | 作业状态：`Pending / Running / Succeeded / SucceededWithWarnings / Skipped / Failed / Cancelled`。网格以中文显示：待处理 / 转换中 / 成功 / 成功(警告) / 跳过 / 失败 / 已取消。 |
| **Sidecar 输出** | 默认输出模式：`foo.ofd` → 同目录 `foo.pdf`（`Path.Combine` 后与原字串等价，Windows 上同一路径）。 |
| **Flatten 输出** | 指定目录输出模式。输出名做**列表内**消歧：`foo.pdf` → `{parent}_foo.pdf` → `{parent}_foo_{n}.pdf`（n 从 2）。消歧**只看列表中规划名，不扫描磁盘**。 |
| **used 集合（K11）** | Flatten 消歧的去重集合。**只存 `GetFullPath` 后的完整路径**（OrdinalIgnoreCase），禁止把裸文件名与全路径混入同一集合。非 Pending 行已有的 `OutputPath` 作种子，防止重试/重排覆盖已成功 PDF。 |
| **输出模式/输出目录** | 单选「与源文件同目录」或「指定目录+浏览」。运行中禁止切换（按钮禁用）。 |
| **SkipExisting（跳过已存在 PDF）** | 复选框 → 传 `--skip-existing`。CLI 对已存在目标返回 `exit_class="skipped"`、`ok=true`、exit 0。必须**先匹配 skipped** 再判断成功，否则会误标成功。 |
| **ConversionSession（Session）** | 串行执行器：遍历 `Status==Pending` 的作业，一次一个，并发=1。`IsRunning` 在 `RunAsync` 入口置 true、`finally` 复位。禁止 `ConfigureAwait(false)`、禁止被 `Task.Run` 包裹。 |
| **OfdPipeProcessRunner（Runner）** | 进程监督单点：编号步骤 1–6（Start → CopyToAsync stdout/stderr → `ct.Register(TryKill)` → WaitForExit → await copy → UTF-8 解码）。只返回 `FileConversionResult`，**不改** `ConversionJob`。 |
| **FileConversionResult** | runner 的纯产物：`Killed / ExitCode / StandardErrorText / StandardOutputText / Report / ParseError / OutputBefore / DeletedIncompleteOutput / StartException`。状态机以它为输入。 |
| **ReportDocument（`--report` JSON）** | CLI 结构化结果，schema_version 1：`summary` + `items[]`。单文件调用只读 `items[0]`。DCJS 反序列化，`DataMember(Name=…)` 对齐 snake_case。 |
| **exit_class** | JSON item 字段：`success` / `skipped` / `error`。是**跳过分支的第一判断依据**，先于 `ok`。 |
| **WarningGroup** | 解析后折叠的警告：`(Kind, Message, Count, Hard, Location)`。丢弃原始 162 条列表，网格只显示计数，详情按 kind/message 聚合显示。 |
| **FontRecord** | 字体记录：`(Name, Missing, HitCount, Source)`。详情面板显示。 |
| **OutputSnapshot** | 启动前对目标 `.pdf` 的采样：`(Existed, LastWriteTimeUtc, FileLength)`。取消 Kill 后用于 `ShouldDeleteOutput` 判断（结合大小与时间戳双重校验以补偿 FAT32 2秒精度边界，J5）。 |
| **ShouldDeleteOutput / OutputCleanup** | 纯函数：启动前快照 vs 进程后状态 → 是否删除不完整输出。任何 true 条件（新出现 / 时间戳变了 / 大小变了）都删。清理加重试以防内核锁延迟。K23 接受由此带来的数据丢失。 |
| **Killed** | `FileConversionResult.Killed`：**仅当** `TryKill` 回调对**仍存活**的进程真正调用了 `Kill` 才为 true。进程已自行退出则 false，即使此后 ct 被设。Killed=true → 作业 `Cancelled` 且循环 break。（I9/J1）标志采用 `int killedFlag` + `Interlocked.Exchange`/`Volatile.Read` 原语，禁用局部裸 bool。 |
| **runIds（本轮快照）** | 点「开始」瞬间 `Status==Pending` 的 `Id` 列表（不可变快照）。ProgressBar `Maximum=runIds.Count`，`Value=runIds 中已进入终态` 的个数。防止 `Value > Maximum` 崩溃。 |
| **ClearResultFields** | 重试/进入 Running 前清空结果字段（警告、字体、错误、消息、页数、耗时、exit 相关），保留 `Id/SourcePath`。批量重置时抑制 `BindingList` 事件风暴（J9）。K18。 |
| **重新转换** | 对终态行（成功 / 成功(警告) / 跳过）显式置回 `Pending` + `ClearResultFields()` 的动作，复用重试语义；`OutputPath` 由下一次 `Apply` 决定。补上「终态 → 待处理」入口（grilling H3）。UI 入口：行右键菜单，仅终态行可用；双击保留「打开 PDF」（I5）。 |
| **Kill 路径终结（I1）** | kill 路径 3s 封顶后仍 `!HasExited` → `p.Dispose()` 关管道句柄（drain 任务 fault 完成）；drain `await` 一律 try/catch；kill 路径不读 temp report（映射规则 1 优先）。取消后 UI 必在 ~3s 内拿回控制权，僵尸进程不再阻塞 UI。`tryKill` 防护 `Win32Exception`（J2）。 |
| **单轮 CTS（I3）** | 每次「开始」新建 `CancellationTokenSource`；取消 / FormClosing 作用于本轮 CTS；`RunAsync` 结束后 dispose。已取消 token 不可复用（否则下一轮静默空转）。 |
| **单实例（Mutex）** | `Program.Main` 以静态类字段持有命名 Mutex（`private static Mutex _appMutex`，防 GC 提前回收，J10）保证单实例；第二实例弹「已在运行」即退。防止两个 GUI 并行转换同一输入/输出互踩（grilling H1）。 |
| **TryGetVersionAsync** | 首次显示时 best-effort 探测 `-V`（同 K5 flags，读 stdout，3s 超时 TryKill）。失败/超时/空串 → 状态栏「版本未知」；与预期不匹配 → 版本软警告。均**永不**阻止启动。**禁止**在 UI 线程同步 Wait。 |
| **版本对等（L5）** | `stdout.Trim()` 区分大小写地等于 `ofdpipe {ExpectedCliVersion}`。相等才算匹配；不用 `Contains`。 |
| **取消确认（L1）** | 工具栏「取消」与 FormClosing 使用同等风险文案（点名覆盖已有 PDF 可能无法恢复）。否 → 不取消。确认时不禁用整个窗体。 |
| **标量列映射（L2）** | 仅成功 / 成功(警告) 写入页数与耗时；跳过 / 失败 / 已取消保持空白。警告计数仍按 JSON。 |
| **打开所在文件夹（L3）** | 右键菜单项：对规划的输出 PDF 路径 `explorer /select`。不是源 OFD。 |
| **假 Running 禁止（L4）** | `ConvertAsync` 不向外抛。Session 每行离开时不得仍为 `Running`；否则标 Failed 并继续后续 Pending。 |
| **DataContractJsonSerializer（DCJS）** | BCL JSON 序列化器；`IsRequired=false` 容忍 `output:null`、省略成员。不引入 Newtonsoft.Json / System.Text.Json（xcopy 无第三方 DLL）。 |

## 不变式

- **串行**：任意时刻至多一个 Session 在跑；至多一个 ofdpipe **转换**进程由 GUI 管理（`-V` 探测为 best-effort 旁路进程，3s 内自杀、无写盘，不计入——I10）。
- **单实例**：任意时刻至多一个 GUI 进程（命名 Mutex 保障），因此至多一个 Session、至多一个受管 ofdpipe **转换**进程（I10）。
- **UI 线程唯一写者**：`ConversionJob` 的所有赋值都在 UI 线程（Session await 后、`Progress<T>` 回调）。Runner 在 `Task.Run` 里绝不碰绑定属性。
- **两文件事实**：运行时托管面只有 `OfdPipe.Gui.exe`（+ `.config`），以及同目录 `ofdpipe.exe`。任何设计不得再引入运行时托管 DLL。
- **CLI 是唯一转换来源**：GUI 不解析 OFD、不译 CLI/JSON 错误、以 `items[0]` 为单文件真相。
- **无假 Running**：`IsRunning==false` 时作业列表中不得仍有 `Status==Running` 的行（L4）。
