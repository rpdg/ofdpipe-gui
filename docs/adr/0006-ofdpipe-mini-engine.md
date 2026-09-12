# ADR-0006 V1 转换引擎改为 ofdpipe-mini

状态：Accepted（2026-09-11，design.md M1–M10）

V1 调用同目录 `ofdpipe-mini.exe`，参数只有绝对输入路径和绝对输出路径，用 exit code 与 stderr 警告行映射状态。放弃全量 `ofdpipe.exe` 的 `--report` JSON、`--quiet`、`--skip-existing`。跳过由 GUI 在启动进程前检查目标 PDF 是否存在。这样 xcopy 第二文件从 ~22 MiB 降到 ~1.9 MiB，且与 mini「无任何 option」的契约一致；代价是没有页数、字体和 schema，警告靠折叠 `warning [Kind]: message`。

## Considered Options

- 继续用全量 `ofdpipe --quiet --report`：结构化更好，但分发重、且用户要求改用 mini。
- GUI 同时支持两种 exe：多一套定位与参数，V1 不值得。
- 省略输出参数、让 mini 默认同目录：与 Flatten / 绝对路径契约冲突，拒绝。

## 关联

design.md 文末「ofdpipe-mini 适配补记」；K3/K5/K6/K8/K9/K12/K15/K22；ADR-0001–0004 中被本节覆盖的 CLI 句。
