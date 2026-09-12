using System;

namespace OfdPipe.Core
{
    /// <summary>
    /// 状态映射（K6、M3、N5）。公共前缀 + 按引擎分支。
    /// 刻意不把「ct.IsCancellationRequested」单独放进成功分支 —— ct 只经 Register(TryKill)
    /// 在等待期间起作用；进程先退出、用户后取消 → Killed=false → 仍按 exit + stderr。
    /// </summary>
    public static class JobStatusMapper
    {
        public static JobStatus Map(FileConversionResult result, CliEngine engine)
        {
            // 公共前缀
            if (result == null) return JobStatus.Failed;
            if (result.Killed) return JobStatus.Cancelled;
            if (result.StartException != null) return JobStatus.Failed;
            if (result.ExitCode == null) return JobStatus.Failed;

            switch (engine)
            {
                case CliEngine.Standard:
                    return MapStandard(result);
                case CliEngine.Mini:
                    return MapMini(result);
                default:
                    return JobStatus.Failed;
            }
        }

        private static JobStatus MapStandard(FileConversionResult result)
        {
            var report = result.Report;
            if (report == null || report.Items == null || report.Items.Count == 0)
                return JobStatus.Failed; // 报告无 items

            var item = report.Items[0];
            if (string.Equals(item.ExitClass, "skipped", StringComparison.OrdinalIgnoreCase))
                return JobStatus.Skipped; // 理论上 GUI 预检查已挡住；防御

            if (item.Ok && (item.WarningCount ?? 0) > 0)
                return JobStatus.SucceededWithWarnings;
            if (item.Ok)
                return JobStatus.Succeeded;
            return JobStatus.Failed;
        }

        private static JobStatus MapMini(FileConversionResult result)
        {
            if (result.ExitCode == 0)
            {
                if (WarningParser.ContainsWarningLine(result.StandardErrorText))
                    return JobStatus.SucceededWithWarnings;
                return JobStatus.Succeeded;
            }
            return JobStatus.Failed;
        }

        /// <summary>中文网格文案（不改枚举名）。</summary>
        public static string ToDisplayName(JobStatus status)
        {
            switch (status)
            {
                case JobStatus.Pending: return "待处理";
                case JobStatus.Running: return "转换中";
                case JobStatus.Succeeded: return "成功";
                case JobStatus.SucceededWithWarnings: return "成功(警告)";
                case JobStatus.Skipped: return "跳过";
                case JobStatus.Failed: return "失败";
                case JobStatus.Cancelled: return "已取消";
                default: return status.ToString();
            }
        }
    }
}
