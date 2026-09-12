# ADR-0006 V1 转换引擎改为 ofdpipe-mini

状态：Accepted（2026-09-11，design.md M1–M10）；启动选择被 **ADR-0007 部分取代**（不再「V1 只认 mini」）。本节仍约束 **迷你引擎被选中时** 的调用与映射。

当探测结果为 Mini 时：调用同目录 `ofdpipe-mini.exe`，参数只有绝对输入/输出路径，用 exit code 与 stderr 警告行映射状态。不向 mini 传 `--report` / `--quiet` / `--skip-existing`。跳过由 GUI 在启动进程前检查目标 PDF。代价是没有页数、字体和 schema。

## Considered Options

- 继续用全量 `ofdpipe --quiet --report`：结构化更好，但分发重、且用户要求改用 mini。
- GUI 同时支持两种 exe：已由 ADR-0007 采纳（当时视为不值得，后因产品需要重开）。
- 省略输出参数、让 mini 默认同目录：与 Flatten / 绝对路径契约冲突，拒绝。

## 关联

design.md 文末「ofdpipe-mini 适配补记」；K3/K5/K6/K8/K9/K12/K15/K22；ADR-0001–0004 中被本节覆盖的 CLI 句。
