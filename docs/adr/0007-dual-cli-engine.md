# ADR-0007 启动探测双 CLI 引擎

状态：Accepted（2026-09-11，design.md N1–N10）

启动时只看 GUI 同目录：有 `ofdpipe.exe` 则用标准引擎（`--report` JSON、页数/字体）；否则有 `ofdpipe-mini.exe` 则用迷你引擎（两路径 + stderr 折叠）；都没有则退出。两份都在时标准优先。同一主窗，能力随引擎变，不做成两套界面。跳过一律 GUI `File.Exists`，不传 `--skip-existing`。引擎在 `Program.Main` 冻结，运行中不换。

这样一份 GUI 能吃标准包或迷你包；代价是 Core 里两套参数与两套映射，必须按 `CliEngine` 分支而不能混用 flag。

## Considered Options

- 只支持 mini（ADR-0006 M1）：分发更简单，但有标准 exe 时浪费页数/字体/JSON。
- 启动让用户选引擎：多一步，也容易和文件夹里实际文件不一致。拒绝。
- 两套 Form：布局相同，维护加倍。拒绝。

## 关联

design.md「双引擎探测补记」；部分取代 ADR-0006 的「V1 只认 mini」。迷你被选中时的调用面仍见 ADR-0006。
