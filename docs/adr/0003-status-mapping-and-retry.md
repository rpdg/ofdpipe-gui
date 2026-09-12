# ADR-0003 状态机与重试（按引擎映射 / 重试）

状态：Accepted（grilling 2026-09-11 锁定，design.md K6、K18）

## Context

`sample.ofd` 成功但有 162 条 stderr 警告 → 要标成「成功(警告)」而非普通成功。mini 无 JSON / `--skip-existing`：跳过由 GUI 预检查；成败看 exit code。重试不能把旧警告/说明留在网格。

## Decision

- **公共前缀 + 按引擎分支**（ADR-0007）：
  1. Session 预检查：`SkipExisting && File.Exists(OutputPath)` → `Skipped`（不调 CLI；两种引擎相同）
  2. `result.Killed == true` → `Cancelled`
  3. 进程从未启动 → `Failed`
  4. **标准**：JSON `items[0]`（`exit_class` / `ok` / `warning_count`）；无 JSON → Failed + stderr
  5. **迷你**：`ExitCode == 0` 且 stderr 含 `warning [` → `SucceededWithWarnings`；exit 0 无 warning → `Succeeded`；其他 Failed + stderr
- **刻意不**把「`ct.IsCancellationRequested`」单独放进成功分支。ct 只经 `Register(TryKill)` 在等待期间起作用；进程先退出、用户后取消 → `Killed=false` → 仍按 exit + stderr。
- **取消调度**：遍历开始时快照的 Pending 作业；`ConvertAsync` 前 ct 已取消 → break（本行及后续保持 Pending）；**不**在 ConvertAsync 前预检查后继续跑——避免进程启动后才发现 ct。
- **重试（K18）**：「重试失败」把 `Failed`/`Cancelled` 置回 `Pending` 并 `ClearResultFields()`；进入 `Running` 时再清一次。已成功/跳过不动。
  - **两步确认（grilling 2026-09-11，G4）**：「重试失败」只把行置回 `Pending`，**不**自动开跑——用户必须再点「开始」。保持显式启动，避免误触发。
- **重新转换（grilling 2026-09-11，H3）**：对终态行（`Succeeded` / `SucceededWithWarnings` / `Skipped`）提供「重新转换」：置回 `Pending` + `ClearResultFields()`，复用重试语义；`OutputPath` 由下一次 `Apply` 决定。补上状态机缺失的「终态 → 待处理」入口（否则唯一路径是删行再加）。**UI 入口（grilling R3，I5）**：行右键菜单「重新转换」，仅终态行可用；双击保留「打开 PDF」；「重试失败」按钮不变（仅 `Failed`/`Cancelled`）。**命名稳定性（I6 复核）**：列表顺序不变、贪心分配确定 ⇒ 重新转换的行再分配得同名；仅「删行再加」可换位改名（K11 已接受）。
- **`ClearResultFields`**：清警告计数/分组/字体/错误/消息/页数/耗时/exit 字段；保留 `Id`/`SourcePath`；`OutputPath` 由下一次 `Apply` 决定。
- **页脚/进度**：页脚对**全表** LINQ；ProgressBar 只用本轮 runIds 快照（`Maximum`=快照 Pending 数，`Value`=快照内已入终态数）。
- **标量列映射（L2 / N7）**：`ElapsedMs` 两边 Stopwatch，仅成功两态。`PageCount`/`Fonts` 仅标准引擎从 JSON 填；迷你保持空/隐藏字体区。`WarningCount`：标准用 JSON，迷你用折叠行数。

## Consequences

- 正面：162 警告不淹没 UI；skip 不启动进程；重试干净。
- 边界：mini 无 `--strict`、无页数/字体；exit 0 带 warning 一律成功(警告)。

## 关联

design.md §作业状态机；§映射规则表；§Key Decisions K6/K18；§数据模型（warnings/fonts 空合并）。
