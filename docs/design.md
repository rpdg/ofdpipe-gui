# OfdPipe GUI 技术设计文档

| 字段 | 值 |
|------|-----|
| 标题 | OfdPipe GUI：面向 `ofdpipe` / `ofdpipe-mini` 的 WinForms 批处理外壳 |
| 作者 | OfdPipe GUI design |
| 日期 | 2026-09-11 |
| 状态 | Draft |
| 修订 | 2026-09-11 评审修订（round 1–2）；grill-with-docs R1–R5；深度推理 R4；mini 适配 M1–M10；**双引擎探测 N1–N10**（见文末「双引擎探测补记」）；**round 6 复核 2026-09-12**（glossary 双引擎同步）；**PR1–PR3 实施 2026-09-12**（详见 ADR-README） |
| 产品决策冻结 | grilling 2026-09-11；启动探测以双引擎补记为准；迷你契约以 mini 补记为准（仅当选中 Mini） |
| 目标 CLI | 同目录优先 `ofdpipe 0.1.0-beta.2`（标准）；否则 `ofdpipe-mini 0.1.0-beta.2`（迷你） |
| 仓库现状 | 绿场：可有 `ofdpipe.exe` 与/或 `ofdpipe-mini.exe` + `sample.ofd`，无 `.sln` / 无 C# 代码 |

---

## 概述

`ofdpipe` / `ofdpipe-mini` 已能把 OFD 转为 PDF，但不适合给非命令行用户做批量。本设计在 **不重写 OFD 解析** 的前提下，做一个 .NET Framework 4.8 / WinForms / **x64** 的作业列表 + 进程监督器：**同一主窗**，启动时探测同目录 CLI——有 `ofdpipe.exe` 走**标准引擎**（`--report` JSON、页数/字体）；否则有 `ofdpipe-mini.exe` 走**迷你引擎**（两路径 + stderr 折叠）；两个都没有则退出。运行期不切换引擎。

分发为文件夹 xcopy：`OfdPipe.Gui.exe` + `.config` + **至少一份** CLI（可同时带上标准和迷你）。**不**分发 `OfdPipe.Core.dll`。运行时不捆绑 .NET。

---

## 背景与动机

### 当前状态（2026-09-11 本机实测）

| 项 | 事实 |
|----|------|
| 二进制 | `ofdpipe.exe` 21 900 810 bytes，PE machine `0x8664`（x64），subsystem `3`（console），无旁路 DLL |
| 版本 | `ofdpipe 0.1.0-beta.2` |
| 用法 | `ofdpipe [OPTIONS] <INPUT> [OUTPUT]` |
| 单文件成功 | `ofdpipe -v sample.ofd out.pdf` → exit 0；stderr 约 162 条 `Warning [MissingResource]`；verbose 摘要 `pages=1 elapsed=…ms fonts=Courier New→System,宋体→System,楷体→System` |
| `--report` | `schema_version: 1`；失败时仍可能写出（`output` 可为 `null`）；与 `--report-jsonl` 互斥 |
| 缺输入文件 | exit 2，stderr `Error reading input file '…'`，**不写** JSON report |
| 损坏 OFD | exit 2，**会写** JSON，`ok=false`，`exit_class=error`，`error` 有模型/zip 文案，无输出 PDF |
| `--skip-existing` | exit 0，JSON `exit_class=skipped`，`ok=true`，`summary.skipped=1` |
| 目录混合成败 | exit 1（**V1 不用目录模式作为主引擎**） |
| `-q` / `-v` | 互斥；quiet 仍可能打印 `N warning(s) hidden`（实测在 **stderr**），目录模式保留进度/摘要 |
| 默认输出 | 不带 `--skip-existing` 时 **原地覆盖** 已有 PDF；目录模式会创建缺失的输出目录；**单文件模式不会**创建缺失的输出父目录（exit 2，JSON `output: null`） |
| 重定向 stdio 编码 | 缺文件 stderr 为 **UTF-8**（含「系统找不到指定的文件。」）；JSON 为 UTF-8 无 BOM；verbose「宋体」亦为 UTF-8。V1 按 UTF-8 解码即可，不做 GBK 回退 |

`sample.ofd`（13 584 bytes）是 V1 手测夹具：转换成功但 `warning_count=162`，且全部 `hard=true`。未开 `--strict` 时 CLI 仍 `ok=true` / `exit_class=success`。GUI 必须把这种结果标成 **成功(警告)**，而不是普通成功。

### 痛点

1. Console 窗口 + 每文件上百行 Warning，无法扫读批次。
2. 用户要从 **多个文件夹** 挑任意文件，不能把「ofdpipe 目录模式」当主路径（那需要把文件汇到一棵临时树）。
3. 需要看得见的每行状态、可取消、可重试失败项、双击打开 PDF。
4. 同事间分发必须简单：拷文件夹即可；zip 内托管侧只有 `OfdPipe.Gui.exe`（+ `.config`）以及至少一份 CLI（`ofdpipe.exe` 与/或 `ofdpipe-mini.exe`）。

---

## 目标与非目标

### 目标（V1）

- 中文 WinForms 界面：添加文件 / 添加文件夹（默认递归子目录）/ 拖放 `.ofd` / 移除 / 清空。
- GUI 拥有显式作业列表；**每个输入文件一个 CLI 进程**（标准或迷你，启动时选定）；并发 = 1（串行）。
- 默认 sidecar 输出：`foo.ofd` → 同目录 `foo.pdf`。可选 flatten。GUI **始终**向 CLI 传输出路径。
- 复选框「跳过已存在 PDF」→ 两种引擎都由 GUI 在启动进程前 `File.Exists(OutputPath)`，命中则 `Skipped`、不调 CLI。
- 行内结果：状态、源路径、输出路径、页数、耗时、警告数、说明。标准引擎填页数/字体；迷你引擎页数空白、无字体区。
- 状态机：`Pending → Running → Succeeded | SucceededWithWarnings | Skipped | Failed | Cancelled`。
- 双击成功行（含成功(警告)）用系统默认程序打开 PDF。
- 启动探测同目录：`ofdpipe.exe` 优先，否则 `ofdpipe-mini.exe`，否则报错退出。
- 平台 **x64 only**；目标批次规模为数十到低几百个文件。
- 分发：`OfdPipe.Gui.exe` + `.config` + 至少一份 CLI。不分发第二托管 DLL。

### 非目标（V1）

- 安装器、ClickOnce、单文件嵌入 `ofdpipe` 再释放。
- 分发 `OfdPipe.Core.dll`、ILMerge/ILRepack、Costura。
- 内嵌 PDF 预览。
- 暴露 `--pages`、`--doc`、`--strict`、`--no-annotations`、`--no-seals`、`--font-dir`、`--fallback-font`。
- 以 ofdpipe **目录模式** 作为主转换引擎。
- 并行 > 1。
- 翻译 CLI / JSON 里的英文（及中文 OS）错误串。
- 32-bit Windows、AnyCPU、从 PATH 或设置项寻找 `ofdpipe`。
- 设置中持久化 `ofdpipe` 路径。
- V1 **不持久化** UI 设置（跳过复选框、输出模式、上次输出目录）——见 Key Decisions。
- 日志服务、遥测、自动更新。
- DataGridView 虚拟化 / 上万文件规模。
- 先写临时 PDF 再 `File.Replace` 的原子替换（会改变 `--skip-existing` 语义，V1 不做）。

---

## Key Decisions

产品决策来自 2026-09-11 grilling。实现时按此表执行。**启动探测与双契约以文末「双引擎探测补记」（N1–N10）为准**；迷你引擎被选中时的调用面仍以 mini 补记（M2–M5、M7、M10）为准。

| # | 决策 | 理由 |
|---|------|------|
| K1 | 技术栈：.NET Framework 4.8 + C# WinForms，**x64 only**（`PlatformTarget=x64`，禁止 Prefer32Bit） | `ofdpipe-mini.exe` 为 x64 console；32-bit 进程无法启动它。Win10/11 x64 普遍已有 4.8。 |
| K2 | 无安装器 / 无 ClickOnce；xcopy 文件夹 | 与「拷给同事即用」一致；4.8 缺失时接受 OS 失败对话框。 |
| K3 | CLI **仅** 与 GUI 同目录。探测顺序见 N1：`ofdpipe.exe` → 标准；否则 `ofdpipe-mini.exe` → 迷你；都没有 → MessageBox（点名两个文件名）+ 退出。不浏览、不搜 PATH、不持久化路径。运行期不换引擎 | 漏拷快速失败；两份都在时标准优先。 |
| K4 | 一文件一进程，并发 1。主路径 **不用** 目录模式（mini 也没有目录模式） | 作业列表可跨盘、跨文件夹。 |
| K5 | **按引擎调用**（始终传绝对 in/out）。标准：`ofdpipe --quiet --report <temp.json> "<in>" "<out>"`（**不**传 `--skip-existing`）。迷你：`ofdpipe-mini "<in>" "<out>"`（禁止任何 option）。PSI：`UseShellExecute=false`，`CreateNoWindow=true`，重定向 stdio。`-V` 对**已选 exe** 复用同一组 flags | 标准要 JSON；迷你 `unknown option`。跳过两边都不走 CLI flag（K6）。 |
| K6 | `Skipped` 两边都由 Session 预检查 `File.Exists`，不调 CLI。其后：标准以 JSON `items[0]` 为真相（`exit_class`/`ok`/`warning_count`）；迷你以 exit code + stderr `warning [` 为真相。`Killed` 均最优先 | 一种跳过语义；两种结果解析。 |
| K7 | 源码拆分 `src/OfdPipe.Core/`（无 WinForms 引用）与 `src/OfdPipe.Gui/`（WinExe，`AssemblyName=OfdPipe.Gui`）。**运行时只有一个托管 exe**。Gui **Compile-Link** Core 的 `.cs`，禁止 `ProjectReference` Core。**必须** `Exclude` Core 的 `obj\**\*.cs` 与 `bin\**\*.cs`。`OfdPipe.Core.csproj` 仅供测试/独立编译，其 DLL **不得** 进入 GUI 输出或 zip | 满足两文件 xcopy；不 Exclude 时 sln 先编 Core 再编 Gui 会把 `obj\*\AssemblyInfo.cs` 打进 WinExe（CS0579）。 |
| K8 | **标准引擎**用 BCL `DataContractJsonSerializer` + `[DataMember]` DTO。**迷你引擎**用 `WarningParser` 扫 stderr。不引入 Newtonsoft / System.Text.Json | 标准需要 JSON；迷你没有 `--report`。 |
| K9 | **仅标准引擎**写 `%TEMP%\OfdPipeGui\report-{guid}.json`，`finally` 删除。迷你不写 report。失败且无 JSON 时说明用 stderr | 缺输入时全量 ofdpipe 不写 report（已实测）。 |
| K10 | 取消必须能打断正在跑的 ofdpipe：`Start` 并启动 stdout/stderr `CopyToAsync` 之后、`WaitForExit` **之前**，`cancellationToken.Register(() => TryKill(p))`。`result.Killed=true` **仅当** 该回调对仍存活的进程真正调用了 `Kill`。未启动的后续行保持 `Pending`。进程已自行退出则按 JSON/stderr 映射，即使此后 ct 被设。`TryKill`：`!HasExited` 才 `Kill`，吞 `InvalidOperationException` | net48 的 `WaitForExit` 不会因 ct 自行返回；Kill 必须与等待并发，不能排在退出之后。 |
| K11 | Flatten 重名：先 `stem.pdf`，冲突则 `{parent}_{stem}.pdf`，再 `{parent}_{stem}_{n}.pdf`（n 从 2）。**`used` 只存完整路径**（OrdinalIgnoreCase）：种子 `GetFullPath(nonPending.OutputPath)`；候选 `full = GetFullPath(Combine(outDir, candidate))`，`used.Contains(full)` 则跳过，否则 `Add` 并赋 `OutputPath = full` | 裸文件名与全路径不是同一 key；混用则「非 Pending 种子」保护不住已成功的 `D:\pdfs\foo.pdf`。 |
| K12 | stderr/stdout：固定顺序 1–6 排空，UTF-8。禁止 WaitForExit 后再读。标准有 `--quiet`（stderr 小）；迷你不能 quiet（`sample.ofd` ~13 KiB / 162 行）——迷你路径更必须先排空 | 管道满则死锁。 |
| K13 | 网格：`DataGridView` + `BindingList<ConversionJob>`，`AutoGenerateColumns=false`。`Progress<T>` 必须在 STA/UI 线程构造。`RunAsync` 从 UI `async` 处理器 `await`，**禁止** `ConfigureAwait(false)`，**禁止** `Task.Run(session.RunAsync)`。Runner **只返回** `FileConversionResult`，**不得** 在 `Task.Run` 里改 `ConversionJob` | `BindingList` 跨线程 `PropertyChanged` 会抛 `InvalidOperationException`。 |
| K14 | V1 **不** 写 AppData 设置。每次启动：sidecar、不跳过、输出目录为空 | 工具以 xcopy 为主，避免「U 盘拷走后仍读本机 AppData」；体积与测试面更小。 |
| K15 | 启动：N1 选定引擎后 `TryGetVersionAsync(已选 exe)` best-effort，禁止 UI 线程 `Wait`。比较串：标准 `ofdpipe {ExpectedCliVersion}`，迷你 `ofdpipe-mini {ExpectedCliVersion}`。失败/空串 → 「{产品}（版本未知）」；不匹配 → 软警告。永不阻止启动 | 两种 `-V` 前缀不同。 |
| K16 | 无日志服务。结果在网格。可选「复制错误到剪贴板」。GUI 未处理异常：Start 处理器 `try/catch` → `MessageBox`；其余走 WinForms 默认 | V1 范围。 |
| K17 | 测试不要求存在任一 CLI。PostBuild **分别**条件拷贝仓库根 `ofdpipe.exe` 与 `ofdpipe-mini.exe`（各自 `Exists`）。`sample.ofd` 仅手测 | F5 有哪份拷哪份。 |
| K18 | 重试：按钮「重试失败」把 `Failed` **和** `Cancelled` 置回 `Pending`，并 **清零结果字段**。进入 `Running` 时再清一次。已成功/跳过不动 | 否则网格会残留 162 警告和旧说明。 |
| K19 | 始终向 CLI 传 **绝对路径**。Flatten 时 GUI 先 `Directory.CreateDirectory(outDir)`。开始按钮：Sidecar，或 Flatten 且目录框非空。`GetFullPath`/`CreateDirectory` 失败 → `MessageBox`，**不**启动 Session，**不**把各行标 Failed | 单文件模式 CLI 不会创建缺失父目录（已实测）。空目录框会让 `GetFullPath("")` 抛异常。 |
| K20 | 取消删 PDF：启动前记录 `exists + LastWriteTimeUtc + FileLength`（J5）；Kill 后若文件新出现、时间戳变了或大小变了，则删该 `.pdf`。纯函数 `ShouldDeleteOutput` 供单测 | 避免留下半截 PDF；未改动的已有文件不删；FAT32 2s 时间戳精度靠大小兜底。 |
| K21 | SDK-style `net48` csproj；**无条件** `PlatformTarget=x64` + `Prefer32Bit=false`。发布用 `dotnet build src/OfdPipe.Gui/OfdPipe.Gui.csproj -c Release`，zip `bin\Release\net48\`。**不要**依赖 `/p:Platform=x64`（SDK sln 常为 AnyCPU，会指错输出目录） | Prefer32Bit 陷阱真实；`PlatformTarget` 才是 x64 的来源。 |
| K22 | zip：`OfdPipe.Gui.exe`、`.config`、**至少一份** `ofdpipe.exe` 或 `ofdpipe-mini.exe`（可两份都带）。`sample.ofd` 仅手测。GUI `corflags` 为 x64 | 同事可只发迷你包或标准包。 |
| K23 | **V1 接受原地覆盖的数据丢失**。要保原件必须勾选跳过（GUI `File.Exists`，两种引擎都不传 `--skip-existing`） | 跳过语义统一；迷你本来也没有该 flag。 |

---

## 总体设计

GUI 是 **作业列表 + 进程监督器**，不是 OFD 解析器。页面栅格、字体替换、印章/注释渲染都在已选 CLI（`ofdpipe.exe` 或 `ofdpipe-mini.exe`）内完成。

### 组件关系

```mermaid
flowchart TB
  subgraph dist ["xcopy 目录（Gui + config + 至少一份 CLI）"]
    GuiExe["OfdPipe.Gui.exe<br/>WinForms x64<br/>Core 源码编入此 exe"]
    Cfg["OfdPipe.Gui.exe.config"]
    CliStd["ofdpipe.exe 可选<br/>标准引擎"]
    CliMini["ofdpipe-mini.exe 可选<br/>迷你引擎"]
  end

  subgraph gui ["OfdPipe.Gui"]
    Program["Program.Main<br/>ofdpipe 存在性检查"]
    MainForm["MainForm<br/>工具栏 / DataGridView / 详情 / 页脚"]
    Binding["BindingList&lt;ConversionJob&gt;"]
  end

  subgraph core ["OfdPipe.Core 源码 — 禁止引用 System.Windows.Forms<br/>测试项目单独编译；不进入 zip"]
    Locator["OfdPipeLocator"]
    Paths["OutputPathResolver"]
    Session["ConversionSession<br/>串行调度"]
    Runner["OfdPipeProcessRunner"]
    ParserW["WarningParser<br/>迷你 stderr"]
    ParserJ["ReportParser DCJS<br/>标准 JSON"]
  end

  Temp["%TEMP%\\OfdPipeGui\\report-guid.json"]

  GuiExe --- Cfg
  Program --> Locator
  Program --> MainForm
  MainForm --> Binding
  MainForm --> Session
  Session --> Paths
  Session --> Runner
  Runner --> Cli
  Runner --> Temp
  ParserJ --> Dto
  ParserW --> Runner
  Runner --> Parser
```

### 解决方案布局（实现时创建，本文不脚手架）

```
ofdpipe-gui/
  ofdpipe-mini.exe
  ofdpipe.exe              // 标准引擎；与 mini 可并存，启动时优先
  sample.ofd
  OfdPipe.Gui.sln
  docs/design.md
  src/OfdPipe.Core/          // 无 WinForms；逻辑源码
    OfdPipe.Core.csproj      // net48 classlib x64 — 仅测试引用，不进 zip
    ConversionJob.cs
    JobStatus.cs
    ConversionOptions.cs
    ConversionSession.cs
    OutputPathResolver.cs
    OutputCleanup.cs         // ShouldDeleteOutput
    OfdPipeLocator.cs
    OfdPipeProcessRunner.cs  // 含 TryGetVersionAsync
    ProcessArgumentBuilder.cs
    WarningParser.cs         // 迷你 stderr
    ReportParser.cs          // 标准 JSON
    ReportDto.cs
  src/OfdPipe.Gui/           // net48 WinExe, x64, AssemblyName=OfdPipe.Gui
    Program.cs
    MainForm.cs
    MainForm.Designer.cs
    app.manifest             // dpiAware
    app.config
    OfdPipe.Gui.csproj       // Link Core *.cs；PostBuild 条件复制 ofdpipe-mini.exe
  tests/OfdPipe.Core.Tests/  // net48, x64, ProjectReference Core；不随 xcopy 分发
    fixtures/
      stderr-success-warnings.txt
      stderr-error-missing.txt
      report-success-warnings.json
      report-error.json
```

`OfdPipe.Gui.csproj` **不得** `ProjectReference` Core（否则运行时需要 `OfdPipe.Core.dll`）。改为：

```xml
<ItemGroup>
  <Compile Include="..\OfdPipe.Core\**\*.cs"
           Exclude="..\OfdPipe.Core\obj\**\*.cs;..\OfdPipe.Core\bin\**\*.cs"
           Link="Core\%(RecursiveDir)%(Filename)%(Extension)" />
</ItemGroup>
```

**禁止**省略 `Exclude`：SDK-style Core 会在 `obj\$(Configuration)\net48\` 生成 `*.AssemblyInfo.cs` / `*.AssemblyAttributes.cs`。sln 先编 Core 再编 Gui 时，无 Exclude 的 `**\*.cs` 会把这些文件编进 `OfdPipe.Gui`，典型结果是 CS0579 重复程序集特性。

测试项目 `ProjectReference` `OfdPipe.Core.csproj`，得到的 `OfdPipe.Core.dll` 只出现在测试输出目录。若将 Core 类型标为 `internal`，在 Core 中加 `[assembly: InternalsVisibleTo("OfdPipe.Core.Tests")]`；默认按下文公开 API，不必 InternalsVisibleTo。

Post-build 把仓库根的 `ofdpipe-mini.exe`、`sample.ofd` 复制到 GUI `$(TargetDir)`，**仅当文件存在**（见构建节），保证本机 F5 能通过启动检查；CI/缺 exe 的 checkout 仍能编过 Gui。

### 主窗口布局

中文 chrome；CLI 原文错误不翻译。

```
+------------------------------------------------------------------+
| [添加文件] [添加文件夹] [移除] [清空]                              |
| 输出: ● 与源文件同目录  ○ 指定目录 [浏览…]   □ 跳过已存在 PDF     |
| [开始] [取消] [重试失败]                    ofdpipe 0.1.0-beta.2  |
+------------------------------------------------------------------+
| 状态 | 源 OFD | 输出 PDF | 页数 | 耗时 | 警告 | 说明               |
| ... DataGridView ...                                              |
+------------------------------------------------------------------+
| 详情（选中行）：错误原文 / 警告摘要（kind + 次数）                 |
+------------------------------------------------------------------+
| 3/10  成功 2  成功(警告) 1  失败 1  跳过 0   [========>    ]      |
+------------------------------------------------------------------+
```

```mermaid
flowchart LR
  subgraph toolbar ["工具栏"]
    A1[添加文件]
    A2[添加文件夹]
    A3[移除]
    A4[清空]
  end
  subgraph outrow ["输出策略"]
    R1["与源文件同目录"]
    R2["指定目录 + 浏览"]
    C1["跳过已存在 PDF"]
  end
  subgraph runrow ["运行"]
    B1[开始]
    B2[取消]
    B3[重试失败]
    V[状态栏版本]
  end
  toolbar --> Grid[DataGridView]
  outrow --> Grid
  runrow --> Grid
  Grid --> Detail[详情面板]
  Detail --> Footer[计数 + ProgressBar]
```

**网格绑定（必须）：**

- `DataGridView.AutoGenerateColumns = false`。只建这 7 列，否则 `Id` / `ErrorText` / `WarningGroups` / `Fonts` / `ProcessExitCode` / `ExitClass` 会自动出列。
- 「状态」：`DataPropertyName = Status`，在 `CellFormatting`（或只读属性 `StatusDisplay`）里映射为中文表，**不要**显示枚举名 `SucceededWithWarnings`。
- 「源 OFD」→ `SourcePath`；「输出 PDF」→ `OutputPath`。
- 「页数」→ `PageCount`；`null` 显示空白，不显示 0（跳过/失败尚未转换时）。
- 「耗时」→ `ElapsedMs`；有值显示 `{n} ms`，`null` 显示空白。
- 「警告」→ `WarningCount`（整数）。
- 「说明」→ `Message`。

### 转换时序

```mermaid
sequenceDiagram
  actor User
  participant UI as MainForm STA
  participant S as ConversionSession
  participant P as OutputPathResolver
  participant R as OfdPipeProcessRunner
  participant C as ofdpipe-mini.exe
  participant T as temp report.json

  User->>UI: 添加 .ofd / 开始
  Note over UI: new Progress&lt;ConversionJob&gt;(…) 必须在 STA 构造
  UI->>P: Apply(jobs, options)  含非 Pending 的 used 种子
  P-->>UI: Pending 行 OutputPath
  UI->>S: await RunAsync(jobs, options, progress, ct)<br/>禁止 ConfigureAwait(false) / Task.Run(RunAsync)

  loop 每个 Status==Pending 的作业（并发=1）
    alt ct 在启动进程前已取消
      S->>S: break（本行保持 Pending，后续也保持 Pending）
    else
      S->>S: 清零结果字段，Status=Running
      S->>UI: progress.Report(job)
      S->>R: await ConvertAsync(...) → FileConversionResult<br/>Runner 不修改 ConversionJob
      R->>R: OutputSnapshot(exists, LastWriteTimeUtc, FileLength)
      R->>T: 分配 %TEMP%\OfdPipeGui\report-guid.json
      R->>C: 1. Process.Start（CreateNoWindow + Redirect）
      Note over C: ofdpipe-mini in.pdf out.pdf<br/>无 option
      R->>R: 2. CopyToAsync stdout + stderr → MemoryStream（此时尚未 WaitForExit）
      R->>R: 3. ct.Register(TryKill)  — Kill 与等待并发，不能排在退出之后
      par 等待与取消并发
        R->>C: 4. Task.Run(WaitForExit)（不写 ConversionJob）
        User->>R: cts.Cancel → TryKill：仅当 !HasExited 才 Kill
      end
      C-->>T: 写 JSON（缺文件时可能不写）
      C-->>R: 进程结束（自然退出或被 Kill）
      R->>R: 5. await 两个 CopyToAsync
      R->>R: 6. UTF-8 解码 stdout/stderr
      alt result.Killed（回调确对活进程调用了 Kill）
        R->>R: ShouldDeleteOutput → 可能删除不完整 PDF
        R-->>S: Killed=true
      else 进程已自行退出（即使此后 ct 被设）
        R-->>S: Killed=false + Report 或 stderr
      end
      R->>T: finally 删除 temp
      S->>S: 在 UI 延续上把 result 写入 job 字段<br/>若 MainForm._closing 则 no-op
      S->>UI: progress.Report(job)
    end
  end
```

### 作业状态机

```mermaid
stateDiagram-v2
  [*] --> Pending: 添加文件或文件夹
  Pending --> Running: 开始（串行轮到；先清零结果字段）
  Running --> Succeeded: JSON ok=true 且 warning_count=0 且非 skipped
  Running --> SucceededWithWarnings: JSON ok=true 且 warning_count>0 且非 skipped
  Running --> Skipped: JSON exit_class=skipped
  Running --> Failed: 无 JSON / 解析失败 / ok=false（且未 Kill）
  Running --> Cancelled: 本作业已对仍在运行的进程调用 Kill
  Failed --> Pending: 重试失败（清零结果字段）
  Cancelled --> Pending: 重试失败（清零结果字段）
  Pending --> Pending: 取消时尚未启动的作业保持 Pending
```

中文显示（网格「状态」列，不改枚举名）：

| `JobStatus` | 网格文案 |
|-------------|----------|
| `Pending` | 待处理 |
| `Running` | 转换中 |
| `Succeeded` | 成功 |
| `SucceededWithWarnings` | 成功(警告) |
| `Skipped` | 跳过 |
| `Failed` | 失败 |
| `Cancelled` | 已取消 |

**映射规则（实现必须按此表）。** 输入是 `FileConversionResult` + Session 预检查 + **已选引擎**。

公共前缀（两种引擎相同）：

| 条件（自上而下第一条命中） | 状态 | 说明列 |
|---------------------------|------|--------|
| Session 在启动进程前：`SkipExisting && File.Exists(OutputPath)` | `Skipped` | 输出已存在，已跳过（不调 CLI） |
| `result.Killed == true` | `Cancelled` | 已取消 |
| 无法启动进程 | `Failed` | 异常 `Message`（不翻译） |

**其后 — 标准引擎**（有 JSON 才走 item；无 JSON → Failed + stderr）：

| 条件 | 状态 | 说明列 |
|------|------|--------|
| `items[0].exit_class == "skipped"` | `Skipped` | 理论上 GUI 预检查已挡住；防御 |
| `ok==true` 且 `warning_count>0` | `SucceededWithWarnings` | kind 摘要 |
| `ok==true` 且 `warning_count==0` | `Succeeded` | |
| 其他 | `Failed` | 优先 `items[0].error`，否则 stderr |

**其后 — 迷你引擎**（无 JSON）：

| 条件 | 状态 | 说明列 |
|------|------|--------|
| `ExitCode == 0` 且 stderr 含 `warning [` | `SucceededWithWarnings` | 折叠 kind 摘要 |
| `ExitCode == 0` 且无 warning 行 | `Succeeded` | |
| 其他 | `Failed` | stderr 原文（网格 4 KiB） |

刻意 **不** 把「`ct.IsCancellationRequested`」单独放进成功分支。

**标量列写入（L2 / N7）。** `null` 显示空白。`ElapsedMs` 两边都用 Runner `Stopwatch`，仅成功两态写入。

| 字段 | 标准 + 成功两态 | 迷你 + 成功两态 | 跳过/失败/取消 |
|------|-----------------|-----------------|----------------|
| `PageCount` | JSON `total_pages` | `null` | `null` |
| `ElapsedMs` | Stopwatch | Stopwatch | `null` |
| `WarningCount` | JSON `warning_count` | 折叠行数 | 0 |
| `Fonts` | JSON `fonts` | 空；详情隐藏字体区 | 空 |

`sample.ofd`：两种引擎都是 `SucceededWithWarnings`、警告 162、三组 MissingResource。标准另有页数 1、三字体；迷你页数空白、无字体。

**取消调度（Session，可用假 `IOfdPipeRunner` 单测）：**

- 只遍历开始时快照的 Pending 作业（或循环中每次取下一个仍为 Pending 的作业）。
- 若在 `ConvertAsync` **之前** `ct` 已取消：`break`。当前作业保持 `Pending`，后面的也保持 `Pending`。
- 若 runner 返回 `Killed=true`：当前 → `Cancelled`，然后 `break`（后面保持 Pending）。
- **跳过预检查（M4）**：`ConvertAsync` **之前**，若 `options.SkipExisting && File.Exists(job.OutputPath)` → 该行 `Skipped`（`ClearResultFields` 后写说明），`progress.Report`，`continue`，不启动进程。
- **`ConvertAsync` 不得向外抛**（grilling R5，L4）：启动失败进 `StartException`，其它进 stderr 字段。Session 每行 `try/finally`：若离开时 `Status` 仍为 `Running` → `Failed`，`Message`/`ErrorText` = 异常原文（不翻译），然后**继续**后续 Pending。禁止留下无法重试、无法移除的假「转换中」。
- 假 runner 单测：4 个作业，job 2 阻塞直到 cancel → `Succeeded, Cancelled, Pending, Pending`；另测 job 2 抛异常 → `Succeeded, Failed, Succeeded, Succeeded`（后续不 break）。SkipExisting + 已存在输出 → 不调用 runner。
- 真 runner 契约：token 必须在 `WaitForExit` **期间**被观察（`Register(TryKill)`）。把 Kill 写在 wait 返回之后等于取消按钮无效。

### 进程启动契约

转换与 `-V` 探测共用同一组 flags：

```csharp
var psi = new ProcessStartInfo
{
    FileName = ofdPipeExePath,          // 绝对路径，与 GUI 同目录
    Arguments = argumentString,         // 见 ProcessArgumentBuilder；-V 探测则为 -V
    WorkingDirectory = Path.GetDirectoryName(ofdPipeExePath),
    UseShellExecute = false,
    CreateNoWindow = true,
    RedirectStandardOutput = true,
    RedirectStandardError = true,
    RedirectStandardInput = false
};
```

- **禁止** `UseShellExecute=true`（会弹出 console 窗口，也无法可靠重定向）。
- 不设转换超时；长文档由用户点「取消」。`-V` 除外：3 s（超时同样走 `TryKill`）。
- 不使用 stdin/stdout 的 `-`。
- **禁止**向 mini 传任何 option（`--recursive` / `--pages` / `--quiet` / `--report` 等一律 `unknown option`、exit 2）。
- 不要用 `BeginErrorReadLine` 作为唯一读取手段（会丢掉原字节）。**禁止** `WaitForExit` 之后再读管道（管道满则死锁；`sample.ofd` 在 mini 下 stderr ~13 KiB / 162 行，足以打满默认缓冲）。

**`ConvertAsync` / `TryGetVersionAsync` 编号步骤（顺序不可调换）：**

```csharp
// 1. Start
var p = Process.Start(psi);

// 2. 立刻开始排空管道（在 WaitForExit 之前）
var stdoutMs = new MemoryStream();
var stderrMs = new MemoryStream();
var stdoutTask = p.StandardOutput.BaseStream.CopyToAsync(stdoutMs);
var stderrTask = p.StandardError.BaseStream.CopyToAsync(stderrMs);

// 3. 在等待之前注册 Kill。result.Killed 仅当回调对活进程调用了 Kill。
var killed = false;
Action tryKill = () =>
{
    try
    {
        if (p != null && !p.HasExited)
        {
            p.Kill();
            killed = true; // 仅这条路径置位
        }
    }
    catch (InvalidOperationException) { /* 已退出 */ }
};

using (cancellationToken.Register(tryKill))
{
    // 4. 等待。net48 无 WaitForExitAsync；Task.Run 只等进程，不写 ConversionJob。
    //    取消时回调 Kill，使 WaitForExit 返回。
    //    若 Kill 后进程仍卡住：循环 WaitForExit(200)，一旦 killed 置位（I9：跨线程可见）
    //    再 WaitForExit(3000) 后 break，不二次 Kill。
    await Task.Run(() =>
    {
        while (!p.WaitForExit(200))
        {
            if (killed)
            {
                p.WaitForExit(3000);
                break;
            }
        }
    });
}

// 4b.（I1 fix 2026-09-12）Kill 路径终结：3s 封顶后若仍 !HasExited，不再无界等待排空。
//     实测 p.Dispose()/BaseStream.Close() 都不能故障完成 CopyToAsync（管道写端被残留进程持有）。
//     直接关闭流并跳过 WhenAll（Killed 路径不读输出），ObserveDrain 吞中断异常。
if (killed && !p.HasExited)
{
    try { p.StandardOutput.BaseStream.Close(); } catch { }
    try { p.StandardError.BaseStream.Close(); } catch { }
    try { p.Dispose(); } catch { /* 忽略 */ }
    ObserveDrain(stdoutTask, stderrTask);
}
else
{
    // 自然退出 / Kill 后 3s 内退出：管道写端已关，排空正常完成
    try { await Task.WhenAll(stdoutTask, stderrTask); } catch { }
}

// 6. UTF-8 解码（conversion 与 -V 相同）；kill 路径（Killed=true）不解析 stderr 警告——映射规则 Killed 优先（I1）
var stdoutText = new UTF8Encoding(false).GetString(stdoutMs.ToArray());
var stderrText = new UTF8Encoding(false).GetString(stderrMs.ToArray());

result.Killed = killed;
```

`TryGetVersionAsync` 使用同一顺序；另用 `CancellationTokenSource(TimeSpan.FromSeconds(3))`（或传入的 `timeout`）在到期时触发步骤 3 的 `TryKill`。超时/失败返回 `null`，不抛给 UI。
- **Kill 路径终结（grilling 2026-09-11，I1；fix 2026-09-12 修正机制）**：kill 路径 3s 封顶后若仍 `!HasExited` → **不再无界等待排空**。实测（net48 探针）：`Process.Dispose()` / `BaseStream.Close()` 都不能解除挂起的 `CopyToAsync` —— 管道写端被残留进程持有，`ReadFile` 一直阻塞。故 kill-hang 分支直接关闭 stdout/stderr 流并 **跳过 `WhenAll`**（Killed 路径本就不读输出），弃置任务交给 `ObserveDrain` 吞中断异常（防 net48 未观察任务崩溃）。drain 的 `await` 一律 try/catch；kill 路径不读 temp report（映射规则 1 优先）。取消后 UI 必在 ~3s 内拿回控制权，无无限挂起；OS 层面僵尸进程残留仍为已接受风险，但不再阻塞 UI。`TryGetVersionAsync` 超时 TryKill 同样适用此终结。**（I9）** `killed` 标志由取消回调线程写、等待循环线程读，必须跨线程可见（Interlocked/volatile 语义），禁用裸 bool。

`ProcessArgumentBuilder` 在 net48 无 `ArgumentList` 的前提下自行 **面向文件路径** 的引号规则（不是通用 argv 编码器；尾随反斜杠+引号的 `CommandLineToArgvW` 陷阱对 `GetFullPath` 文件不适用，V1 路径也不会以 `\` 结尾或含 `"`）：

1. 每个参数若含空白或含 `"`，则用双引号包裹。V1 不传空参数。
2. 参数内的 `"` 变成 `""`（防御；真实路径不能含 `"`）。
3. **按引擎**固定顺序：
   - 标准：`--quiet` → `--report` → reportPath → inputAbs → outputAbs（**无** `--skip-existing`）
   - 迷你：**仅** inputAbs → outputAbs（禁止任何 `-` option）

单测至少覆盖：空格路径、`合同.ofd`；迷你 argv 不得含 `--`；标准含 `--quiet --report`。

示例（迷你）：

```text
"D:\单据\合同.ofd" "D:\单据\合同.pdf"
```

示例（标准）：

```text
--quiet --report "C:\Users\foo\AppData\Local\Temp\OfdPipeGui\report-9f3c.json" "D:\单据\合同.ofd" "D:\单据\合同.pdf"
```

### 输出路径策略

**Sidecar（默认单选）：**

```text
OutputPath = Path.Combine(Path.GetDirectoryName(sourceFull), Path.GetFileNameWithoutExtension(sourceFull) + ".pdf")
```

同目录两个相同 basename 在 Windows 上即同一路径，添加时按全路径去重，不会出现两条 sidecar 指向同一文件的作业。Sidecar 在「开始」时仍可为 Pending 行重算（源路径未变则结果不变）。

**Flatten（指定目录）：** 保证 **整个列表** 内输出路径唯一（OrdinalIgnoreCase），而不是「只在 Pending 子集里唯一」。

算法 `OutputPathResolver.Apply(jobs, options)`。**`used` 只存完整路径**，禁止把裸文件名（`foo.pdf`）与全路径（`D:\pdfs\foo.pdf`）混进同一个集合——OrdinalIgnoreCase 不会把二者视为同一 key，否则非 Pending 种子保护失效。

```csharp
outDir = Path.GetFullPath(options.FlattenDirectory); // 调用方已保证非空
used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

// 种子：非 Pending 行的已有输出（不得改写这些行）
foreach (var job in jobs.Where(j => j.Status != JobStatus.Pending))
{
    if (string.IsNullOrEmpty(job.OutputPath)) continue;
    used.Add(Path.GetFullPath(job.OutputPath));
}

// 仅给 Pending 分配。列表顺序 = 添加顺序。
foreach (var job in jobs.Where(j => j.Status == JobStatus.Pending))
{
    stem = Path.GetFileNameWithoutExtension(job.SourcePath);
    if (string.IsNullOrEmpty(stem)) stem = "document";
    parent = Path.GetFileName(Path.GetDirectoryName(Path.GetFullPath(job.SourcePath)));
    if (string.IsNullOrEmpty(parent)) parent = "root";
    parent = Replace(parent, Path.GetInvalidFileNameChars(), '_');
    if (string.IsNullOrEmpty(parent)) parent = "root";

    IEnumerable<string> candidates = {
        stem + ".pdf",
        parent + "_" + stem + ".pdf",
        parent + "_" + stem + "_2.pdf", // 然后 _3, _4, …
    };
    foreach (var candidate in candidates)
    {
        full = Path.GetFullPath(Path.Combine(outDir, candidate));
        if (used.Contains(full)) continue;
        used.Add(full);
        job.OutputPath = full;
        break;
    }
}
```

PR1 单测必须用 **完整路径** 断言（不要只比 `"foo.pdf"` 字符串）：例如 `outDir=D:\pdfs` 时，非 Pending 种子 `GetFullPath("D:\pdfs\foo.pdf")` 之后，后续 Pending 得到 `D:\pdfs\b_foo.pdf` / `D:\pdfs\b_foo_2.pdf`。换 flatten 目录时，旧的 `D:\old\foo.pdf` 不会挡住 `D:\new\foo.pdf`（因为比较的是 full path）。

**首次规划例子**（输出到 `D:\pdfs`，全部 Pending）：

| 源 | 规划输出 |
|----|----------|
| `C:\a\foo.ofd` | `D:\pdfs\foo.pdf` |
| `C:\b\foo.ofd` | `D:\pdfs\b_foo.pdf` |
| `C:\other\b\foo.ofd` | `D:\pdfs\b_foo_2.pdf` |
| `C:\a\bar.ofd` | `D:\pdfs\bar.pdf` |

**部分成功后再开始（PR1 必须单测，断言完整路径）：** `C:\a\foo.ofd` 已是 `Succeeded` 且 `OutputPath = Path.GetFullPath(@"D:\pdfs\foo.pdf")`；`C:\b\foo.ofd` 与 `C:\other\b\foo.ofd` 为 Pending。`Apply` 后后两条必须是 `GetFullPath(@"D:\pdfs\b_foo.pdf")` 与 `GetFullPath(@"D:\pdfs\b_foo_2.pdf")`，**不得** 再分配 `D:\pdfs\foo.pdf`（否则会覆盖已成功 PDF，或在 GUI 跳过预检查下跳过错误文件）。测试比较的是 `used`/`OutputPath` 的 full path，不是裸 `"foo.pdf"`。

消歧 **只看列表内规划名**，不扫描磁盘。磁盘上已有 `foo.pdf` 时：未勾选跳过 → mini 原地覆盖（K23）；勾选 → Session 预检查 `File.Exists` → `Skipped`（不启动进程）。

运行中禁止切换输出模式、禁止改 flatten 目录。

### 添加 / 去重 / 文件夹

| 入口 | 行为 |
|------|------|
| 添加文件 | `OpenFileDialog`：`Multiselect=true`，`Filter=OFD 文件 (*.ofd)\|*.ofd` |
| 添加文件夹 | `FolderBrowserDialog`；**递归**收集目录树全部 `.ofd`（`CollectOfdFiles`：栈式遍历，跳过不可访问子目录、不跟进目录联接，防环形死循环；NTFS 大小写不敏感，覆盖 `.OFD`）；0 命中 → 状态栏「该文件夹（含子目录）中没有 .ofd 文件」（I11），不弹模态；> 5000 个先确认 |
| 拖放 | `AllowDrop`；`DataFormats.FileDrop`。文件：扩展名 `.ofd`（OrdinalIgnoreCase）。目录：同「添加文件夹」**递归**枚举。忽略其他扩展名 |
| 去重 | 规范化 `Path.GetFullPath` 后 OrdinalIgnoreCase；已在列表中则静默跳过 |
| 移除 | 删除选中行；`Running` 行不可移除 |
| 清空 | 非运行时清空 `BindingList` |

递归添加 = 产品决策（fix 2026-09-12 逆转原「不递归」锁定）：添加文件夹与拖放文件夹均递归子目录；单目录不可访问跳过不中断；不跟进目录联接。无独立「递归/非递归」开关，行为固定为递归。

### 运行控制与按钮使能

同一时刻最多一个 `ConversionSession`。`IsRunning` 在 `RunAsync` 入口置 `true`，在 `finally` 置 `false`（无论成功、取消、异常）。CTS 每轮新建（I3）：「开始」前 `new CancellationTokenSource()`，取消 / FormClosing 作用于**本轮** CTS，`RunAsync` 结束后 dispose——已取消的 token 不可复用，否则下一轮在 ConvertAsync 前立即 break、静默空转（全部行保持 Pending）。

| 控件 | Enabled 当 |
|------|------------|
| 添加文件/文件夹、拖放、移除、清空、输出单选、浏览、跳过复选框 | `!session.IsRunning` |
| 开始 | `!IsRunning && 存在 Pending && (Sidecar \|\| Flatten 目录框非空白)` |
| 取消 | `IsRunning` |
| 重试失败 | `!IsRunning && 存在 Failed 或 Cancelled` |

点「开始」时（尚未启动 Session）：

1. 若 Flatten：`FlattenDirectory` 去空白后若空 → 不应 Enabled；若仍被点到，`MessageBox` 返回。
2. `try { full = Path.GetFullPath(dir); Directory.CreateDirectory(full); } catch (Exception ex) { MessageBox.Show(ex.Message); return; }` 不启动、不改行状态。
3. `OutputPathResolver.Apply`。
4. 快照本轮要跑的作业 Id 列表（当时 `Pending` 的 Id），供 ProgressBar 使用。
5. `await session.RunAsync(...)`。

点取消（grilling R5，L1）：先弹与 FormClosing **同等风险文案**的确认框（动词改为「取消」而非「退出」）：

```text
正在转换。取消将中止当前文件。若正在覆盖已有 PDF，原文件可能已损坏且无法恢复。确定取消？
```

选「否」→ 不 `Cancel`，本轮继续。选「是」→ `cts.Cancel()`。已在步骤 3 注册的 `TryKill` 会打断当前 `WaitForExit`（仅当进程仍活着才 Kill → `Killed=true`）。K20 清理。后续 Pending 不改状态。取消确认**不**禁用整个窗体（与 FormClosing 不同：取消后用户还要看网格）。

不删除源 OFD。不删除 flatten 目标目录本身。

**重试 / 进入 Running 时清零**（`ConversionJob.ClearResultFields()`）：

- `WarningCount = 0`
- `WarningGroups` 清空
- `Fonts` 清空
- `ErrorText = null` / `""`
- `Message = null` / `""`
- `PageCount = null`
- `ElapsedMs = null`
- `ExitClass = null`
- `ProcessExitCode = null`
- 保留 `Id`、`SourcePath`；`OutputPath` 由下一次 `Apply` 决定（Pending 可改，非 Pending 不改）

「重试失败」：对每个 `Failed`/`Cancelled` 先 `ClearResultFields()` 再 `Status = Pending`。

**FormClosing / 进程寿命（PR2 必须做，否则关窗会留下 ofdpipe 继续写用户 PDF）：**

使用 `async void OnFormClosing` + `_forceClose` 守卫。**禁止**在 `IsRunning==true` 时真正 `Close()` / Dispose 窗体。

```csharp
bool _forceClose;
bool _closing; // handler 自守卫（I2）；job 写入本身安全，见下第 4 条

async void OnFormClosing(object sender, FormClosingEventArgs e)
{
    if (_forceClose) return;
    if (_closing) { e.Cancel = true; return; }   // I4：等待期第二次关闭直接挡回，不再弹 MessageBox
    if (!_session.IsRunning) return;

    var r = MessageBox.Show(this,
        "正在转换。关闭将取消当前文件。若正在覆盖已有 PDF，原文件可能已损坏且无法恢复。确定退出？",
        "OfdPipe.Gui", MessageBoxButtons.YesNo);
    if (r != DialogResult.Yes) { e.Cancel = true; return; }

    e.Cancel = true;          // 挡住这一次关闭
    this.Enabled = false;     // G2：先禁用整个 UI，防关闭风暴里重入点击
    _closing = true;          // handler 自守卫（I2）
    _cts.Cancel();            // Register(TryKill) 打断当前 WaitForExit（Kill 3s 封顶，I1 终结）
    while (_session.IsRunning)
        await Task.Delay(50); // J3：禁止 Task.Yield()（会把单核打满 100%）
    _forceClose = true;
    Close();                  // 此时 IsRunning 已是 false
}
```

1. `!IsRunning` → 允许关闭。
2. 运行中选「否」→ `e.Cancel = true`。
3. 选「是」→ 取消当前进程，**等到 `!IsRunning`**，再 `_forceClose` 后 `Close()`。不另设 5s 墙钟：Kill 路径已有 3s `WaitForExit` 封顶；卡死进程是已接受风险，但不得在 Session 还在写 job 时 Dispose 窗体。
4. `_closing` 语义（I2）：窗体 Dispose 发生在 `IsRunning==false` **之后**，Session 的 job 赋值与 `progress.Report` 全部先于 `Close()` 完成 → **安全，无需 no-op**；真正可能迟到的是已入队的 progress 回调与版本探测 continuation，由 `MainForm` 的 `OnJobUpdated` handler 与 `TryGetVersionAsync` continuation 以 `if (_closing || IsDisposed) return` 自守卫。Core 的 `RunAsync` 签名不变。
5. `Program.Main` 保持同步：`[STAThread] static void Main()` → `Application.Run(new MainForm())`。**不要** naked `async void Main`。Start 按钮可以是 `async void`，但必须 `try/catch`。

### 详情面板与警告去重

网格 **禁止** 绑定 `warnings[]` 原始数组。`sample.ofd` 实测 162 条，仅 3 种 `(kind, message)`：

| kind | message（摘要） | count | location |
|------|-----------------|-------|----------|
| MissingResource | ColorSpace 5 referenced but not found… | 106 | 无 |
| MissingResource | DrawParam ID 4 not found in resources | 54 | 无 |
| MissingResource | seal 1: ColorSpace 4 referenced… | 2 | `seal 1: host-page 1` |

解析后立刻折叠进作业对象，丢弃原始 162 元列表。`Warnings`/`Fonts` 反序列化可能为 `null`（DCJS 在 JSON 省略该成员时），折叠前必须空合并为 empty。

```csharp
public sealed class WarningGroup
{
    public string Kind { get; set; }          // MissingResource
    public string Message { get; set; }       // 原文
    public int Count { get; set; }
    public bool Hard { get; set; }            // 任一条 hard=true 则 true
    public string Location { get; set; }      // 首次非空 location，可空
}

public sealed class FontRecord
{
    public string Name { get; set; }
    public bool Missing { get; set; }
    public int HitCount { get; set; }
    public string Source { get; set; }
}
```

详情面板：

1. **错误**：`error` / stderr，等宽、只读、可全选。右键或按钮「复制」。
2. **警告摘要**：先按 `kind` 合计一行（`MissingResource　162`）；再列出 `(kind, message)` 及次数。不把 162 行铺进 UI。
3. **字体**：标准引擎显示（可空表）；迷你引擎 **隐藏** 字体区。
4. **多选（J7 取代 I8）**：`SelectionMode = FullRowSelect`、`ReadOnly = true`、`AllowUserToDeleteRows = false`。详情面板取 `CurrentRow?.DataBoundItem`（无当前行则清空详情）。**不要**直接访问 `SelectedRows[0]`（点单元格时可能为空并抛越界）。

网格「警告」列只显示整数 `WarningCount`。「说明」列：失败用错误第一行；成功(警告)用 `kind ×count` 以分号拼接。

双击行：若状态 ∈ {`Succeeded`, `SucceededWithWarnings`} 且 `File.Exists(OutputPath)`，则

```csharp
Process.Start(new ProcessStartInfo(outputPath) { UseShellExecute = true });
```

`Skipped` 且文件存在时 **允许** 同样打开（PDF 是用户已有文件）。`Failed` / `Pending` / `Running` / `Cancelled` 不打开。`Process.Start` 异常（无 PDF 关联程序）用 `MessageBox` 显示异常消息。仅打开扩展名为 `.pdf` 的规划路径。

右键菜单（PR3，I5 / L3）：

| 项 | 使能 | 行为 |
|----|------|------|
| 打开 PDF | 同双击：`Succeeded` / `SucceededWithWarnings` / `Skipped` 且 `File.Exists(OutputPath)` 且扩展名为 `.pdf` | `Process.Start` + `UseShellExecute=true` |
| 打开所在文件夹 | `OutputPath` 非空且其**父目录**存在 | `explorer.exe /select,"{OutputPath}"`（规划的输出 PDF，不是源 OFD）。文件本身可不存在：Windows 仍打开父目录并尝试选中 |
| 重新转换 | 终态行 `Succeeded` / `SucceededWithWarnings` / `Skipped` | 置回 `Pending` + `ClearResultFields()` |
| 复制错误 | `ErrorText` 非空 | 剪贴板 |
| 复制源路径 | 始终 | 剪贴板 `SourcePath` |

父目录不存在 → `MessageBox` 显示异常/说明，不静默。`Process.Start` / `explorer` 异常同样 `MessageBox`。

### 启动序列

```mermaid
flowchart TD
  A["Main STAThread 同步"] --> B{同目录 ofdpipe.exe?}
  B -->|是| S[Engine=Standard]
  B -->|否| C{同目录 ofdpipe-mini.exe?}
  C -->|是| M[Engine=Mini]
  C -->|否| X["MessageBox: 未找到 ofdpipe.exe 或 ofdpipe-mini.exe。请将其中至少一个与 OfdPipe.Gui.exe 放在同一目录后重新启动。"]
  X --> D[Environment.Exit(1)]
  S --> E[EnableVisualStyles + Application.Run MainForm]
  M --> E
  E --> F["Shown: TryGetVersionAsync(已选 exe) 不 Wait"]
  F --> I[用户立即可以操作]
  F -->|Trim 等于 产品 空格 ExpectedCliVersion| G[状态栏 = stdout Trim]
  F -->|有输出但不匹配| Gw[状态栏软警告]
  F -->|失败 / 超时 / 空串| H["状态栏: 产品（版本未知）"]
```

定位只在 `BaseDirectory`，不搜 PATH。产品名：标准 `ofdpipe`，迷你 `ofdpipe-mini`。比较：`string.Equals(stdout.Trim(), product + " " + ExpectedCliVersion, Ordinal)`。`ExpectedCliVersion = "0.1.0-beta.2"`。引擎在 `Program.Main` 选定后冻结，传给 `MainForm`，运行中不换。

V1 **不做** 自定义 .NET 4.8 检测；缺失时由 OS 显示「需要安装 .NET Framework」类对话框即可。

### 线程模型

锁定如下，否则 `BindingList` + `DataGridView` 会在线程池 `PropertyChanged` 时抛 `InvalidOperationException`：

1. UI 线程：STA，WinForms 消息泵。`Program.Main` 同步。
2. 在 **UI 线程** 构造 `var progress = new Progress<ConversionJob>(OnJobUpdated);`（`Progress<T>` 捕获当前 `SynchronizationContext`）。
3. Start 处理器：

```csharp
async void OnStartClick(...)
{
    try
    {
        // 校验 flatten、CreateDirectory、Apply、snapshot ids
        await _session.RunAsync(jobs, options, progress, cts.Token);
        // 此处回到 UI 线程（RunAsync 内禁止 ConfigureAwait(false)）
    }
    catch (Exception ex)
    {
        MessageBox.Show(this, ex.Message, "OfdPipe.Gui");
    }
    finally
    {
        // IsRunning 应由 Session.finally 复位；这里再刷新按钮
        UpdateCommands();
    }
}
```

4. `ConversionSession.RunAsync`：**禁止** `ConfigureAwait(false)`；**禁止**被 `Task.Run` 包一层。内部 `await runner.ConvertAsync` 之后给 `ConversionJob` 赋值（此时仍在 UI 线程）。（I2）窗体 Dispose 晚于 `IsRunning=false`，这些写入全部安全、无需 no-op；no-op 义务在 `MainForm` 侧：`OnJobUpdated` handler 与 `TryGetVersionAsync` continuation 以 `if (_closing || IsDisposed) return` 自守卫。V1：Session 在 await 之后赋值 + `progress.Report` 刷新页脚。
5. `ConvertAsync` 严格按编号步骤 1–6：`Start` → `CopyToAsync` stdout+stderr → `ct.Register(TryKill)` → `WaitForExit` → `await` copy tasks → UTF-8。`Task.Run` **只**包 `WaitForExit` 循环，不写绑定属性。
6. `ConversionJob` 实现 `INotifyPropertyChanged`（`System.dll`）。每个会被网格/详情读到的 set 都 raise。构造函数：`ConversionJob(Guid id, string sourceFullPath)`，`Status=Pending`。
7. `FormClosing` 为 `async void`，见运行控制；等到 `!IsRunning` 才 `Close()`。

行级 Win32 启动失败：该行 `Failed`，**循环继续**下一 Pending。`ConvertAsync` **不得向外抛**（L4）；若仍抛，Session `finally` 把仍为 `Running` 的行标 `Failed` 后继续。只有 Start 处理器的未捕获异常才弹框中止本轮。

### 编码与长路径

- 读 report：`File.ReadAllText(path, new UTF8Encoding(false))` 或 `DataContractJsonSerializer.ReadObject(FileStream)`（无 BOM，已实测可用）。
- stderr/stdout：见 K12，仅 UTF-8。
- net48 长路径：app.manifest 已设 `longPathAware`（Win10 1607+ / Win11），解除 MAX_PATH(260) 限制 —— 批处理工具避免深层路径（OneDrive/网络共享/深层归档目录）静默丢文件。路径 ≥ 260 仍可能因个别 API 失败：捕获 `PathTooLongException` / Win32 错误，该行 `Failed`，原文进说明。
- Unicode 文件名：C# 字符串 + 引号包裹传给 Rust CLI；手测用含「合同」等中文名。

### 构建与调试

Gui（运行时程序集 = 这一个 exe）：

```xml
<!-- src/OfdPipe.Gui/OfdPipe.Gui.csproj 关键片段 -->
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>WinExe</OutputType>
    <TargetFramework>net48</TargetFramework>
    <UseWindowsForms>true</UseWindowsForms>
    <PlatformTarget>x64</PlatformTarget>
    <Prefer32Bit>false</Prefer32Bit>
    <AssemblyName>OfdPipe.Gui</AssemblyName>
    <AppManifest>app.manifest</AppManifest>
    <LangVersion>10</LangVersion>
    <AutoGenerateBindingRedirects>true</AutoGenerateBindingRedirects>
  </PropertyGroup>
  <ItemGroup>
    <Compile Include="..\OfdPipe.Core\**\*.cs"
             Exclude="..\OfdPipe.Core\obj\**\*.cs;..\OfdPipe.Core\bin\**\*.cs"
             Link="Core\%(RecursiveDir)%(Filename)%(Extension)" />
  </ItemGroup>
  <Target Name="CopyOfdPipe" AfterTargets="Build">
    <ItemGroup>
      <_OfdPipeBin Include="$(MSBuildThisFileDirectory)..\..\ofdpipe.exe"
                   Condition="Exists('$(MSBuildThisFileDirectory)..\..\ofdpipe.exe')" />
      <_OfdPipeBin Include="$(MSBuildThisFileDirectory)..\..\ofdpipe-mini.exe"
                   Condition="Exists('$(MSBuildThisFileDirectory)..\..\ofdpipe-mini.exe')" />
      <_OfdPipeBin Include="$(MSBuildThisFileDirectory)..\..\sample.ofd"
                   Condition="Exists('$(MSBuildThisFileDirectory)..\..\sample.ofd')" />
    </ItemGroup>
    <Copy SourceFiles="@(_OfdPipeBin)"
          DestinationFolder="$(TargetDir)"
          SkipUnchangedFiles="true"
          Condition="'@(_OfdPipeBin)' != ''" />
  </Target>
</Project>
```

Core（仅测试；**无** `UseWindowsForms`）。SDK-style net48 会引用 `System.Runtime.Serialization`（DCJS）；若裸 `csc` 需 `/r:System.Runtime.Serialization.dll`：

```xml
<!-- src/OfdPipe.Core/OfdPipe.Core.csproj -->
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net48</TargetFramework>
    <PlatformTarget>x64</PlatformTarget>
    <Prefer32Bit>false</Prefer32Bit>
    <LangVersion>10</LangVersion>
  </PropertyGroup>
</Project>
```

`app.config` 声明 `sku=".NETFramework,Version=v4.8"`。`app.manifest` 设 `dpiAware` / `dpiAwareness PerMonitorV2`（有回退）。

开发机：VS 2019/2022「.NET 桌面开发」+ 4.8 targeting pack。

发布（不要传 `/p:Platform=x64`，以免 SDK sln 的 AnyCPU 把输出指到 `bin\x64\Release\net48` 而清单去 `bin\Release\net48`）：

```text
dotnet build src/OfdPipe.Gui/OfdPipe.Gui.csproj -c Release
```

zip 目录：`src/OfdPipe.Gui/bin/Release/net48\` 中的 `OfdPipe.Gui.exe`、`OfdPipe.Gui.exe.config`、以及 PostBuild 拷入的至少一份 CLI（`ofdpipe.exe` 与/或 `ofdpipe-mini.exe`）。确认 **没有** `OfdPipe.Core.dll`。手测：`corflags OfdPipe.Gui.exe` → x64、非 32BITREQ。

---

## API / 接口变更

绿场，无旧 API。下列类型编进 `OfdPipe.Gui.exe`，并出现在测试用 Core classlib 中。名称可微调，语义不可变。

```csharp
namespace OfdPipe.Core
{
    public enum JobStatus
    {
        Pending,
        Running,
        Succeeded,
        SucceededWithWarnings,
        Skipped,
        Failed,
        Cancelled
    }

    public enum OutputMode { Sidecar, Flatten }

    public sealed class ConversionOptions
    {
        public string OfdPipeExePath { get; set; }
        public OutputMode OutputMode { get; set; }
        public string FlattenDirectory { get; set; } // Flatten 时由 GUI 保证非空
        public bool SkipExisting { get; set; }
    }

    public sealed class ConversionJob : INotifyPropertyChanged
    {
        public ConversionJob(Guid id, string sourceFullPath) { /* Status=Pending */ }

        public Guid Id { get; }
        public string SourcePath { get; }
        public string OutputPath { get; set; }          // INPC
        public JobStatus Status { get; set; }           // INPC
        public int? PageCount { get; set; }             // INPC
        public int? ElapsedMs { get; set; }             // INPC
        public int WarningCount { get; set; }           // INPC
        public string Message { get; set; }             // INPC
        public string ErrorText { get; set; }           // INPC
        public IList<WarningGroup> WarningGroups { get; }
        public IList<FontRecord> Fonts { get; }
        public int? ProcessExitCode { get; set; }       // INPC
        public string ExitClass { get; set; }           // INPC
        public event PropertyChangedEventHandler PropertyChanged;

        public void ClearResultFields() { /* 见运行控制；每个 set 都 raise */ }
    }

    public sealed class WarningGroup
    {
        public string Kind { get; set; }
        public string Message { get; set; }
        public int Count { get; set; }
        public bool Hard { get; set; }
        public string Location { get; set; }
    }

    public sealed class FontRecord
    {
        public string Name { get; set; }
        public bool Missing { get; set; }
        public int HitCount { get; set; }
        public string Source { get; set; }
    }

    public sealed class OutputSnapshot
    {
        public bool Existed { get; set; }
        public DateTime? LastWriteTimeUtc { get; set; }
        public long? FileLength { get; set; }           // J5：FAT32 2s 精度兜底
    }

    public sealed class FileConversionResult
    {
        public bool Killed { get; set; }
        public int? ExitCode { get; set; }
        public string StandardErrorText { get; set; }
        public string StandardOutputText { get; set; }
        public ReportDocument Report { get; set; }   // 缺失或解析失败则为 null
        public string ParseError { get; set; }
        public OutputSnapshot OutputBefore { get; set; }
        public bool DeletedIncompleteOutput { get; set; }
        public Exception StartException { get; set; }
    }

    public interface IOfdPipeRunner
    {
        // 不得向外抛：启动失败进 StartException，其它进 ParseError / stderr 字段（L4）。
        Task<FileConversionResult> ConvertAsync(
            string exePath,
            string inputPath,
            string outputPath,
            CliEngine engine,
            CancellationToken cancellationToken);

        // best-effort。失败/超时返回 null。禁止在 UI 线程同步 Wait。
        // 与 ConvertAsync 相同的 1–6 步；timeout 到期走 TryKill。K5 flags，读 stdout。
        Task<string> TryGetVersionAsync(string exePath, TimeSpan timeout, CancellationToken ct);
    }

    public sealed class ConversionSession
    {
        public bool IsRunning { get; } // RunAsync 期间为 true，finally 复位

        // 只处理 Status==Pending 的作业，串行。
        // 禁止 ConfigureAwait(false)。progress 在 UI 线程构造。
        // ConvertAsync 不抛；SkipExisting 在调用 runner 前由 Session 预检查。
        // 每行 finally 若仍 Running → Failed，然后继续后续 Pending（L4）。
        public Task RunAsync(
            IList<ConversionJob> jobs,
            ConversionOptions options,
            IProgress<ConversionJob> progress,
            CancellationToken cancellationToken);
    }

    public static class OutputPathResolver
    {
        // Flatten：used 只含 GetFullPath；先种子非 Pending，再给 Pending 分配。
        public static void Apply(IList<ConversionJob> jobs, ConversionOptions options);
    }

    public static class OutputCleanup
    {
        public static bool ShouldDeleteOutput(
            OutputSnapshot before,
            bool existsAfter,
            DateTime? lastWriteTimeUtcAfter,
            long? lengthAfter);
    }

    public enum CliEngine { Standard, Mini }

    public sealed class DetectedCli
    {
        public CliEngine Engine { get; set; }
        public string ExePath { get; set; }
        public string ProductName { get; set; } // "ofdpipe" | "ofdpipe-mini"
    }

    public static class OfdPipeLocator
    {
        // 有 ofdpipe.exe → Standard；否则 ofdpipe-mini.exe → Mini；否则 null。
        public static DetectedCli TryDetect();
    }

    public static class JobStatusMapper
    {
        public static JobStatus Map(FileConversionResult result, CliEngine engine);
        public static string ToDisplayName(JobStatus status); // 中文表
    }
}
```

GUI 不直接拼命令行、不直接反序列化 JSON。`MainForm` 只操作 `BindingList<ConversionJob>` 与 `ConversionSession`。

页脚计数由 **整个** `BindingList` LINQ 得出（成功/警告/失败/跳过/待处理/已取消），不另做全局可变计数器。

**ProgressBar（本轮快照，禁止用全表终态数当 Value）：**

```text
runIds = 点开始时 Status==Pending 的 Id 列表（不可变快照）
Maximum = runIds.Count（若为 0 则不显示/保持 1 以免 WinForms 约束问题）
Value   = runIds 中当前已进入终态
          （Succeeded / SucceededWithWarnings / Skipped / Failed / Cancelled）的个数
```

取消后 Maximum 仍为本轮快照。先前已成功的行 **不计入** Value，避免 `Value > Maximum` 抛 `ArgumentOutOfRangeException`。

---

## 数据模型

无数据库、无迁移。持久化 = 用户磁盘上的 PDF + 内存中的作业列表。V1 不写 AppData。

### CLI `--report` JSON（全量 ofdpipe 对照；**V1 不使用**）

下列 JSON 为**标准引擎**真相（全量 ofdpipe 实测）。迷你引擎不读本节。

成功（`sample.ofd`，节选；完整 warnings 162 条，GUI 不得原样进网格）：

```json
{
  "schema_version": 1,
  "summary": {
    "input_root": ".",
    "output_root": ".",
    "total": 1,
    "ok": 1,
    "fail": 0,
    "skipped": 0,
    "warnings": 162,
    "elapsed_ms": 282
  },
  "items": [
    {
      "input": "sample.ofd",
      "output": "D:/TEMP/.../sample.pdf",
      "ok": true,
      "exit_class": "success",
      "total_pages": 1,
      "elapsed_ms": 281,
      "skipped_texts": 0,
      "warning_count": 162,
      "warnings": [
        { "kind": "MissingResource", "message": "DrawParam ID 4 not found in resources", "hard": true },
        { "kind": "MissingResource", "message": "ColorSpace 5 referenced but not found, defaulting to RGB 8-bit", "hard": true },
        { "kind": "MissingResource", "message": "seal 1: ColorSpace 4 referenced but not found, defaulting to RGB 8-bit", "location": "seal 1: host-page 1", "hard": true }
      ],
      "fonts": [
        { "name": "Courier New", "missing": false, "hit_count": 6, "source": "System" },
        { "name": "宋体", "missing": false, "hit_count": 36, "source": "System" },
        { "name": "楷体", "missing": false, "hit_count": 48, "source": "System" }
      ]
    }
  ]
}
```

跳过（`--skip-existing`，exit 0）：

```json
{
  "schema_version": 1,
  "summary": { "total": 1, "ok": 0, "fail": 0, "skipped": 1, "warnings": 0, "elapsed_ms": 0 },
  "items": [
    {
      "input": "sample.ofd",
      "output": "D:/.../sample.pdf",
      "ok": true,
      "exit_class": "skipped",
      "total_pages": 0,
      "elapsed_ms": 0,
      "warning_count": 0,
      "warnings": [],
      "fonts": []
    }
  ]
}
```

损坏文件（exit 2，**有** report）：

```json
{
  "items": [
    {
      "input": "D:/.../bad.ofd",
      "output": null,
      "ok": false,
      "exit_class": "error",
      "error": "model error: zip error: invalid Zip archive: Could not find EOCD"
    }
  ]
}
```

缺失文件（exit 2，**无** report）：stderr 形如 `Error reading input file 'D:\no-such-file-ofdpipe.ofd': 系统找不到指定的文件。 (os error 2)`（UTF-8）。

### DTO（Core）

```csharp
[DataContract]
public sealed class ReportDocument
{
    [DataMember(Name = "schema_version", IsRequired = false)]
    public int SchemaVersion { get; set; }

    [DataMember(Name = "summary", IsRequired = false)]
    public ReportSummary Summary { get; set; }

    [DataMember(Name = "items", IsRequired = false)]
    public List<ReportItem> Items { get; set; }
}

[DataContract]
public sealed class ReportSummary
{
    [DataMember(Name = "input_root", IsRequired = false)] public string InputRoot { get; set; }
    [DataMember(Name = "output_root", IsRequired = false)] public string OutputRoot { get; set; }
    [DataMember(Name = "total", IsRequired = false)] public int Total { get; set; }
    [DataMember(Name = "ok", IsRequired = false)] public int Ok { get; set; }
    [DataMember(Name = "fail", IsRequired = false)] public int Fail { get; set; }
    [DataMember(Name = "skipped", IsRequired = false)] public int Skipped { get; set; }
    [DataMember(Name = "warnings", IsRequired = false)] public int Warnings { get; set; }
    [DataMember(Name = "elapsed_ms", IsRequired = false)] public int ElapsedMs { get; set; }
}

[DataContract]
public sealed class ReportItem
{
    [DataMember(Name = "input", IsRequired = false)] public string Input { get; set; }
    [DataMember(Name = "output", IsRequired = false)] public string Output { get; set; } // 可 null
    [DataMember(Name = "ok", IsRequired = false)] public bool Ok { get; set; }
    [DataMember(Name = "exit_class", IsRequired = false)] public string ExitClass { get; set; }
    [DataMember(Name = "total_pages", IsRequired = false)] public int? TotalPages { get; set; }
    [DataMember(Name = "elapsed_ms", IsRequired = false)] public int? ElapsedMs { get; set; }
    [DataMember(Name = "skipped_texts", IsRequired = false)] public int? SkippedTexts { get; set; }
    [DataMember(Name = "warning_count", IsRequired = false)] public int? WarningCount { get; set; }
    [DataMember(Name = "warnings", IsRequired = false)] public List<ReportWarning> Warnings { get; set; }
    [DataMember(Name = "fonts", IsRequired = false)] public List<ReportFont> Fonts { get; set; }
    [DataMember(Name = "error", IsRequired = false)] public string Error { get; set; }
}

[DataContract]
public sealed class ReportWarning
{
    [DataMember(Name = "kind", IsRequired = false)] public string Kind { get; set; }
    [DataMember(Name = "message", IsRequired = false)] public string Message { get; set; }
    [DataMember(Name = "location", IsRequired = false)] public string Location { get; set; }
    [DataMember(Name = "hard", IsRequired = false)] public bool Hard { get; set; }
}

[DataContract]
public sealed class ReportFont
{
    [DataMember(Name = "name", IsRequired = false)] public string Name { get; set; }
    [DataMember(Name = "missing", IsRequired = false)] public bool Missing { get; set; }
    [DataMember(Name = "hit_count", IsRequired = false)] public int HitCount { get; set; }
    [DataMember(Name = "source", IsRequired = false)] public string Source { get; set; }
}
```

解析策略：

- 单文件调用只取 `items[0]`。`Items` 为 null 或空 ⇒ Failed「报告无 items」。
- `item.Warnings ?? empty`，`item.Fonts ?? empty` 再折叠（省略成员时 DCJS 给 null，不是 `[]`）。
- 网格「输出 PDF」列永远显示 GUI 规划的 `ConversionJob.OutputPath`，不以 JSON 里可能相对、正斜杠或 `null` 的 `output` 覆盖。
- `schema_version != 1`：仍尽力读取已知字段；不把未知版本当硬失败，除非连 `items` 都没有。
- `DataContractJsonSerializer` 默认忽略未知 JSON 成员。
- 测试夹具：成功+警告（3 条 warning 即可）、skipped、error、`output: null`、省略 `warnings` 的稀疏 item。

### 临时文件生命周期

```
%TEMP%\OfdPipeGui\report-{guid}.json
```

- 启动 Session 时可 `Directory.CreateDirectory` 一次。
- 每个进程一次 guid。
- `finally`：`File.Delete` 忽略 `IOException`。
- 不删除 `%TEMP%\OfdPipeGui` 目录本身。
- ofdpipe 内部若另有临时文件：未知，列为已接受风险，GUI 不扫 CLI 工作目录。
- **不**把转换输出写到该 temp 目录再 replace（K23）。

---

## 备选方案

### 1. 一文件一进程 vs ofdpipe 目录模式 vs 临时目录 staging

| 方案 | 做法 | 优点 | 缺点 |
|------|------|------|------|
| **A. 一文件一进程（采纳）** | GUI 列表有什么就调一次 CLI | 任意多目录；每行 exit/stderr 独立；取消粒度是当前文件；跳过由 GUI `File.Exists` 对齐 | 每文件进程开销；数百文件则数百次启动（目标规模下可接受） |
| B. ofdpipe 目录模式 | 把输入当成一个根目录交给 CLI | 一次进程，自带 summary | 用户文件来自多处，**没有**单一 input root；进度是 CLI 的 `[n/m]` 文本，和 GUI 行模型不一致；部分失败 exit 1 难以精确铺到任意列表 |
| C. staging 树 | 把选中文件 copy/hardlink 进临时目录，再目录模式 | 能复用 CLI 批量 | 复制大 OFD 费时费空间；hardlink 跨盘失败；输出还要映射回真实路径；取消语义脏；Windows 权限/杀软对 temp 树不友好 |

拒绝 B/C：grilling 已锁 A。目录模式仅作为「用户将来若做整目录转换」的潜在增强，**不**进入 V1。

### 2. 解析 stderr vs `--report` JSON vs `--report-jsonl`

| 方案 | 优点 | 缺点 |
|------|------|------|
| **解析 stderr 警告行（V1 采纳，mini）** | 无临时文件；与 mini 契约一致；折叠后仍是 3 组而非 162 行 | 无 schema、无页数/字体；依赖 UTF-8 行格式 `warning [Kind]: message` |
| `--report` JSON（全量 ofdpipe；V1 **不**用） | item 级 ok/error/fonts/pages | mini 无此 flag（`unknown option`） |
| `--report-jsonl` | 适合目录模式流式 | mini 无；与一文件一进程不匹配 |

V1 把 stderr 折叠后的 `(Kind, Message, Count)` 当警告真相；成败仍看 **exit code**。全量 ofdpipe 的 JSON 路径已废弃。

### 3. 两文件 xcopy vs 额外 Core.dll vs 嵌入 ofdpipe vs 安装器

锁定分发是 **`OfdPipe.Gui.exe` + `ofdpipe-mini.exe`**（`.config` 为 net48 税）。备选方案必须拿「单 WinExe」来比，而不是默认为四文件。

| 方案 | 做法 | 优点 | 缺点 |
|------|------|------|------|
| **A. 两文件 xcopy：Gui.exe（Core 源码编入）+ ofdpipe-mini.exe + .config（采纳）** | Gui `Compile Include` Core `.cs` 且 **Exclude obj/bin**；测试引用独立 classlib | 符合 grilling 文件数；mini ~1.9 MiB；升级 = 换文件夹；Core 仍可单测 | 漏拷 `ofdpipe-mini.exe` 会启动失败（K3）；Gui 与测试各编译一份 Core 源码；忘记 Exclude 会 CS0579 |
| A′. Gui `ProjectReference` Core，zip 带 `OfdPipe.Core.dll` | 标准两项目引用 | 类型只编译一次 | **重开两文件锁**；同事漏拷 DLL 会 `FileNotFoundException`。拒绝 |
| A″. ILMerge / ILRepack / Costura 把 Core.dll 打进 exe | 仍可 ProjectReference | 表面上单 exe | 额外工具链、调试符号差、AV 对打包 exe 更敏感。V1 不值得 |
| B. 把 ofdpipe 当 Embedded Resource，首次释放 | 看起来「一个 GUI exe」 | 少一个要拷的文件 | V1 非目标；写盘路径、AV 误报、释放失败难诊断；仍不是真单文件 |
| C. MSI / ClickOnce / Squirrel | 开始菜单、卸载 | 标准桌面分发 | 明确非目标；ClickOnce 与内网拷贝习惯冲突 |

不引入 Newtonsoft 的原因相同：每多一个托管 DLL 就多一个「没拷全」点。

### 4. WinForms vs WPF vs Web UI 外壳

| 方案 | 优点 | 缺点 |
|------|------|------|
| **WinForms net48（采纳）** | 与 4.8 前置条件一致；DataGridView/拖放/OpenFileDialog 成熟；无运行时捆绑 | UI 现代化程度一般；HiDPI 需 manifest |
| WPF net48 | 绑定更强 | 体积/复杂度高于本工具；grilling 已锁 WinForms |
| WebView2 / 本地 ASP.NET | 漂亮 | 依赖 WebView2 运行时，破坏 xcopy；完全超出范围 |

### 5. AnyCPU Prefer32Bit vs x64（锁定 x64）

WoW64 下 32-bit 进程启动 64-bit `ofdpipe.exe` 会失败（`%1 is not a valid Win32 application` 一类错误）。`Prefer32Bit` 在 AnyCPU 的 .NET 4.5+ 默认常为 true，**这是隐蔽陷阱**：AnyCPU GUI 在 64-bit OS 上仍可能是 32-bit。因此 csproj 写死 `PlatformTarget=x64` 且 `Prefer32Bit=false`。32-bit Windows 明确不在范围。发布命令不依赖 sln 的 `Platform=x64`（见 K21）。

---

## 安全与隐私

本工具 **无网络、无账户、无云**。威胁模型很小，但仍需约束进程创建与路径。

| 威胁 | 严重度 | 缓解 |
|------|--------|------|
| 命令注入（路径含 `&`、`"`） | 中 | `UseShellExecute=false`；自写引号；不经过 `cmd.exe` |
| 启动非预期二进制 | 中 | 只执行 BaseDirectory 下名为 `ofdpipe-mini.exe` 的文件；用户不能在 UI 里改路径 |
| 用 `Process.Start` 打开非 PDF | 低 | 仅当扩展名为 `.pdf` 且状态允许时打开规划路径 |
| 临时 JSON 含源路径 | 低 | 放在当前用户 `%TEMP%`；`finally` 删除；不上传 |
| 路径穿越到删除源 OFD | 低 | Kill 清理只针对规划的 `.pdf` 输出，且用启动前快照比较 |
| 依赖混淆 / 第三方包 | 低 | V1 运行时 BCL-only；测试项目可有测试框架 NuGet，不进 xcopy |
| 把 OFD/PDF 当不可信文档打开 | 接受 | 与双击文件相同；GUI 不扫描宏/脚本 |
| 关窗后孤儿 ofdpipe 继续写用户 PDF | 中 | FormClosing 取消并等到 `!IsRunning`（见运行控制） |

不提升权限。不写 HKLM。不读其他用户目录（除非用户把那些路径加进列表）。

隐私：源路径只留在本机网格内存与 ofdpipe 报告（随即删除）。无遥测。

---

## 可观测性

- **无** 文件日志、ETW、Sentry。
- 唯一「运行记录」是网格各列 + 详情面板。关闭窗口即丢失（可接受：产物是 PDF）。
- 状态栏：ofdpipe 版本或「版本未知」；运行中可显示当前文件名。
- 页脚聚合：`已完成/总数  成功 n  成功(警告) n  失败 n  跳过 n`（另计 待处理 / 已取消，若不为 0 则显示）。「已完成/总数」的总数是 **本轮快照** 的 Pending 数，与 ProgressBar 一致；页脚里的成功/失败等计数仍对 **全表** LINQ。
- 用户诊断手段：复制错误原文；手测时对比仓库根 `sample.ofd`。
- Start 按钮 `async void`：`try/catch` → `MessageBox.Show(ex.Message)`，刷新按钮。不依赖 `Application.ThreadException` 作为第一道防线。其余未处理异常走 WinForms 默认。

不单独做性能计数器。经验值：`sample.ofd` 约 0.3 s；100 个类似文件串行约 30 s 量级 + 进程启动开销，符合「低几百文件」目标。

---

## 发布与回滚

无 feature flag、无分阶段灰度、无远程工作流（仓库目前无需要假设的 GitHub remote）。

1. `dotnet build src/OfdPipe.Gui/OfdPipe.Gui.csproj -c Release`
2. 在 `src/OfdPipe.Gui/bin/Release/net48\` 确认：`OfdPipe.Gui.exe`、`OfdPipe.Gui.exe.config`、至少一份 CLI。**不得**出现 `OfdPipe.Core.dll`。
3. `corflags OfdPipe.Gui.exe`（或 `dumpbin /headers`）确认 x64、非 32BITREQ。
4. zip 该三/两文件分发。说明前置：64-bit Windows 10/11 + .NET Framework 4.8。
5. 回滚：保留上一 zip，覆盖解压即可。GUI 与 `ofdpipe-mini.exe` **按文件夹一起换**。
6. 版本：GUI 程序集版本从 `1.0.0` 起；状态栏展示的是 **CLI** 的 `-V`。可在关于框或标题栏加 `OfdPipe.Gui 1.0.0`（可选，PR3）。

V1 只在 PR3 合并后打 zip，不要在 PR2 切片结束时当正式版发出。

---

## 风险

| 风险 | 严重度 | 缓解 |
|------|--------|------|
| 忘记 `CreateNoWindow` / 误开 `UseShellExecute` → console 闪窗 | 高 | Runner 单点封装（含 `-V`）；Code review 对照 K5；手测启动时盯任务栏 |
| 162+ 警告淹没 UI | 高 | 折叠 stderr `warning [Kind]: message`；网格只显示计数；详情按 kind 去重 |
| `Process.Kill` 留下截断 PDF | 高 | K20 `ShouldDeleteOutput`；单测纯函数 |
| **默认覆盖 + 取消毁掉用户原有 PDF** | 高 | **V1 已接受（K23）**。取消确认框点明。要保原件必须勾选跳过。不做 temp-then-replace |
| zip 给同事时漏 `ofdpipe-mini.exe` | 高 | 启动缺失即退出，文案明确「须同目录」 |
| 关窗留下孤儿 ofdpipe / 在 IsRunning 时 Dispose | 高 | FormClosing 等到 `!IsRunning` 才 Close；`_closing` 为 handler 自守卫（I2） |
| Session 异常后行停在 `Running` | 高 | L4：`ConvertAsync` 不抛；每行 finally 仍 `Running` → `Failed`，继续后续 |
| 取消按钮无确认、K23 静默丢 PDF | 高 | L1：与 FormClosing 同等确认文案 |
| Flatten 重试把已成功的 `foo.pdf` 分给另一 Pending | 高 | K11：`used` **只含完整路径**；PR1 单测断言 `GetFullPath` |
| Gui glob 编进 Core `obj\AssemblyInfo.cs`（CS0579） | 高 | Compile `Exclude` `obj\**` 与 `bin\**`；PR2 sln 先编 Core 再编 Gui |
| 取消按钮排在 `WaitForExit` 之后变成空操作 | 高 | 步骤 3 在 wait 前 `Register(TryKill)`；`Killed` 仅当真 Kill |
| ProgressBar `Value > Maximum` 崩溃 | 高 | 本轮 Id 快照；Value 只计快照内终态 |
| 跨线程改 `BindingList` 崩溃 | 高 | K13：Runner 不改 job；UI await 无 `ConfigureAwait(false)` |
| `Process.Kill` 在 `HasExited` 时抛异常 | 中 | Kill 配方；`Killed` 仅当真正对活进程调用 |
| 机器无 .NET 4.8 | 中 | OS 对话框；文档写前置条件；V1 不做自定义检测 |
| Flatten basename 冲突互相覆盖 | 中 | K11 全路径算法 + 非 Pending 种子；单测 |
| Flatten 空目录 / CreateDirectory 失败导致 `async void` 崩溃 | 中 | Start 使能与 try/catch MessageBox（K19） |
| net48 长路径 / 奇异 Unicode 名 | 中 | manifest `longPathAware` 已启用；个别 API 仍失败的行走 Failed + 原文 |
| Kill 后 ofdpipe 自有 temp 残留 | 低 | 已接受；GUI 不扫描 CLI 内部 temp |
| 误把 `--quiet`/`--report` 传给 mini | 高 | 参数构建器只输出 in/out 两路径；单测禁止 option |
| 跳过仍去调 CLI | 高 | Session 预检查 `File.Exists`，不启动进程（M4） |
| 硬警告被当成失败 | 中 | mini 无 `--strict`；exit 0 + warning 行 = 成功(警告) |
| 重试后网格残留旧警告/说明 | 中 | ClearResultFields（K18） |
| 数百次进程启动被杀软扫描 | 低 | 接受；症状为变慢，不是功能错误 |
| HiDPI 下 WinForms 布局错位 | 低 | manifest PerMonitorV2；工具栏用固定 MinimumSize 而非绝对像素堆砌 |
| SDK sln `/p:Platform=x64` 指错 zip 目录 | 中 | 发布用 `dotnet build -c Release`，zip `bin\Release\net48`（K21） |

---

## 待决问题

None — locked through R5、mini（M）与双引擎探测（N1–N10）。

工程缺口已在 **Key Decisions** 与文末 R1–R5 / mini 补记给出默认值与理由。

---

## 参考

- 本仓库：`ofdpipe-mini.exe`（0.1.0-beta.2，V1 引擎）、`sample.ofd`；全量 `ofdpipe.exe` 仅对照
- CLI：`ofdpipe-mini --help` / `-V`（2026-09-11 实测；`-V` → stdout `ofdpipe-mini 0.1.0-beta.2`）
- 警告行：`warning [Kind]: message`（UTF-8）；`sample.ofd` 162 行、三组 106+54+2
- .NET Framework 4.8 + WinForms（V1 无 DCJS）
- 进程创建：`System.Diagnostics.ProcessStartInfo`（`CreateNoWindow`、重定向、无 `ArgumentList` 于 net48）

---

## PR Plan

绿场、本地增量切片。每个 PR/commit 应可独立审查并保持可编译。不假设 Graphite 或远程 GitHub 工作流。建议 **3 个 PR**，不要拆成 8 个。V1 只在 PR3 之后打包。

### PR1 — Core：路径策略、进程监督器、双引擎解析

- **标题：** `Add OfdPipe.Core (path policy, process runner, dual-engine parse)`
- **影响文件/组件：**
  - `OfdPipe.Gui.sln`（新建）
  - `src/OfdPipe.Core/*`（classlib x64 net48；**无** WinForms；含 WarningParser **与** ReportParser/DCJS）
  - `tests/OfdPipe.Core.Tests/*` + stderr 与 JSON 夹具（无真 CLI 依赖）
  - 本 PR **不**建 Gui 窗体（WinExe 放到 PR2，以免空项目无法 F5）
- **依赖：** 无
- **变更摘要：**
  - `WarningParser`：把 stderr 行 `warning [Kind]: message` 折成 `WarningGroup`。夹具覆盖 `sample.ofd` 三组 106+54+2；忽略非 warning 行。
  - `OutputPathResolver` 单测：sidecar；flatten 三文件同 stem。**非 Pending 种子（完整路径）** 不得再得到已成功的 `foo.pdf` 全路径。
  - `ProcessArgumentBuilder` 单测：空格路径、`合同.ofd`；迷你仅 in/out；标准含 `--quiet --report`。
  - `OfdPipeLocator.TryDetect`：标准优先于迷你。
  - `OutputCleanup.ShouldDeleteOutput` 单测（未存在→存在删；时间戳变了删；大小变了删；时间戳与大小均未变不删）。
  - `OfdPipeProcessRunner`：编号步骤 1–6；`TryGetVersionAsync`（同序，3s+TryKill，参数 `-V`）。**测试不启动真 CLI**。token 必须在 wait **期间**被观察。带 `Stopwatch` 填 `ElapsedMs`。
  - `ConversionSession` + 假 `IOfdPipeRunner`：取消 job2/4 → `Succeeded, Cancelled, Pending, Pending`；job 2 抛异常 → 该行 `Failed`、后续继续（L4）；SkipExisting + 已存在输出 → 不调用 runner、标 `Skipped`。禁止离开时行仍为 `Running`。
  - `JobStatusMapper.Map(result, engine)`：公共前缀 + 按引擎分支（JSON vs exit/stderr）。Skipped 由 Session 预检查。

### PR2 — GUI 外壳：列表、启动检查、开始/取消、结果绑定

- **标题：** `Add OfdPipe.Gui shell (job list, dual-engine startup, sequential convert)`
- **影响文件/组件：**
  - `src/OfdPipe.Gui/*`（`Program.cs`、`MainForm`、manifest、app.config、**Link Core 源码**、条件 PostBuild 复制 `ofdpipe.exe`/`ofdpipe-mini.exe`/`sample.ofd`）
  - sln 加入 Gui 项目（**不要**让 Gui ProjectReference Core；Compile Include **必须** Exclude `obj`/`bin`）
- **依赖：** PR1
- **变更摘要：**
  - 启动：`TryDetect()`；都没有 → MessageBox（点名两个文件名）+ `Environment.Exit(1)`。把 `DetectedCli` 交给 MainForm。
  - 中文工具栏：添加文件、移除、清空、开始、取消。
  - Sidecar 输出；`DataGridView` `AutoGenerateColumns=false` 七列；中文状态；耗时 `{n} ms`。
  - `Progress<T>` 在 UI 构造；`await RunAsync` 无 `ConfigureAwait(false)`；Start `try/catch` MessageBox。
  - 串行转换 + 取消在 wait 期间 `Register(TryKill)`；状态机含 `SucceededWithWarnings`（用 `sample.ofd` 手测）。
  - ProgressBar 用本轮 Id 快照；页脚全表 LINQ。
  - `FormClosing`：`async void` + `_forceClose`；等到 `!IsRunning` 才 Close（`await Task.Delay(50)`，禁止 `Task.Yield()`）；`_closing` 为 handler 自守卫（I2），Session 写入无需 no-op。取消按钮与关窗同等确认（L1）。
  - 手检：先 `dotnet build` Core，再 `dotnet build OfdPipe.Gui.sln -c Release`，确认无 CS0579，zip 仍无 `OfdPipe.Core.dll`。
  - **不做** `-V` 状态栏。flatten/skip/详情/拖放/重试留给 PR3。

### PR3 — UX 补全：skip、flatten 消歧、详情、重试、拖放、状态栏版本

- **标题：** `Complete V1 UX (skip-existing, flatten collision, details, retry, drag-drop)`
- **影响文件/组件：**
  - `src/OfdPipe.Gui/MainForm*`（布局按本文线框）
  - 必要时 Core 小修（若 PR1 缺口）
- **依赖：** PR2
- **变更摘要：**
  - 输出单选 + 浏览；Flatten 目录非空才启用开始；`CreateDirectory` 失败 MessageBox。
  - flatten 使用 PR1 消歧（含非 Pending 种子）。
  - 「跳过已存在 PDF」→ Session `File.Exists` 预检查；网格出现 `Skipped`（不调 CLI）。
  - 详情面板：错误原文、kind 合计、message 去重；**无字体表**（mini 不输出 fonts）；复制到剪贴板。
  - 「重试失败」+ `ClearResultFields`。
  - 拖放文件/文件夹（递归子目录）；添加文件夹按钮。
  - 双击打开 PDF；行右键菜单：打开 PDF / 打开所在文件夹（输出 PDF 规划路径，L3）/ **重新转换**（终态行，I5）/ 复制错误 / 复制源路径。
  - `Shown` 启动 `TryGetVersionAsync`（不 Wait），continuation 按 L5 精确匹配写状态栏三态。
  - 手测清单：
    - `sample.ofd` → 成功(警告)/162/三组警告 106+54+2；页数空白；耗时有值；字体空
    - 损坏/缺文件 → 失败且 stderr 原文；页数/耗时空白（L2）
    - 缺文件 → 失败且 stderr（UTF-8 中文 OS 句）；页数/耗时空白
    - 已存在 PDF + 勾选跳过 → 跳过；页数/耗时空白（不要显示 0）
    - 取消中途（无原 PDF）→ 确认框 → 当前已取消、其余待处理、无半截 PDF
    - **已存在 PDF + 未勾选跳过 + 取消** → 确认框（L1）→ 原 PDF 被毁掉（K23 接受）
    - flatten 三同 stem，先成功第一条再重试后两条 → 不得覆盖 `foo.pdf`
    - `corflags` GUI 为 x64
    - zip 内无 `OfdPipe.Core.dll`

合并顺序：PR1 → PR2 → PR3。之后 zip `bin\Release\net48` 作为 V1。

---

## grill-with-docs 评审补记（2026-09-11）

本节记录 grill-with-docs 访谈对本文的补充裁决。产品与工程缺省仍以本文为准；本节为**权威裁决**，与 `docs/adr/`、`docs/glossary.md` 同步。冲突时以本节为准。

### 实证复核

实现前重跑 `ofdpipe.exe` 核对本文实测表，全部一致：

| 声明 | 复核结果 |
|------|----------|
| `-V` → stdout | `ofdpipe 0.1.0-beta.2`，exit 0，stderr 空 ✓ |
| 缺输入 → exit 2、**不写** report | exit 2；stderr `Error reading input file '…'：系统找不到指定的路径 (os error 3)`；无 JSON ✓（OS 文案依父目录是否存在在「文件/路径」间变，GUI 均原样透传，无影响） |
| 成功+162 警告 → exit 0、写 JSON | exit 0，JSON 存在 ✓ |
| `--quiet` 仍打 warning 计数到 stderr | stderr 恰 22 bytes = `162 warning(s) hidden` ✓ |
| `--skip-existing` → `ok:true` + `exit_class:"skipped"` | 完整命中 ✓ → 坐实「必须先看 exit_class」 |

### R1 裁决（G1–G4；G5 不采纳）

| # | 裁决 | 生效处 |
|---|------|--------|
| G1 | `RunAsync` 入口防重入：`IsRunning` 已 true 则直接返回（不启动第二会话）；Start 处理器**第一行**同步禁用「开始」（及相关控件），不等 `IsRunning` 生效。消除「开始」双击竞态 | §运行控制、§线程模型；ADR-0005 |
| G2 | FormClosing 选「是」后**先** `this.Enabled=false`（等待期禁整个 UI，防关闭风暴里重入点击），再 `while(_session.IsRunning) await Task.Delay(50)`（J3 取代原稿 `Task.Yield()`） | §运行控制 FormClosing；ADR-0005 |
| G3 | `-V` 结果与预期 `0.1.0-beta.2` **不匹配** → 状态栏**软警告**（区别于普通「版本未知」），**永不**弹模态/阻止启动。防同事拷错 `ofdpipe.exe` 后解析失败显得含糊。比较规则见 L5 | §启动序列；ADR-0001 |
| G4 | (a) Flatten 目录里与本列表无关的旧 `foo.pdf`，未勾跳过 → 原地覆盖，**维持产品默认**，不加提示/不改名/不把磁盘扫描扩到列表外；(b) 「重试失败」置回 `Pending` 后**不自动开跑**——用户必须再点「开始」，保持显式启动 | §输出路径策略、§运行控制；ADR-0004 / ADR-0003 |
| ~~G5~~ | 性能（进程启动/杀软开销，100 文件并非 30s 量级）——提出后**用户裁定不采纳**，不作为设计约束。结构不变 | — |

### R2 裁决（H1–H3）

| # | 裁决 | 生效处 |
|---|------|--------|
| H1 | `Program.Main` 命名 `Mutex` 单实例（进程存活期静态持有，`createdNew` 判定；本地/用户会话名即可，不必 `Global\` 前缀），第二实例弹「OfdPipe.Gui 已在运行」即退。防两个 GUI 并行转换同一输入/输出互踩出残破 PDF | `Program.Main` / §启动序列；ADR-0005 |
| H2 | 运行期（`IsRunning`）拖放 drop handler 直接 return（可选叠加 `AllowDrop=false`）——按钮禁用不等于窗口不接 drop | §添加/去重、§运行控制；ADR-0005 |
| H3 | 终态行（`Succeeded` / `SucceededWithWarnings` / `Skipped`）提供「重新转换」：置回 `Pending` + `ClearResultFields()`，复用重试语义；`OutputPath` 由下一次 `Apply` 决定。补上状态机缺失的「终态 → 待处理」入口（原唯一路径是删行再加） | §作业状态机、§运行控制；ADR-0003 |

### 状态机增补（H3）

新增三条转移，其余不变：

```mermaid
stateDiagram-v2
  Succeeded --> Pending: 重新转换（ClearResultFields）
  SucceededWithWarnings --> Pending: 重新转换（ClearResultFields）
  Skipped --> Pending: 重新转换（ClearResultFields）
```

### R3 裁决（I1–I11；I6 复核无缺口）

| # | 裁决 | 生效处 |
|---|------|--------|
| I1 | Kill 路径终结：Kill 后 3s 封顶仍 `!HasExited` → `p.Dispose()` 关管道句柄（drain 任务 fault 完成）；drain `await` 一律 try/catch；kill 路径不读 temp report（映射规则 1 优先）。取消后 UI 必在 ~3s 内拿回控制权，无无限挂起；OS 层面僵尸进程残留仍为已接受风险，但不再阻塞 UI。`TryGetVersionAsync` 同样适用 | §进程启动契约编号步骤；ADR-0002 |
| I2 | `_closing` no-op 语义修正：窗体 Dispose 发生在 `IsRunning=false` 之后，Session 的 job 赋值与 `progress.Report` 全部先于 `Close()` 完成 → 安全、无需 no-op；真正风险只是已入队回调/continuation 迟到执行 → `OnJobUpdated` handler 与 `TryGetVersionAsync` continuation 在 MainForm 以 `if (_closing \|\| IsDisposed) return` 自守卫；Core `RunAsync` 签名不变 | §线程模型、§运行控制 FormClosing；ADR-0005 |
| I3 | 单轮 CTS：每次「开始」前 `new CancellationTokenSource()`；取消 / FormClosing 作用于**本轮** CTS；`RunAsync` 结束后 dispose。已取消 token 不可复用，否则下一轮立即 break、静默空转（全部行保持 Pending） | §运行控制；ADR-0005 |
| I4 | FormClosing 重入：`_closing==true` 期间第二次关闭 → 直接 `e.Cancel=true`，不再弹第二个 MessageBox | §运行控制 FormClosing；ADR-0005 |
| I5 | 「重新转换」UI 入口 = 行右键菜单（仅终态行 `Succeeded`/`SucceededWithWarnings`/`Skipped` 可用）；双击保留「打开 PDF」；「重试失败」按钮不变（仅 `Failed`/`Cancelled`） | §详情面板（右键菜单）、PR3；ADR-0003 |
| I6 | （复核无缺口）H3 重新转换 + flatten 命名稳定：列表顺序不变、贪心分配确定性 ⇒ 重新转换的行再分配得同名；只有「删行再加」才会换位改名（K11「列表顺序=添加顺序」已接受） | ADR-0003（注） |
| I7 | G3 预期版本 `0.1.0-beta.2` 设为命名常量（`ExpectedCliVersion`）；CLI 升级按整文件夹替换，常量随发布更新 | ADR-0001（注） |
| I8 | 详情面板取首行（原稿 `SelectedRows[0]`）。**已被 J7 取代**：`FullRowSelect` + `CurrentRow?.DataBoundItem` | §详情面板与警告去重 |
| I9 | `killed` 标志由取消回调线程写、等待循环线程读 → 必须跨线程可见（Interlocked/volatile 语义），禁用裸 bool | §进程启动契约；ADR-0002 |
| I10 | 不变式措辞修正：「至多一个 ofdpipe 进程」→「至多一个 ofdpipe **转换**进程」；`-V` 探测为 best-effort 旁路进程（3s 内自杀、无写盘），不计入串行约束 | glossary 不变式 |
| I11 | 「添加文件夹」0 命中 → 状态栏提示「该文件夹中没有 .ofd 文件」，不弹模态 | §添加/去重/文件夹 |

### 实现约束清单

实现时逐条对照（均已并入对应 ADR / glossary）：

1. Start handler 首行同步禁「开始」；`RunAsync` 入口防重入（G1）。
2. FormClosing「是」路径先 `this.Enabled=false`（G2）。
3. `TryGetVersionAsync` continuation 三态：`Trim()` 后等于 `ofdpipe-mini {ExpectedCliVersion}` → 显示版本；有输出但不匹配 → 软警告；失败/超时/空串 → 「版本未知」（G3 / L5 / M8）。
4. Flatten 维持「列表内消歧 + 磁盘同名覆盖/跳过」；重试不自动开跑（G4）。
5. `Program.Main` 命名 Mutex 单实例（H1）。
6. 运行期 drop guard（H2）。
7. 终态行「重新转换」入口，复用 `ClearResultFields`（H3）。
8. Kill 路径终结：3s 封顶后 `!HasExited` → `p.Dispose()`；drain await try/catch；killed 路径不读 report；`TryGetVersionAsync` 同样适用（I1）。
9. `killed` 标志跨线程可见（Interlocked/volatile）（I9）。
10. `OnFormClosing` `_closing` 重入守卫：等待期第二次关闭直接 `e.Cancel=true`（I4）。
11. 每次「开始」新建 CTS，本轮结束 dispose（I3）。
12. `OnJobUpdated` / 版本探测 continuation `if (_closing || IsDisposed) return` 自守卫（I2）。
13. 行右键菜单：打开 PDF / 打开所在文件夹（输出 PDF 规划路径，L3）/ **重新转换**（终态行）/ 复制错误 / 复制源路径（I5）；详情面板 `CurrentRow?.DataBoundItem`（J7 取代 I8）。
14. 「添加文件夹」0 命中 → 状态栏提示（I11）；预期版本命名常量 `ExpectedCliVersion`（I7）。

---

## 深度推理评审补记（2026-09-11）

本节记录 2026-09-11 深度推理评审（R4）对本文及实现细节的系统性补全。重点解决并发变量可见性、WinForms 底层异常模型、生命周期死锁、文件系统时间戳精度边界与 DTO 精度丢失。与 R1–R3 冲突时以本节为准；L1–L5 与正文漂移对齐见文末 R5。

### R4 裁决（J1–J10）

| # | 裁决 | 根本原因与风险 | 生效处与实现范式 |
|---|------|----------------|------------------|
| J1 | `killedFlag` 原语化与内存屏障（落实 I9） | C# 局部变量无法声明 `volatile`。在 Release 优化下，`while (!p.WaitForExit(200))` 中的 `if (killed)` 极易被 JIT 提升或缓存至寄存器，导致循环无法感知取消回调的赋值，3s 封顶退化为死等 | §进程启动契约；改用 `int killedFlag = 0`，取消回调中 `Interlocked.Exchange(ref killedFlag, 1)`，等待循环中 `Volatile.Read(ref killedFlag) == 1` |
| J2 | `p.Kill()` 的 `Win32Exception` 保护 | Windows 底层 `TerminateProcess` 遇到已退出或处于退出边缘的进程会返回 `ERROR_ACCESS_DENIED` 或 `ERROR_INVALID_HANDLE`，由 BCL 包装为 `Win32Exception`。仅捕获 `InvalidOperationException` 会导致异常在 `_cts.Cancel()` 触发时穿透崩溃 UI 线程 | §进程启动契约；`tryKill` 捕获 `catch (Exception ex) when (ex is InvalidOperationException \|\| ex is Win32Exception)` |
| J3 | `OnFormClosing` 异步自旋消除 | `Task.Yield()` 在 WinForms 消息泵中没有时间延迟，会在取消等待期间（最长 3s）以极高频率反复 post 消息，形成异步忙等待并将单核 CPU 打满 100% | §运行控制 FormClosing；将 `while (_session.IsRunning) await Task.Yield()` 改为 `await Task.Delay(50)`，优雅让出控制权且零 CPU 开销 |
| J4 | 关窗禁用态模态弹窗防护 | 用户确认关窗后 `this.Enabled = false`。若此时 `_session.RunAsync` 异常终止，`OnStartClick` 的 catch 块弹出 `MessageBox`，在已 Disabled 窗体上弹出模态框易导致焦点丢失与假死 | §线程模型 Start 处理器；异常捕获改为 `catch (Exception ex) when (!_closing)`，退出中静默抑制弹窗 |
| J5 | `OutputSnapshot` FAT32 时间戳补偿与文件锁 | FAT32/exFAT 时间戳精度仅 2 秒。覆盖写入并在 1 秒内取消时，时间戳未变会导致 `ShouldDeleteOutput` 误判为未修改而保留截断 PDF；此外刚 Kill 后删文件可能偶发文件锁竞争 | §数据模型、`OutputCleanup`；`OutputSnapshot` 增加 `long? FileLength`（双重校验大小与时间戳）；`File.Delete` 清理包裹 try/catch 并作微延迟重试 |
| J6 | `ReportItem` 标量数值可空化 | 损坏 OFD 输出的 JSON 缺失 `total_pages`、`elapsed_ms`、`warning_count`。若 DTO 声明为 `int`，DCJS 赋予默认值 0，导致网格把失败项的页数/耗时误显为 0 而非空白 | §数据模型 DTO；`ReportItem` 中的 `TotalPages`、`ElapsedMs`、`WarningCount` 均改为 `int?` |
| J7 | `DataGridView` 只读与按键防护 | 网格默认 `SelectionMode` 为 `RowHeaderSelect`，用户点击普通单元格时 `SelectedRows` 为空，直接访问 `SelectedRows[0]` 会抛越界异常；网格默认 `AllowUserToDeleteRows = true`，运行期按键盘 Delete 会篡改作业列表 | §主窗口布局、§详情面板；设置 `SelectionMode = FullRowSelect`、`ReadOnly = true`、`AllowUserToDeleteRows = false`；详情面板安全访问 `CurrentRow?.DataBoundItem` |
| J8 | Flatten 候选生成器无界迭代保证 | 伪代码候选集合 `{ stem, parent_stem, parent_stem_2 }` 若直接实现为固定数组，第 4 个同名同 parent 冲突将静默落空导致 `job.OutputPath` 未分配 | §输出路径策略；`candidates` 必须是基于 `yield return` 的无界生成器（`stem.pdf` → `{parent}_{stem}.pdf` → `{parent}_{stem}_{n}.pdf`） |
| J9 | `ClearResultFields` 批量更新事件风暴抑制 | 重置 8 个字段连续触发 8 次 `PropertyChanged`。重试 200 个任务会引发 1600+ 次事件与网格刷新，造成卡顿 | §作业状态机、`ConversionJob`；批量重置时包裹 `bindingList.RaiseListChangedEvents = false/true` + `ResetBindings()`，或单任务单次触发 `PropertyChanged("")` |
| J10 | 单实例 Mutex 防 GC 提前回收 | 局部变量 `using (var mutex = new Mutex(...))` 在 Release 编译下易被 JIT 判定后续无引用，在 `Application.Run` 期间提早被 GC Finalize 释放内核对象 | §启动序列、`Program.Main`；在 `Program` 中以类静态字段 `private static Mutex _appMutex;` 显式持有进程存活期 |

### 核心实现补丁规范

#### 1. 编号步骤 3–4b 线程安全实现（J1, J2）

```csharp
// 3. 在等待之前注册 Kill。使用 Interlocked 保证跨线程写入与读取的内存屏障
int killedFlag = 0; // 0: 假, 1: 真
Action tryKill = () =>
{
    try
    {
        if (p != null && !p.HasExited)
        {
            p.Kill();
            Interlocked.Exchange(ref killedFlag, 1);
        }
    }
    catch (Exception ex) when (ex is InvalidOperationException || ex is Win32Exception)
    {
        // 进程已退出或处于退出边缘导致句柄拒绝，忽略
    }
};

using (cancellationToken.Register(tryKill))
{
    // 4. 等待。Task.Run 内以 Volatile.Read 观察状态，防止 JIT 优化 hoist
    await Task.Run(() =>
    {
        while (!p.WaitForExit(200))
        {
            if (Volatile.Read(ref killedFlag) == 1)
            {
                p.WaitForExit(3000);
                break;
            }
        }
    });
}

var killed = Volatile.Read(ref killedFlag) == 1;

// 4b. Kill 路径终结
if (killed && !p.HasExited)
{
    try { p.Dispose(); } catch { }
}
```

#### 2. FormClosing 消息循环保护与退避（J3, J4）

```csharp
// MainForm.cs
async void OnFormClosing(object sender, FormClosingEventArgs e)
{
    if (_forceClose) return;
    if (_closing) { e.Cancel = true; return; }
    if (!_session.IsRunning) return;

    var r = MessageBox.Show(this,
        "正在转换。关闭将取消当前文件。若正在覆盖已有 PDF，原文件可能已损坏且无法恢复。确定退出？",
        "OfdPipe.Gui", MessageBoxButtons.YesNo);
    if (r != DialogResult.Yes) { e.Cancel = true; return; }

    e.Cancel = true;
    this.Enabled = false;
    _closing = true;
    _cts.Cancel();

    // J3：使用 Delay(50) 退避，防止 Task.Yield() 造成单核 CPU 100% 忙等待
    while (_session.IsRunning)
        await Task.Delay(50);

    _forceClose = true;
    Close();
}

// Start 处理器（J4 防护）
async void OnStartClick(object sender, EventArgs e)
{
    try
    {
        // 校验与运行
        await _session.RunAsync(jobs, options, progress, _cts.Token);
    }
    catch (Exception ex) when (!_closing) // 关窗期间抑制报错弹窗
    {
        MessageBox.Show(this, ex.Message, "OfdPipe.Gui");
    }
    finally
    {
        UpdateCommands();
    }
}
```

#### 3. OutputSnapshot 双重比对与文件锁重试（J5）

```csharp
public sealed class OutputSnapshot
{
    public bool Existed { get; set; }
    public DateTime? LastWriteTimeUtc { get; set; }
    public long? FileLength { get; set; }
}

public static class OutputCleanup
{
    public static bool ShouldDeleteOutput(
        OutputSnapshot before,
        bool existsAfter,
        DateTime? lastWriteTimeUtcAfter,
        long? lengthAfter)
    {
        if (!existsAfter) return false;
        if (!before.Existed) return true;
        // FAT32 2s 精度补偿：时间戳或文件大小任一改变均判定为产生脏输出
        return lastWriteTimeUtcAfter != before.LastWriteTimeUtc || lengthAfter != before.FileLength;
    }

    public static void TryDeleteFileWithRetry(string path)
    {
        for (int i = 0; i < 3; i++)
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
                break;
            }
            catch (IOException)
            {
                Thread.Sleep(50); // 避开刚刚 Kill 后的内核句柄撕裂延迟
            }
            catch { break; }
        }
    }
}
```

#### 4. DTO 数值可空定义（J6）

```csharp
[DataContract]
public sealed class ReportItem
{
    [DataMember(Name = "input", IsRequired = false)] public string Input { get; set; }
    [DataMember(Name = "output", IsRequired = false)] public string Output { get; set; }
    [DataMember(Name = "ok", IsRequired = false)] public bool Ok { get; set; }
    [DataMember(Name = "exit_class", IsRequired = false)] public string ExitClass { get; set; }
    [DataMember(Name = "total_pages", IsRequired = false)] public int? TotalPages { get; set; }
    [DataMember(Name = "elapsed_ms", IsRequired = false)] public int? ElapsedMs { get; set; }
    [DataMember(Name = "skipped_texts", IsRequired = false)] public int? SkippedTexts { get; set; }
    [DataMember(Name = "warning_count", IsRequired = false)] public int? WarningCount { get; set; }
    [DataMember(Name = "warnings", IsRequired = false)] public List<ReportWarning> Warnings { get; set; }
    [DataMember(Name = "fonts", IsRequired = false)] public List<ReportFont> Fonts { get; set; }
    [DataMember(Name = "error", IsRequired = false)] public string Error { get; set; }
}
```

#### 5. Flatten 无界候选生成器（J8）

```csharp
private static IEnumerable<string> EnumerateCandidates(string stem, string parent)
{
    yield return stem + ".pdf";
    yield return parent + "_" + stem + ".pdf";
    int n = 2;
    while (true)
    {
        yield return parent + "_" + stem + "_" + n + ".pdf";
        n++;
    }
}
```

### 追加实现约束清单（15–24）

15. `killedFlag` 采用 `int` + `Interlocked.Exchange` + `Volatile.Read` 原语，禁用裸局部 bool（J1）。
16. `tryKill` 同时捕获 `InvalidOperationException` 与 `Win32Exception`，杜绝 UI 线程崩溃（J2）。
17. `OnFormClosing` 等待循环采用 `await Task.Delay(50)`，彻底消除 100% CPU 异步自旋（J3）。
18. `OnStartClick` 异常处理过滤 `when (!_closing)`，防止关窗中途触发假死弹窗（J4）。
19. `OutputSnapshot` 记录 `FileLength`，结合时间戳双重判定；清理删除加微重试与异常吸收（J5）。
20. `ReportItem` 的 `TotalPages`、`ElapsedMs`、`WarningCount` 标量必须为 `int?`（J6）。
21. `DataGridView` 显式设置 `FullRowSelect`、`ReadOnly = true` 与 `AllowUserToDeleteRows = false`，通过 `CurrentRow` 访问详情（J7）。
22. Flatten 消歧候选流必须为基于 `yield return` 的无界生成器（J8）。
23. `ClearResultFields` 批量触发时挂起 `RaiseListChangedEvents` 或单次触发 `string.Empty`（J9）。
24. `Program.Main` 必须以类级静态字段 `private static Mutex _appMutex;` 持有单实例锁（J10）。

---

## grill-with-docs R5 评审补记（2026-09-11）

本节是对已锁设计（K1–K23 + R1–R4）的再 grill。**不重开**产品决策。用户已确认 L1–L5 全部按推荐采纳。冲突时以本节为准（L1–L5 与「正文漂移对齐」）；R4 仍约束 J1–J10。

与 `docs/adr/`、`docs/glossary.md` 同步。

### 总评

架构与切片仍然对：WinForms net48 x64 作业列表 + 进程监督器；一文件一进程、并发 1；`--report` JSON 为真相；两文件 xcopy。R1–R4 已经把取消 Kill、flatten 全路径、STA 绑定、FAT32 快照、DTO 可空、单实例 Mutex 钉死，**不能按「再开一轮产品讨论」来读本文**。

本轮要补的不是方向，而是两件实现会踩到的事：

1. **正文与后补记漂移**：实现若抄 §运行控制 的 `Task.Yield()`、API 区无 `FileLength` 的 `OutputSnapshot`、`ReportItem` 的 `int` 默认 0、详情 `SelectedRows[0]`，会直接违反已锁的 J3/J5/J6/J7。这些已在本轮改回正文，产品语义不变。
2. **五条仍会改变 V1 行为的缺口**（L1–L5）：取消按钮确认、跳过/失败行的 0 值、右键「打开所在文件夹」的路径、Runner 抛错留下假 `Running`、版本软警告的比较规则。

frontier 在 L1–L5 拍板后为空。未获明确「开始实现」指令前不写代码。

### 实证复核（本轮）

| 声明 | 复核结果 |
|------|----------|
| `-V` → stdout | `ofdpipe 0.1.0-beta.2`，exit 0 ✓（L5 比较串以此为准） |
| `--help` 与 V1 调用面 | 单文件 `<INPUT> [OUTPUT]`；`--quiet` / `--report` / `--skip-existing` 均在；V1 不暴露的 `--pages`/`--strict`/`--recursive` 等仍在 CLI 上，GUI 不传 ✓ |
| quiet 转换 cwd 副作用 | 仅规划的 PDF + `--report` 文件；无额外 sidecar 日志 ✓ |

### 正文漂移对齐（事实，已改正文）

R4 写「冲突时以本节为准」，但可复制的代码/API 片段留在更前的章节。本轮已把正文改成与 R4 一致：

| 漂移 | 正文现态 |
|------|----------|
| FormClosing `await Task.Yield()` vs J3 `Task.Delay(50)` | §运行控制抄码改为 `Delay(50)`；G2 表同步 |
| API `OutputSnapshot` 缺 `FileLength`；`ShouldDeleteOutput` 无 `lengthAfter` | API 与 K20 补上；与 J5 一致 |
| 数据模型 `ReportItem` 标量 `int` vs J6 `int?` | 数据模型改为 `int?` |
| I8 `SelectedRows[0]` vs J7 `CurrentRow` | 详情与约束清单 13 改为 `CurrentRow?.DataBoundItem`；I8 标注已被 J7 取代 |
| PR2「`_closing` 使 job 写入 no-op」vs I2 | PR2 改为 handler 自守卫 |
| 时序图 `OutputSnapshot` 未列 `FileLength` | 已补 |

### R5 裁决（L1–L5；用户 2026-09-11 全部按推荐采纳）

编号用 L，避免与 Key Decisions 的 K1–K23 撞号。

| # | 裁决 | 理由 | 生效处 |
|---|------|------|--------|
| L1 | 工具栏「取消」先弹确认框，文案与 FormClosing **同等点名覆盖损坏**，动词为「确定取消？」。否 → 不 `cts.Cancel()`。是 → `cts.Cancel()`。确认时**不**禁用整个窗体 | K20/K23 下取消正在覆盖的作业会删已改写 PDF 且不可恢复。关窗有确认、工具栏没有，是静默丢数据。始终确认比「仅当启动前 PDF 已存在才确认」简单，也不在 Cancel 路径再读磁盘 | §运行控制；ADR-0005；PR2 |
| L2 | 仅 `Succeeded` / `SucceededWithWarnings` 写入 `PageCount` / `ElapsedMs`。`Skipped` / `Failed` / `Cancelled` 保持 `null`（网格空白）。`WarningCount` 仍按 JSON（无则 0） | 网格规则是 null 显示空白、不显示 0。skipped JSON 显式 `total_pages: 0`；J6 的 `int?` 只覆盖「字段缺失」。跳过/失败「尚未转换」与「页数 0」不是一回事 | §作业状态机 标量列写入；ADR-0003；PR1/PR3 手测 |
| L3 | 右键「打开所在文件夹」= 规划的 **输出 PDF** 路径（与「打开 PDF」同一文件）。`explorer.exe /select,"{OutputPath}"`。文件可不存在（Windows 仍打开父目录）；父目录不存在 → MessageBox。不拆「打开源所在文件夹」 | 菜单与「打开 PDF」一组。V1 不增加第二项 | §详情面板 右键菜单；glossary |
| L4 | `ConvertAsync` **不得向外抛**（启动失败进 `StartException`，其它进 `ParseError`/stderr）。Session 每行 `try/finally`：离开时若仍 `Running` → `Failed` + 异常原文，然后**继续**后续 Pending。假 runner 单测：job 2 抛 → `Succeeded, Failed, Succeeded, Succeeded` | 行级 Win32 失败已是 Failed+继续。「重试失败」不收 `Running`，`Running` 行不能移除。`IsRunning=false` 后若行停在转换中，该行永久卡死 | §取消调度；`IOfdPipeRunner` / `ConversionSession` 注释；ADR-0002；PR1 |
| L5 | 版本对等：`stdout.Trim()` **区分大小写地等于** `ofdpipe {ExpectedCliVersion}`。相等 → 显示 Trim 文本；有输出但不匹配 → 软警告；失败/超时/空串 → 「版本未知」。不用 `Contains` | 与当前 CLI 输出逐字对齐；`Contains("0.1.0-beta.2")` 会误吃 `0.1.0-beta.20`。多一个字符或换版本都走软警告，不阻止启动 | §启动序列；ADR-0001；G3 |

### 本轮明确不重开

下列在 R5 中看过、不写入新 ADR（要么已锁，要么不够三条 ADR 门槛）：

- 技术栈、两文件 xcopy、一文件一进程、JSON 为真相、flatten 列表内消歧、K23 覆盖丢数据、无 AppData、无目录模式、无 `--strict`
- 开始时已有目标 PDF、未勾跳过 → **不加**第二次确认（G4/K23）
- `-V` 仍在 `Shown` 异步启动，Exists 检查不升级为 PE 校验
- 测试框架、Mutex 具体名字、图标/关于框：实现时按工程缺省，不升格为产品决策
- 「打开所在文件夹」不做成两个菜单项（已由 L3 否决 C）

### 实现约束清单（25–31）

25. 「取消」与 FormClosing 同等风险确认；否不 `Cancel`；确认时不 `this.Enabled=false`（L1）。
26. `PageCount`/`ElapsedMs` 仅成功两态从 JSON 写入；跳过/失败/取消保持 null（L2）。PR3 手测：跳过行页数、耗时为空白而非 `0` / `0 ms`。
27. 「打开所在文件夹」对 `OutputPath` 做 `/select`；父目录不存在才 MessageBox（L3）。
28. `ConvertAsync` 方法体内吞异常进 `FileConversionResult`；Session 每行 finally 禁止 `Status==Running` 离开；抛错不 `break` 整轮（L4）。
29. 版本比较：`string.Equals(stdout.Trim(), "ofdpipe-mini " + ExpectedCliVersion, StringComparison.Ordinal)`（L5 / M8）。
30. 抄码以 §运行控制 / §API / 本节为准，不要抄 R4 之前的 `Task.Yield()` / 无 `FileLength` 的 `ShouldDeleteOutput` / `SelectedRows[0]`。
31. PR1 增加：假 runner 抛异常 → 该行 Failed、后续继续；`ShouldDeleteOutput` 覆盖「仅大小变了」。

### 与 PR Plan

仍是 PR1 → PR2 → PR3，不增 PR。L4/L2 的单测进 PR1；L1 的取消确认进 PR2；L3/L5 与跳过行空白手测进 PR3。

---

## ofdpipe-mini 适配补记（2026-09-11）

本节描述 **迷你引擎被选中时** 的契约（M2–M5、M7、M10 仍有效）。启动探测、标准引擎、双份 CLI 分发见下一节「双引擎探测补记」（N1–N10）。**N 与 M 冲突时以 N 为准**（尤其 M1「只认 mini / 不调用 ofdpipe.exe」、M6「V1 不实现 ReportParser」、M8/M9 仅 mini 前缀与 zip）。

与 `docs/adr/0006-ofdpipe-mini-engine.md`、`docs/glossary.md` 同步。

### 为什么换

全量 `ofdpipe` ~22 MiB，带 `--report` / `--skip-existing` / `--quiet` / 目录模式。`ofdpipe-mini` ~1.9 MiB，用法只有：

```text
ofdpipe-mini <input.ofd> [output.pdf]
```

输出可缺省为同目录 `stem.pdf`。V1 GUI **仍然始终传绝对输出路径**（K19），不依赖缺省。mini 不接受任何 option：`--report` / `-q` / `--skip-existing` 均为 `error: unknown option`、exit 2。

### 本机实测（2026-09-11）

| 项 | 结果 |
|----|------|
| 文件 | `ofdpipe-mini.exe` 1 898 496 bytes；PE `0x8664` x64；subsystem 3 console |
| `-V` | stdout `ofdpipe-mini 0.1.0-beta.2`，exit 0，stderr 空 |
| `--help` / `-h` | `usage: ofdpipe-mini <input.ofd> [output.pdf]` |
| 无参数 / 三参数 | exit 2，`error: wrong number of arguments` |
| `sample.ofd` + 显式 out | exit 0；写出 PDF；stdout 空；stderr **162 行** / ~13 KiB `warning [MissingResource]: …`；分组 106+54+2（与全量 JSON 警告一致） |
| 省略 out | exit 0；写出同目录 `sample.pdf` |
| 缺输入 | exit 2；stderr `error: read …: 系统找不到指定的文件。 (os error 2)`；不写 PDF |
| 缺输出父目录 | exit 2；stderr `error: write …: 系统找不到指定的路径。 (os error 3)`（K19 仍要 GUI `CreateDirectory`） |
| 已存在 PDF、未跳过 | exit 0，原地覆盖 |
| `--report` / `-q` | exit 2，`unknown option` |

cwd 无额外副作用（只有规划的 PDF）。

### M1–M10 裁决

| # | 裁决 | 取代 |
|---|------|------|
| **M1** | V1 引擎 = 同目录 `ofdpipe-mini.exe`。缺失 → MessageBox + 退出。全量 `ofdpipe.exe` 可留在仓库，**不调用、不分发、不当启动条件** | K3、K15、K22 |
| **M2** | 转换参数 **仅** `"<in.ofd>" "<out.pdf>"`（均绝对路径）。禁止任何 `-` option。`-V` 探测参数仅为 `-V`；PSI flags 仍 `CreateNoWindow` + 重定向 | K5 |
| **M3** | 成败以 **exit code + stderr** 为真相。exit 0 + 至少一行 `warning [` → `SucceededWithWarnings`；exit 0 无 warning → `Succeeded`；exit ≠ 0 → `Failed`（stderr 原文）。`Killed` 仍最优先 | K6 JSON item |
| **M4** | 「跳过已存在 PDF」= Session 在 `ConvertAsync` **前** `File.Exists(OutputPath)`。命中 → `Skipped`，不启动进程。Runner **无** `skipExisting` 参数 | `--skip-existing` / `exit_class` |
| **M5** | 警告折叠：按行匹配 `warning [Kind]: message`（UTF-8，区分大小写）。聚合成 `WarningGroup(Kind, Message, Count)`。`Location` / `Hard` 不从 mini 可得则默认空/false。非 warning 行（含 `error:`）不计入 `WarningCount`，失败时整段 stderr 进 `ErrorText` | JSON `warnings[]` |
| **M6** | V1 **不**写 temp report，**不**实现 `ReportParser` / DCJS / Report DTO。Core 用 `WarningParser` 扫字符串 | K8、K9 |
| **M7** | `PageCount` 恒 `null`（mini 无页数）。`ElapsedMs` 由 Runner `Stopwatch` 在成功两态写入（L2）。`Fonts` 空；详情不显示字体区 | JSON `total_pages` / `fonts` |
| **M8** | 版本对等：`stdout.Trim()` Ordinal 等于 `ofdpipe-mini {ExpectedCliVersion}`。`ExpectedCliVersion` 仍为 `0.1.0-beta.2`。未知文案「ofdpipe-mini（版本未知）」 | L5 前缀 `ofdpipe ` |
| **M9** | zip：`OfdPipe.Gui.exe` + `.config` + `ofdpipe-mini.exe`。PostBuild 拷仓库根 `ofdpipe-mini.exe`（`Exists` 条件） | K22 |
| **M10** | 管道步骤 1–6 **更硬**：mini 不能 `--quiet`，`sample.ofd` 一次 162 行。Kill 路径仍不解析警告（映射规则 Killed 优先） | K12「只信 JSON」 |

### 警告行语法（实现必须按此）

```text
warning [MissingResource]: DrawParam ID 4 not found in resources
warning [MissingResource]: ColorSpace 5 referenced but not found, defaulting to RGB 8-bit
warning [MissingResource]: seal 1: ColorSpace 4 referenced but not found, defaulting to RGB 8-bit
```

- 前缀 `warning `（小写）+ `[` + kind + `]: ` + message 到行尾。
- `sample.ofd` 手测：162 行、三种 message、次数 106 / 54 / 2。网格「警告」= 162；详情三组。
- 失败 stderr 例：`error: read D:\…\no-such.ofd: 系统找不到指定的文件。 (os error 2)` —— 整段进说明，不折成 WarningGroup。

### 仍成立、不重开

作业列表、一文件一进程、x64 WinForms net48、Sidecar/Flatten（K11 全路径）、K19 建输出目录、K20/K23 覆盖与取消删 PDF、L1 取消确认、L4 无假 Running、STA/`Delay(50)`、单实例 Mutex、两文件 xcopy（只是第二文件改名）。

### 实现约束（32–40）（仅当选中 **Mini**）

32–38、40 见历史条目：迷你 argv 两路径、stderr 折叠、无字体/页数、版本前缀 `ofdpipe-mini`。
39. **已撤回**：标准引擎被选中时 **必须** 使用 `--quiet --report temp.json`。

### 与 PR Plan

仍 PR1 → PR2 → PR3。双引擎见下一节。

---

## 双引擎探测补记（2026-09-11）

本节锁定启动时的 CLI 选择。**与 mini 补记冲突时以本节为准。** 同一 `MainForm`，不按引擎做第二套窗体。与 `docs/adr/0007-dual-cli-engine.md` 同步。

### N1–N10

| # | 裁决 |
|---|------|
| **N1** | `Program.Main` 只在 `BaseDirectory` 探测：存在 `ofdpipe.exe` → `CliEngine.Standard`；否则存在 `ofdpipe-mini.exe` → `Mini`；都没有 → MessageBox「未找到 ofdpipe.exe 或 ofdpipe-mini.exe。请将其中至少一个与 OfdPipe.Gui.exe 放在同一目录后重新启动。」+ `Exit(1)`。两份都在 → **标准优先**。选定后冻结，运行中不换、不热插拔。 |
| **N2** | **一张主窗**。差异只有：状态栏产品名；页数列（标准有值 / 迷你空白）；字体区（标准显示 / 迷你隐藏）。工具栏、网格列、跳过复选框、Flatten 两边相同。 |
| **N3** | 标准调用：`ofdpipe --quiet --report <temp.json> "<in>" "<out>"`。迷你调用：`ofdpipe-mini "<in>" "<out>"`。两边都不传 `--skip-existing`。始终绝对路径。 |
| **N4** | 跳过统一为 Session `File.Exists` 预检查（M4 升格为双引擎）。标准也不靠 CLI `exit_class=skipped`（mapper 里仍可作防御）。 |
| **N5** | 映射：公共前缀（跳过 / Killed / 启动失败）之后，标准走 JSON `items[0]`，迷你走 exit + `warning [`。 |
| **N6** | 标准：`ReportParser` + DCJS + temp JSON（K8/K9 对标准恢复）。迷你：`WarningParser`，不写 report。Core **同时**包含两套解析器，运行时只走已选引擎。 |
| **N7** | `ElapsedMs` 两边 Stopwatch，仅成功两态。`PageCount`/`Fonts` 仅标准从 JSON 填。迷你 `WarningCount` 为折叠行数。 |
| **N8** | `-V` 打在**已选 exe** 上。比较 `"{ProductName} {ExpectedCliVersion}"`：`ofdpipe 0.1.0-beta.2` 或 `ofdpipe-mini 0.1.0-beta.2`。 |
| **N9** | zip = Gui.exe + `.config` + **至少一份** CLI。可带两份。PostBuild 对两个 exe 分别 `Exists` 拷贝。 |
| **N10** | 管道 1–6 共用。迷你 stderr 更大，更不能 WaitForExit 后再读。标准 Kill 路径不读 JSON；迷你 Kill 路径不折叠 warning。 |

### 不重开

不做成两个 Form、不从 PATH 搜、不在 UI 里让用户挑 exe、不运行中途切换、不并行两个引擎。

### 实现约束（41–48）

41. `OfdPipeLocator.TryDetect()` 是启动唯一入口。
42. `DetectedCli` 注入 MainForm / Session / Runner，禁止再扫盘。
43. `ProcessArgumentBuilder.Build(engine, ...)` 分支；单测两套 argv。
44. `JobStatusMapper.Map(result, engine)`。
45. 字体区 `Visible = (engine == Standard)`。
46. 缺失文案必须同时提到两个文件名。
47. 标准引擎单测仍要 JSON 夹具（success+warnings、error+null output）。
48. 手测：只放 mini、只放标准、两份都放（应为标准）、两份都没有（应退出）。

### 与 PR Plan

PR1 含 Locator + 两套解析/参数。PR2 启动 `TryDetect`。PR3 详情按引擎显隐字体；手测 `sample.ofd` 在标准引擎下页数 1 + 三字体，迷你下页数空白。
