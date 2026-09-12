using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace OfdPipe.Core
{
    /// <summary>
    /// 串行执行 Pending 作业，并发=1。SkipExisting 在启动进程前检查磁盘，不调 CLI。
    /// 调用方须在 UI 线程 await（禁止 ConfigureAwait(false) / Task.Run 包裹，以免 BindingList 跨线程）。
    /// </summary>
    public sealed class ConversionSession
    {
        private readonly IOfdPipeRunner _runner;
        private int _inProgress;

        public ConversionSession(IOfdPipeRunner runner)
        {
            _runner = runner ?? throw new ArgumentNullException(nameof(runner));
        }

        public bool IsRunning => Volatile.Read(ref _inProgress) != 0;

        /// <summary>只处理开始时快照的 Pending 作业。progress 须在 UI 线程构造。</summary>
        public async Task RunAsync(
            IList<ConversionJob> jobs,
            ConversionOptions options,
            IProgress<ConversionJob> progress,
            CancellationToken cancellationToken)
        {
            if (jobs == null || options == null) return;

            if (Interlocked.Exchange(ref _inProgress, 1) == 1) return;

            try
            {
                var pending = jobs.Where(j => j.Status == JobStatus.Pending).ToList();

                foreach (var job in pending)
                {
                    if (cancellationToken.IsCancellationRequested) break;
                    if (job.Status != JobStatus.Pending) continue;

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
                            job.Message = JobStatusMapper.ToDisplayName(JobStatus.Cancelled);
                            progress?.Report(job);
                            break;
                        }

                        ApplyResult(job, result, options.Engine);
                        progress?.Report(job);
                    }
                    catch (Exception ex)
                    {
                        job.Status = JobStatus.Failed;
                        job.Message = ex.Message;
                        job.ErrorText = ex.ToString();
                        progress?.Report(job);
                    }
                }
            }
            finally
            {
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

        /// <summary>把 runner 结果写入作业状态、标量和说明列。</summary>
        private static void ApplyResult(ConversionJob job, FileConversionResult result, CliEngine engine)
        {
            var status = JobStatusMapper.Map(result, engine);
            job.Status = status;
            job.ProcessExitCode = result.ExitCode;

            bool success = status == JobStatus.Succeeded || status == JobStatus.SucceededWithWarnings;

            job.ElapsedMs = success ? (int?)result.ElapsedMs : null;

            if (!success)
            {
                // 失败：ErrorText = 完整错误；说明 = 第一行
                string errorText = PickErrorText(result, engine);
                job.ErrorText = errorText;
                job.Message = FirstNonEmptyLine(errorText);
                job.WarningCount = 0;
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
            job.PageCount = null;
            job.Fonts = new List<FontRecord>();
            job.WarningGroups = WarningParser.Parse(result.StandardErrorText);
            job.WarningCount = job.WarningGroups.Sum(g => g.Count);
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
