using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OfdPipe.Core
{
    /// <summary>
    /// Sidecar / Flatten 输出路径规划（K11、K19）。
    /// Flatten：整个列表内输出唯一（OrdinalIgnoreCase）；used 只存 GetFullPath 完整路径；
    /// 先以非 Pending 行的已有 OutputPath 作种子，再按列表顺序给 Pending 行分配。
    /// 消歧只看列表内规划名，不扫描磁盘。
    /// </summary>
    public static class OutputPathResolver
    {
        /// <summary>为指定作业列表调用（Sidecar 与 Flatten 均可用；Sidecar 重算结果不变）。</summary>
        public static void Apply(IList<ConversionJob> jobs, ConversionOptions options)
        {
            if (jobs == null || options == null) return;

            if (options.OutputMode == OutputMode.Sidecar)
            {
                foreach (var job in jobs.Where(j => j.Status == JobStatus.Pending))
                {
                    if (string.IsNullOrEmpty(job.SourcePath)) continue;
                    job.OutputPath = BuildSidecar(job.SourcePath);
                }
                return;
            }

            // Flatten
            var outDir = Path.GetFullPath(options.FlattenDirectory); // 调用方已保证非空
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // 种子：非 Pending 行的已有输出（不得改写这些行）
            foreach (var job in jobs.Where(j => j.Status != JobStatus.Pending))
            {
                if (string.IsNullOrEmpty(job.OutputPath)) continue;
                used.Add(Path.GetFullPath(job.OutputPath));
            }

            // 仅给 Pending 分配。列表顺序 = 添加顺序。
            foreach (var job in jobs.Where(j => j.Status == JobStatus.Pending))
            {
                if (string.IsNullOrEmpty(job.SourcePath)) continue;

                var stem = Path.GetFileNameWithoutExtension(job.SourcePath);
                if (string.IsNullOrEmpty(stem)) stem = "document";

                var parentRaw = Path.GetFileName(Path.GetDirectoryName(Path.GetFullPath(job.SourcePath)));
                var parent = parentRaw == null ? string.Empty : parentRaw;
                parent = ReplaceInvalidFileNameChars(parent, '_');
                if (string.IsNullOrEmpty(parent)) parent = "root";

                foreach (var candidate in EnumerateCandidates(stem, parent))
                {
                    var full = Path.GetFullPath(Path.Combine(outDir, candidate));
                    if (used.Contains(full)) continue;
                    used.Add(full);
                    job.OutputPath = full;
                    break;
                }
            }
        }

        /// <summary>Sidecar：foo.ofd → 同目录 foo.pdf。</summary>
        public static string BuildSidecar(string sourceFullPath)
        {
            var dir = Path.GetDirectoryName(sourceFullPath);
            var stem = Path.GetFileNameWithoutExtension(sourceFullPath);
            return Path.Combine(dir ?? string.Empty, stem + ".pdf");
        }

        /// <summary>无界候选流：foo.pdf → parent_foo.pdf → parent_foo_2.pdf → …（J8 yield）。</summary>
        internal static IEnumerable<string> EnumerateCandidates(string stem, string parent)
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

        private static string ReplaceInvalidFileNameChars(string s, char replacement)
        {
            var chars = s.ToCharArray();
            var invalid = Path.GetInvalidFileNameChars();
            for (int i = 0; i < chars.Length; i++)
            {
                if (Array.IndexOf(invalid, chars[i]) >= 0) chars[i] = replacement;
            }
            return new string(chars);
        }
    }
}
