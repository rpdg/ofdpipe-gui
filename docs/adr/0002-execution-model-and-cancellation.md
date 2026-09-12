# ADR-0002 执行模型与进程监督（一文件一进程 / 取消 / 数据丢失）

状态：Accepted（grilling 2026-09-11 锁定，design.md K4、K5、K9、K10、K12、K20、K23）

## Context

作业列表跨盘、跨文件夹；每行需要独立 exit/JSON 结果；取消要能打断正在写用户 PDF 的进程；缺输入文件时 CLI 不写 report。

## Decision

- **一文件一进程，并发=1**。主路径不用 ofdpipe 目录模式（需 staging 树、改变路径语义、部分失败 exit 1 难铺到任意列表）。目录模式不进 V1。
- **调用串（ADR-0007）**：标准 `ofdpipe --quiet --report <temp.json> "<in>" "<out>"`；迷你 `ofdpipe-mini "<in>" "<out>"`。均绝对路径，均不传 `--skip-existing`。PSI：`UseShellExecute=false`、`CreateNoWindow=true`、重定向 stdio。`-V` 打在已选 exe 上。
- **temp 报告**：仅标准引擎写 `%TEMP%\OfdPipeGui\report-{guid}.json` 并 `finally` 删除。迷你不写。两边都必须按步骤 1–6 先排空管道（迷你 stderr 更大）。
- **取消**：Start + 启动 CopyToAsync 之后、WaitForExit **之前** `cancellationToken.Register(TryKill)`。`TryKill` 仅当 `!HasExited` 才 `Kill`，同时捕获 `InvalidOperationException` 与 `Win32Exception` 防护退出边缘异常（J2）；`result.Killed=true` 仅当真对活进程 Kill。Kill 后 `WaitForExit(3000)` 封顶，不二次 Kill。**Kill 路径终结（grilling R3，I1）**：封顶后仍 `!HasExited` → `p.Dispose()` 关管道句柄，drain 任务 fault 完成；drain 的 `await` 一律 try/catch；kill 路径不读 temp report（映射规则 1 优先）——取消后 UI 必在 ~3s 内拿回控制权，OS 层面僵尸进程残留仍为已接受风险，但不再阻塞 UI。**killed 可见性与内存屏障（I9/J1）**：标志采用 `int killedFlag` + `Interlocked.Exchange`/`Volatile.Read`，禁用局部裸 bool 防止 Release 优化被寄存器缓存。
- **管道排空**：固定顺序 1–6（Start → CopyToAsync ×2 → Register TryKill → WaitForExit → await copy → UTF-8 解码）。**禁止** WaitForExit 后再读管道（满则死锁）；**禁止** BeginErrorReadLine 作为唯一读取手段。仅 UTF-8，不做 GBK 回退。
- **K20 删除不完整输出**：启动前记录目标 `exists + LastWriteTimeUtc + FileLength`；Kill 后 `ShouldDeleteOutput`（纯函数）命中（新出现/时间戳变/大小变）即删 `.pdf`，补偿 FAT32 2s 时间戳精度边界，删除操作加微重试与异常吸收（J5）。未改动的已有文件不删。
- **K23 接受原地覆盖数据丢失**：默认覆盖时 ofdpipe 直接截断目标 PDF；中途取消会删掉已改写文件，原内容**无法恢复**。V1 不做 temp-then-replace（那会改变 `--skip-existing` 语义）。要保原件必须勾选跳过。
- **Runner 不抛 / 无假 Running（grilling R5，L4）**：`ConvertAsync` 不得向外抛——启动失败进 `StartException`，其它进 `ParseError` / stderr 字段。`ConversionSession` 每行 `try/finally`：离开时若仍 `Running` → `Failed` + 异常原文，然后**继续**后续 Pending（与行级 Win32 启动失败一致）。禁止 `IsRunning==false` 后列表里还留着无法重试、无法移除的「转换中」。

## Consequences

- 正面：每行独立结果；取消粒度=当前文件；进度可控。
- 代价：默认覆盖 + 取消 = 用户数据不可逆（**有意的产品取舍**，取消确认框与 FormClosing 文案均点名）。
- 风险面：Kill 后卡死进程、CLI 自有 temp 残留 —— 已接受，GUI 不扫 CLI 工作目录。（I1）卡死进程不再阻塞 UI：kill 路径 3s 封顶后终结。

## 关联

design.md §转换时序；§进程启动契约；§Key Decisions K4/K5/K9/K10/K12/K20/K23；§风险表。
