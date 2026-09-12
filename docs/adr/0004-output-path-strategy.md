# ADR-0004 输出路径策略（Sidecar / Flatten 消歧）

状态：Accepted（grilling 2026-09-11 锁定，design.md K11、K19；flatten 名规则经 round 2 修订）

## Context

Sidecar（默认）天然无碰撞。Flatten 需要整个列表内输出唯一，且重试/部分成功后再开始**不得覆盖已成功的 PDF**——GUI 跳过预检查若把另一 Pending 分到已成功路径，会错误地「跳过」或覆盖。

## Decision

- **Sidecar**：`Path.Combine(GetDirectoryName(sourceFull), GetFileNameWithoutExtension(sourceFull) + ".pdf")`。同目录同 basename 即同一路径，添加时全路径去重即天然唯一。
- **Flatten 算法 `OutputPathResolver.Apply(jobs, options)`**：
  - `used` **只存 `GetFullPath` 后的完整路径**（OrdinalIgnoreCase）。**禁止**把裸文件名（`foo.pdf`）与全路径混进同一集合——二者不被视为同一 key，否则非 Pending 种子保护失效。
  - **种子**：所有非 Pending 行已有的非空 `OutputPath` 入 `used`（不得改写这些行）。
  - **分配**：仅给 Pending 行，按列表顺序。候选：`stem.pdf` → `{parent}_stem.pdf` → `{parent}_stem_{2,3,…}.pdf`。`parent` 为源父目录名（非法字符 `_` 替换，空 → `root`）。
  - **消歧只看列表内规划名，不扫描磁盘**。磁盘已有同名 PDF：未勾跳过 → 原地覆盖（K23）；勾选 → Session `File.Exists` → Skipped（不启动进程，ADR-0006）。
- **K19 校验**：开始前——Flatten 目录去空白后非空；`GetFullPath`+`Directory.CreateDirectory` 失败 → MessageBox，**不**启动、**不**把各行标 Failed。始终向 CLI 传绝对路径。
- 运行中禁止切换输出模式/改 flatten 目录（控件禁用）。

## Consequences

- 正面：跨目录 flatten 无碰撞；重试/继续运行不覆盖已成功产物；单测可纯函数化（断言 `GetFullPath` 而非裸名）。
- 代价：与磁盘上无关旧文件同名会被覆盖（默认）——K23 范围内，V1 已接受。V1 不做 temp-then-replace 原子替换。
- **访谈确认（2026-09-11，G4）**：flatten 目录里与本列表无关的旧 `foo.pdf`，未勾跳过 → 原地覆盖，维持产品默认。不加提示、不改名、不把磁盘扫描扩展到列表之外。

## 关联

design.md §输出路径策略；§Key Decisions K11/K19；PR1 `OutputPathResolver` 单测用例。
