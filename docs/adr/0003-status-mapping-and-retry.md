# ADR-0003 状态机与重试（JSON 为真相 / 映射优先级）

状态：Accepted（grilling 2026-09-11 锁定，design.md K6、K18）

## Context

`sample.ofd` 成功但有 162 条 hard 警告 → 要标成「成功(警告)」而非普通成功。`--skip-existing` 的 JSON `ok=true` 但 `exit_class=skipped`，必须先看 exit_class。重试不能把旧警告/说明留在网格。

## Decision

- **以 JSON `items[0]` 为映射真相**，不以进程 exit code 决定成败。exit code 只用于「无 JSON / 解析失败」的 fallback。
- **映射优先级（自上而下第一条命中）**：
  1. `result.Killed == true`（真对活进程 Kill）→ `Cancelled`
  2. 进程从未启动（Win32 异常）→ `Failed`（异常 Message）
  3. 无 JSON / 反序列化失败 → `Failed`（stderr 原文，网格截断 4 KiB，详情全文）
  4. `items[0].exit_class == "skipped"` → `Skipped`（即使 `ok==true`）
  5. `ok==true` 且 `warning_count>0` → `SucceededWithWarnings`（去重 kind 摘要，如 `MissingResource ×162`）
  6. `ok==true` 且 `warning_count==0` → `Succeeded`
  7. 其他 → `Failed`（优先 `items[0].error`，否则 stderr）
- **刻意不**把「`ct.IsCancellationRequested`」或「exit code」放进成功/跳过分支。ct 只经 `Register(TryKill)` 在等待期间起作用；进程先退出、用户后取消 → `Killed=false` → 仍按 JSON。
- **取消调度**：遍历开始时快照的 Pending 作业；`ConvertAsync` 前 ct 已取消 → break（本行及后续保持 Pending）；**不**在 ConvertAsync 前预检查后继续跑——避免进程启动后才发现 ct。
- **重试（K18）**：「重试失败」把 `Failed`/`Cancelled` 置回 `Pending` 并 `ClearResultFields()`；进入 `Running` 时再清一次。已成功/跳过不动。
  - **两步确认（grilling 2026-09-11，G4）**：「重试失败」只把行置回 `Pending`，**不**自动开跑——用户必须再点「开始」。保持显式启动，避免误触发。
- **重新转换（grilling 2026-09-11，H3）**：对终态行（`Succeeded` / `SucceededWithWarnings` / `Skipped`）提供「重新转换」：置回 `Pending` + `ClearResultFields()`，复用重试语义；`OutputPath` 由下一次 `Apply` 决定。补上状态机缺失的「终态 → 待处理」入口（否则唯一路径是删行再加）。**UI 入口（grilling R3，I5）**：行右键菜单「重新转换」，仅终态行可用；双击保留「打开 PDF」；「重试失败」按钮不变（仅 `Failed`/`Cancelled`）。**命名稳定性（I6 复核）**：列表顺序不变、贪心分配确定 ⇒ 重新转换的行再分配得同名；仅「删行再加」可换位改名（K11 已接受）。
- **`ClearResultFields`**：清警告计数/分组/字体/错误/消息/页数/耗时/exit 字段；保留 `Id`/`SourcePath`；`OutputPath` 由下一次 `Apply` 决定。
- **页脚/进度**：页脚对**全表** LINQ；ProgressBar 只用本轮 runIds 快照（`Maximum`=快照 Pending 数，`Value`=快照内已入终态数）。
- **标量列映射（grilling R5，L2）**：仅 `Succeeded` / `SucceededWithWarnings` 写入 `PageCount` / `ElapsedMs`。`Skipped` / `Failed` / `Cancelled` 保持 `null`（网格空白）。`WarningCount` 仍按 JSON（无则 0）。skipped JSON 虽带 `total_pages: 0`，不得显示为页数 0——「尚未转换」与「零页」不是一回事。J6 的 DTO `int?` 只覆盖字段缺失，不覆盖 JSON 显式 0。

## Consequences

- 正面：162 警告不淹没 UI；skip 不被误标成功；重试干净。
- 边界：`hard=true` 警告不单独导致失败（V1 无 `--strict`）；`schema_version != 1` 仍尽力读已知字段，除非连 items 都没有。

## 关联

design.md §作业状态机；§映射规则表；§Key Decisions K6/K18；§数据模型（warnings/fonts 空合并）。
