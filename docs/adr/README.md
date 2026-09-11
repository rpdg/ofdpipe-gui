# ADR 索引 — OfdPipe GUI

所有 ADR 的输入源为 `docs/design.md`（2026-09-11 评审修订，round 1/2/3）与 grill-with-docs 访谈产出（2026-09-11，R1–R3）。产品决策在 grilling 锁定（K1–K23），本文不重开已锁决策；访谈只做压力测试与缺口补记。

| ADR | 标题 | 状态 |
|-----|------|------|
| 0001 | 运行时与分发形态（xcopy 两文件 + x64） | Accepted |
| 0002 | 执行模型与进程监督（一文件一进程 / 取消 / 数据丢失） | Accepted |
| 0003 | 状态机与重试（JSON 为真相 / 映射优先级） | Accepted |
| 0004 | 输出路径策略（Sidecar / Flatten 消歧） | Accepted |
| 0005 | UI 线程模型与生命周期（STA / FormClosing / 无持久化） | Accepted |

## 开放问题

无。访谈已于 2026-09-11 R3 收口（K1–K23 + G1–G5 + H1–H3 + I1–I11）；此后不再重开。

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

访谈收口：K1-K23（grilling 锁定）+ R1（G1-G5）+ R2（H1-H3）+ R3（I1-I11）即 V1 设计全集。实现推进时不再重开。


## 状态定义

- **Proposed**：访谈中提出、待裁决。
- **Accepted**：已锁定（本表默认）。
- **Superseded**：被后续 ADR 取代。
- **Deprecated**：不再适用。
