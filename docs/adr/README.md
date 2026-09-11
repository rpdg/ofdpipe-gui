# ADR 索引 — OfdPipe GUI

所有 ADR 的输入源为 `docs/design.md`（2026-09-11 评审修订，round 1/2）与 grill-with-docs 访谈产出（2026-09-11 起）。产品决策在 grilling 锁定（K1–K23），本文不重开已锁决策；访谈只做压力测试与缺口补记。

| ADR | 标题 | 状态 |
|-----|------|------|
| 0001 | 运行时与分发形态（xcopy 两文件 + x64） | Accepted |
| 0002 | 执行模型与进程监督（一文件一进程 / 取消 / 数据丢失） | Accepted |
| 0003 | 状态机与重试（JSON 为真相 / 映射优先级） | Accepted |
| 0004 | 输出路径策略（Sidecar / Flatten 消歧） | Accepted |
| 0005 | UI 线程模型与生命周期（STA / FormClosing / 无持久化） | Accepted |

## 进行中 / 开放问题

grill 正在推进；新裁决会以新 ADR 或修订追加。当前开放问题见对话，不先入文，等用户答复后固化。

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

访谈收敛：K1–K23（grilling 锁定）+ round 1（G1–G5）+ round 2（H1–H3）即 V1 设计全集。实现推进时不再重开。

## 状态定义

- **Proposed**：访谈中提出、待裁决。
- **Accepted**：已锁定（本表默认）。
- **Superseded**：被后续 ADR 取代。
- **Deprecated**：不再适用。
