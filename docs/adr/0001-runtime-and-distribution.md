# ADR-0001 运行时与分发形态（xcopy 两文件 + x64）

状态：Accepted（grilling 2026-09-11 锁定，design.md K1–K3、K7、K8、K21、K22）

## Context

目标 CLI `ofdpipe 0.1.0-beta.2` 是 x64 console，self-contained。分发对象是同事：要求「拷文件夹即用」，不能依赖安装器、PATH、ClickOnce，也不能要求对方装 .NET。

## Decision

- **技术栈**：.NET Framework 4.8 + C# WinForms，`PlatformTarget=x64` + `Prefer32Bit=false`（**禁止** AnyCPU/Prefer32Bit：WoW64 下 32-bit 进程无法启动 64-bit ofdpipe-mini.exe）。
- **分发**为文件夹 xcopy：`OfdPipe.Gui.exe` + `.config` + **至少一份** CLI（`ofdpipe.exe` 与/或 `ofdpipe-mini.exe`，可两份）。**不分发** `OfdPipe.Core.dll`（ADR-0007）。
- **定位（ADR-0007）**：仅 `BaseDirectory`。有 `ofdpipe.exe` → 标准引擎；否则 `ofdpipe-mini.exe` → 迷你；都没有 → MessageBox（点名两个文件名）+ 退出。不浏览/不搜 PATH。运行期不换引擎。
- **单托管 exe**：Gui `Compile Include` Core 的 `.cs`（**必须** `Exclude` Core 的 `obj\**\*.cs` 与 `bin\**\*.cs`，否则 CS0579），禁止 `ProjectReference` Core。Core classlib 仅供测试单独编译。
- **JSON**：标准引擎用 BCL `DataContractJsonSerializer`；迷你引擎不解析 JSON。不引入 Newtonsoft / System.Text.Json。
- **发布**：`dotnet build src/OfdPipe.Gui/OfdPipe.Gui.csproj -c Release`，zip `bin\Release\net48\`；不依赖 `/p:Platform=x64`（SDK sln 常为 AnyCPU，会指错输出目录）。
- **版本对等软警告（G3 / L5 / N8）**：对**已选 exe** 跑 `-V`。比较 `"{ProductName} {ExpectedCliVersion}"`（`ofdpipe 0.1.0-beta.2` 或 `ofdpipe-mini 0.1.0-beta.2`）。不匹配 → 软警告；失败/空串 → 「{产品}（版本未知）」；永不阻止启动。

## Consequences

- 正面：升级=整文件夹替换；漏拷 exe 快速失败；AV 对「exe 自解压再写盘」类方案零怀疑面。
- 代价：Core 源码被编译两份（进 exe 一份、测试 classlib 一份）；漏拷 `ofdpipe-mini.exe` 是首要分发风险（启动即退）。
- 前提：64-bit Windows 10/11 + .NET Framework 4.8（V1 不做自定义检测，缺失交 OS 对话框）。

## 关联

design.md §关键决策 K1、K2、K3、K7、K8、K21、K22；§安全与隐私；§发布。
