# ADR 索引 — OfdPipe GUI

所有 ADR 的输入源为 `docs/design.md` 与 grill-with-docs 访谈产出（2026-09-11，R1–R5 + mini 适配）。产品决策在 grilling 锁定（K1–K23 + G/H/I/J/L + M + N）。启动探测以 ADR-0007 为准；迷你调用面以 ADR-0006 为准。

| ADR | 标题 | 状态 |
|-----|------|------|
| 0001 | 运行时与分发形态（xcopy 两文件 + x64） | Accepted |
| 0002 | 执行模型与进程监督（一文件一进程 / 取消 / 数据丢失） | Accepted |
| 0003 | 状态机与重试（exit/stderr 映射 / 重试） | Accepted |
| 0004 | 输出路径策略（Sidecar / Flatten 消歧） | Accepted |
| 0005 | UI 线程模型与生命周期（STA / FormClosing / 无持久化） | Accepted |
| 0006 | 迷你引擎被选中时的调用与映射 | Accepted |
| 0007 | 启动探测双 CLI 引擎 | Accepted |

## 开放问题

无。访谈已于 2026-09-11 R5 收口；mini 契约 M；双引擎探测 N1–N10 / ADR-0007。

## round 1 修订（2026-09-11）

- 0001：版本对等软警告（G3）
- 0003：重试两步、不自动开跑（G4b）
- 0004：flatten 无关文件覆盖确认（G4a）
- 0005：`RunAsync` 防重入 + Start 首行禁按钮（G1）；FormClosing 等待期禁 UI（G2）
- G5（性能）用户裁定不采纳，不记录。

## round 2 修订（2026-09-11）

- 0003：终态行「重新转换」入口（H3）
- 0005：单实例命名 Mutex（H1）；运行期拖放守卫（H2）
- glossary 新增「重新转换」「单实例」词条 + 不变式；README 同步。

## round 3 修订（2026-09-11）

- 0002：I1 kill 路径终结（3s 封顶后 `p.Dispose()` + drain 吞异常 + killed 路径不读 report）；I9 `killed` 跨线程可见性（Interlocked/volatile）
- 0003：I5「重新转换」UI 入口 = 行右键菜单（终态行）；I6 复核 H3 不破坏 flatten 命名稳定性
- 0005：I2 `_closing` 语义修正（Session 写入安全；handler 自守卫，Core API 不变）；I3 单轮 CTS；I4 FormClosing 重入守卫
- 0001：I7 预期版本命名常量（随发布更新）
- glossary：新增「Kill 路径终结（I1）」「单轮 CTS（I3）」词条；「串行」不变式放宽为「转换进程」（I10）；「Killed」词条补 I9；I8/I11 落 design.md

## round 4 深度推理评审（2026-09-11）

- 0002：J1 `killedFlag` 内存屏障（`int` + `Interlocked.Exchange`/`Volatile.Read` 规避 Release 编译 JIT 寄存器缓存）；J2 `p.Kill()` 的 `Win32Exception` 保护；J5 `OutputSnapshot` 引入 `FileLength` 与删除微重试（补偿 FAT32 2s 时间戳精度）
- 0005：J3 `OnFormClosing` 采用 `await Task.Delay(50)` 消除异步自旋 100% CPU；J4 Start 处理器 `catch when (!_closing)` 模态弹窗保护；J7 `DataGridView` 只读与按键防护（`FullRowSelect` / 禁 Delete 删行）；J10 `Program.Main` 静态类字段持有 `_appMutex` 防提前 GC
- design.md：J6 `ReportItem` 标量字段可空化（`int?` 防 0 误显）；J8 Flatten 候选无界迭代生成器；J9 `ClearResultFields` 批量更新事件风暴抑制
- glossary：同步 `OutputSnapshot`、`Killed`、`单实例（Mutex）` 等词条

评审全集：K1–K23 + R1（G1–G5）+ R2（H1–H3）+ R3（I1–I11）+ R4（J1–J10）+ R5（L1–L5）。进入 PR 实施阶段（仍需明确「开始实现」）。

## round 5 grill-with-docs（2026-09-11）

- 0001：版本对等比较规则为 `Trim()` 后 Ordinal 等于 `ofdpipe {ExpectedCliVersion}`（L5；随后 M8 改为 `ofdpipe-mini` 前缀）
- 0002：`ConvertAsync` 不抛；Session 禁止假 `Running`，抛错后续继续（L4）
- 0003：页数/耗时仅成功两态写入；跳过/失败/取消空白（L2）
- 0005：取消按钮与 FormClosing 同等确认（L1）；「打开所在文件夹」= 输出 PDF（L3）
- design.md：文末新增「grill-with-docs R5 评审补记」；对齐 R4 正文漂移（Yield→Delay、FileLength、`int?`、CurrentRow）
- glossary：新增版本对等 / 取消确认 / 标量列映射 / 打开所在文件夹 / 假 Running 禁止；不变式「无假 Running」

## ofdpipe-mini 适配（2026-09-11）

- **0006**（新）：V1 引擎改为 `ofdpipe-mini.exe`；两路径、无 option；exit+stderr 映射；GUI 侧跳过；无 JSON/DCJS
- 0001：定位/zip/版本前缀改为 mini
- 0002：调用串去掉 `--report`/`--quiet`/`--skip-existing`
- 0003：映射表改为 exit code + `warning [` 行
- 0004：跳过改为 Session `File.Exists`
- design.md 文末「ofdpipe-mini 适配补记」（M1–M10）；glossary 同步

## 双引擎探测（2026-09-11）

- **0007**（新）：启动 `ofdpipe.exe` 优先，否则 mini；同一主窗；跳过仍 GUI 预检查
- 0006：降为「迷你被选中时的契约」，M1 只认 mini 被 0007 部分取代
- 0001–0003：定位、调用串、映射按引擎分支
- design.md 文末「双引擎探测补记」（N1–N10）

## round 6 复核 grill-with-docs（2026-09-12）

无新 ADR，无新产品裁决 —— 对 N1–N10 收口后的设计做全量再推演，frontier 仍为空，仅修正 glossary 双引擎同步漂移：

- 复核通过：WaitForExit/TryKill 顺序（Register 先于等待、Kill 与等待并发、`killedFlag` Interlocked、4b Dispose 终结 drain）；管道 1–6 先排空（mini 13 KiB stderr 不死锁）；flatten `used` 全路径种子（含「重新转换」行再分配，I6）；`Progress<T>` STA 构造 + 禁 `ConfigureAwait(false)`；FormClosing `Dispose` 晚于 `!IsRunning`；`ShouldDeleteOutput` 大小/时间戳双比对（FAT32）。
- glossary：`FileConversionResult` 补回标准引擎的 `Report`/`ParseError`（N6）；`WarningParser`/`exit_class` 标注引擎适用范围；新增 `ReportParser` 词条。
- **实施（2026-09-12）**：用户明确指令「开始」。PR1–PR3 完成——`OfdPipe.Core`/`OfdPipe.Gui`/`OfdPipe.Core.Tests` 三项目；编译干净（0 警告 0 错误）；49 单测全绿；Gui x64 PE（0x8664）且无 `OfdPipe.Core.dll`；实机对 `sample.ofd` 验证两引擎契约（标准 JSON ok 1 页/162 警告/3 字体；迷你 162 行分 106/54/2）；`dist/OfdPipe.Gui-1.0.0.zip` 含 Gui.exe + config + ofdpipe.exe + ofdpipe-mini.exe；GUI 冒烟启动/响应/优雅关闭通过。

## ofdpipe-trial 兜底（2026-11-30）

用户指令（非 ADR 级裁决，引擎复用 `Mini`，无新产品裁决）：

- 启动探测三段式：`ofdpipe.exe` → `ofdpipe-mini.exe` → （兜底）`ofdpipe-trial.exe`。trial 仅当前两份都没有时选用；契约同迷你（仅两路径，exit + stderr 为真相），产品名 `ofdpipe-trial`。
- `OfdPipeLocator` 新增 `TrialExeName` 常量与兜底分支；`DetectedCli.ProductName` 文档扩为三值；`Program` 缺失提示点名三个文件名；Gui csproj F5 拷贝规则加入 `ofdpipe-trial.exe`（有哪份拷哪份，与定位清单保持一致）。
- glossary 新增「ofdpipe-trial（试用兜底）」词条，CliEngine/版本对等/托管单 exe 词条同步。

## 状态定义

- **Proposed**：访谈中提出、待裁决。
- **Accepted**：已锁定（本表默认）。
- **Superseded**：被后续 ADR 取代。
- **Deprecated**：不再适用。
