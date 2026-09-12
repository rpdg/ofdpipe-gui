using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace OfdPipe.Core
{
    /// <summary>
    /// 串行执行器（K4、M4、N4、L4），并发=1。
    /// 只处理 Status==Pending 的作业；SkipExisting 在启动进程前预检查（不调 CLI）。
    /// 禁止 ConfigureAwait(false) / 禁止被 Task.Run 包一层 —— 调用方须在 UI 线程 await。
    /// ConvertAsync 不得向外抛；每行离开时不得仍为 Running（L4）。
    /// </summary>
    public sealed class ConversionSession
    {
        private readonly IOfdPipeRunner _runner;
        private int _inProgress; // G1：防重入（Interlocked）

        public ConversionSession(IOfdPipeRunner runner)
        {
            _runner = runner ?? throw new ArgumentNullException(nameof(runner));
        }

        public bool IsRunning => Volatile.Read(ref _inProgress) != 0;

        /// <summary>
        /// 串行处理 Pending 作业。progress 在 UI 线程构造；此处禁止 ConfigureAwait(false)。
        /// 只处理开始时快照的 Pending 作业。
        /// </summary>
        public async Task RunAsync(
            IList<ConversionJob> jobs,
            ConversionOptions options,
            IProgress<ConversionJob> progress,
            CancellationToken cancellationToken)
        {
            if (jobs == null || options == null) return;

            // G1：防重入 —— 若已有一个 Session 在跑，直接返回，不启动第二个。
            if (Interlocked.Exchange(ref _inProgress, 1) == 1) return;

            try
            {
                var pending = jobs.Where(j => j.Status == JobStatus.Pending).ToList();

                foreach (var job in pending)
                {
                    // 取消：ConvertAsync 之前 ct 已取消 → break（本行及后续保持 Pending）
                    if (cancellationToken.IsCancellationRequested) break;
                    if (job.Status != JobStatus.Pending) continue; // 防御

                    // SkipExisting 预检查（M4/N4）：命中 → Skipped，不启动进程
                    if (options.SkipExisting && File.Exists(job.OutputPath))
                    {
                        job.ClearResultFields();
                        job.Status = JobStatus.Skipped;
                        job.Message = "输出已存在，已跳过";
                        progress?.Report(job);
                        continue;
                    }

                    job.ClearResultFields();
                    job.Status = JobStatus.Running;
                    progress?.Report(job);

                    try
                    {
                        var result = await _runner.ConvertAsync(
                            options.OfdPipeExePath,
                            job.SourcePath,
                            job.OutputPath,
                            options.Engine,
                            cancellationToken);

                        if (result.Killed)
                        {
                            job.Status = JobStatus.Cancelled;
                            progress?.Report(job);
                            break; // 取消终止本轮；后续保持 Pending
                        }

                        ApplyResult(job, result, options.Engine);
                        progress?.Report(job);
                    }
                    catch (Exception ex)
                    {
                        // L4：ConvertAsync 原则上不抛；仍防御——标 Failed 后继续后续 Pending
                        job.Status = JobStatus.Failed;
                        job.Message = ex.Message;
                        job.ErrorText = ex.ToString();
                        progress?.Report(job);
                    }
                }
            }
            finally
            {
                // L4：离开时不得留有 Status==Running 的行（防御：外层异常后兜底）
                if (jobs.Any(j => j.Status == JobStatus.Running))
                {
                    foreach (var j in jobs.Where(j => j.Status == JobStatus.Running))
                    {
                        j.Status = JobStatus.Failed;
                        j.Message = "转换进程异常终止";
                    }
                }
                Volatile.Write(ref _inProgress, 0);
            }
        }

        /// <summary>把 FileConversionResult 映射为状态 + 标量列（L2/N7）+ 说明。</summary>
        private static void ApplyResult(ConversionJob job, FileConversionResult result, CliEngine engine)
        {
            var status = JobStatusMapper.Map(result, engine);
            job.Status = status;
            job.ProcessExitCode = result.ExitCode;

            bool success = status == JobStatus.Succeeded || status == JobStatus.SucceededWithWarnings;

            // 标量列写入（L2/N7）：ElapsedMs 两边 Stopwatch，仅成功两态。
            job.ElapsedMs = success ? (int?)result.ElapsedMs : null;

            if (!success)
            {
                // 失败：ErrorText = 完整错误；说明 = 第一行
                string errorText = PickErrorText(result, engine);
                job.ErrorText = errorText;
                job.Message = FirstNonEmptyLine(errorText);
                job.WarningCount = 0; // 跳过/失败/取消标量列：警告 0、字体空
                job.PageCount = null;
                job.Fonts = new List<FontRecord>();
                return;
            }

            switch (engine)
            {
                case CliEngine.Standard:
                    ApplyStandardSuccess(job, result);
                    break;
                case CliEngine.Mini:
                    ApplyMiniSuccess(job, result);
                    break;
            }

            if (status == JobStatus.SucceededWithWarnings)
            {
                job.Message = formatWarningSummary(job.WarningGroups);
            }
        }

        private static void ApplyStandardSuccess(ConversionJob job, FileConversionResult result)
        {
            var item = result.Report?.Items?.FirstOrDefault();
            if (item == null)
            {
                // 理论上 precheck 已挡 skipped；防御性视为成功但无数据
                job.PageCount = null;
                job.WarningCount = 0;
                job.Fonts = new List<FontRecord>();
                return;
            }

            job.PageCount = item.TotalPages;
            job.ExitClass = item.ExitClass;
            job.WarningCount = item.WarningCount ?? 0;
            job.WarningGroups = ReportParser.FoldWarnings(item.Warnings);
            job.Fonts = ReportParser.ToFontRecords(item.Fonts);
        }

        private static void ApplyMiniSuccess(ConversionJob job, FileConversionResult result)
        {
            job.PageCount = null;                       // 迷你无页数
            job.Fonts = new List<FontRecord>();         // 迷你无字体
            job.WarningGroups = WarningParser.Parse(result.StandardErrorText);
            job.WarningCount = job.WarningGroups.Sum(g => g.Count); // 折叠行数
        }

        private static string PickErrorText(FileConversionResult result, CliEngine engine)
        {
            if (result.StartException != null) return result.StartException.ToString();
            if (engine == CliEngine.Standard && result.Report?.Items?.Count > 0)
            {
                var error = result.Report.Items[0].Error;
                if (!string.IsNullOrEmpty(error)) return error;
            }
            if (!string.IsNullOrEmpty(result.ParseError)) return result.ParseError;
            if (!string.IsNullOrEmpty(result.StandardErrorText)) return result.StandardErrorText;
            return result.StandardOutputText ?? "转换失败";
        }

        /// <summary>成功(警告)说明列：kind×count 以分号拼接（按 kind 聚合）。</summary>
        private static string formatWarningSummary(IList<WarningGroup> groups)
        {
            if (groups == null || groups.Count == 0) return string.Empty;
            var byKind = groups
                .GroupBy(g => g.Kind ?? string.Empty)
                .Select(g2 => g2.Key + "×" + g2.Sum(x => x.Count));
            return string.Join("; ", byKind);
        }

        private static string FirstNonEmptyLine(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            var idx = text.IndexOf('\n');
            if (idx < 0) return text;
            return text.Substring(0, idx).TrimEnd('\r');
        }
    }
}
