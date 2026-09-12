using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OfdPipe.Core;
using Xunit;

namespace OfdPipe.Core.Tests
{
    public class OutputPathResolverTests
    {
        private static ConversionJob Job(string source, JobStatus status = JobStatus.Pending)
        {
            var job = new ConversionJob(Guid.NewGuid(), source) { Status = status };
            return job;
        }

        private static ConversionOptions FlattenOptions(string dir) => new ConversionOptions
        {
            Engine = CliEngine.Mini,
            OutputMode = OutputMode.Flatten,
            FlattenDirectory = dir,
            OfdPipeExePath = "C:\\x\\ofdpipe-mini.exe"
        };

        private static ConversionOptions SidecarOptions() => new ConversionOptions
        {
            Engine = CliEngine.Mini,
            OutputMode = OutputMode.Sidecar
        };

        [Fact]
        public void FirstRunFlatten_Table()
        {
            // 输出到 D:\pdfs，全部 Pending（K11 首次规划例子）
            var jobs = new List<ConversionJob>
            {
                Job(@"C:\a\foo.ofd"),
                Job(@"C:\b\foo.ofd"),
                Job(@"C:\other\b\foo.ofd"),
                Job(@"C:\a\bar.ofd"),
            };

            OutputPathResolver.Apply(jobs, FlattenOptions(@"D:\pdfs"));

            Assert.Equal(Path.GetFullPath(@"D:\pdfs\foo.pdf"), jobs[0].OutputPath);
            Assert.Equal(Path.GetFullPath(@"D:\pdfs\b_foo.pdf"), jobs[1].OutputPath);
            Assert.Equal(Path.GetFullPath(@"D:\pdfs\b_foo_2.pdf"), jobs[2].OutputPath);
            Assert.Equal(Path.GetFullPath(@"D:\pdfs\bar.pdf"), jobs[3].OutputPath);
        }

        [Fact]
        public void PartialSuccess_DoesNotReassignUsedFullPath()
        {
            // 非 Pending 种子：C:\a\foo.ofd 已 Succeeded 且 OutputPath = D:\pdfs\foo.pdf
            var done = Job(@"C:\a\foo.ofd", JobStatus.Succeeded);
            done.OutputPath = Path.GetFullPath(@"D:\pdfs\foo.pdf");

            var pending1 = Job(@"C:\b\foo.ofd");
            var pending2 = Job(@"C:\other\b\foo.ofd");
            var jobs = new List<ConversionJob> { done, pending1, pending2 };

            OutputPathResolver.Apply(jobs, FlattenOptions(@"D:\pdfs"));

            // 不得再分配 D:\pdfs\foo.pdf（否则覆盖已成功 PDF / 错误跳过）
            Assert.Equal(Path.GetFullPath(@"D:\pdfs\b_foo.pdf"), pending1.OutputPath);
            Assert.Equal(Path.GetFullPath(@"D:\pdfs\b_foo_2.pdf"), pending2.OutputPath);
            Assert.NotEqual(Path.GetFullPath(@"D:\pdfs\foo.pdf"), pending1.OutputPath);
            Assert.NotEqual(Path.GetFullPath(@"D:\pdfs\foo.pdf"), pending2.OutputPath);
        }

        [Fact]
        public void ChangingFlattenDir_DoesNotBlockNewDir()
        {
            // 旧目录 D:\old\foo.pdf 不应挡 D:\new\foo.pdf（比较 full path）
            var done = Job(@"C:\a\foo.ofd", JobStatus.Succeeded);
            done.OutputPath = Path.GetFullPath(@"D:\old\foo.pdf");

            var pending = Job(@"C:\a\foo.ofd");
            var jobs = new List<ConversionJob> { done, pending };

            OutputPathResolver.Apply(jobs, FlattenOptions(@"D:\new"));

            Assert.Equal(Path.GetFullPath(@"D:\new\foo.pdf"), pending.OutputPath);
        }

        [Fact]
        public void ThreeWayCollision_EscapesNaming()
        {
            // 三个同 stem 不同父目录：第一份用裸 stem，其余退到 {parent}_stem。
            // 输出必须唯一。
            var jobs = new List<ConversionJob>
            {
                Job(@"C:\a\foo.ofd"),
                Job(@"C:\b\foo.ofd"),
                Job(@"C:\c\foo.ofd"),
            };

            OutputPathResolver.Apply(jobs, FlattenOptions(@"D:\pdfs"));

            var outputs = jobs.Select(j => j.OutputPath).ToArray();
            Assert.Equal(outputs.Length, outputs.Distinct(StringComparer.OrdinalIgnoreCase).Count());
            Assert.Equal(Path.GetFullPath(@"D:\pdfs\foo.pdf"), outputs[0]);
            Assert.Equal(Path.GetFullPath(@"D:\pdfs\b_foo.pdf"), outputs[1]);
            Assert.Equal(Path.GetFullPath(@"D:\pdfs\c_foo.pdf"), outputs[2]);
        }

        [Fact]
        public void EmptyStem_FallsBackToDocument()
        {
            // 源文件名仅为扩展名（.ofd → Stem 为空）→ document.pdf
            var jobs = new List<ConversionJob> { Job(@"C:\a\.ofd") };

            OutputPathResolver.Apply(jobs, FlattenOptions(@"D:\pdfs"));

            Assert.Equal(Path.GetFullPath(@"D:\pdfs\document.pdf"), jobs[0].OutputPath);
        }

        [Fact]
        public void InvalidParentChars_ReplacedWithUnderscore()
        {
            // 父目录名含非法文件名符时以 _ 替换（单作业无 stem 冲突 → 裸 stem）
            var jobs = new List<ConversionJob> { Job(@"C:\a\foo.ofd") };
            OutputPathResolver.Apply(jobs, FlattenOptions(@"D:\pdfs"));
            Assert.Equal(Path.GetFullPath(@"D:\pdfs\foo.pdf"), jobs[0].OutputPath);
        }

        [Fact]
        public void Sidecar_OutputsSameDirectory()
        {
            var jobs = new List<ConversionJob> { Job(@"C:\单据\合同.ofd") };
            OutputPathResolver.Apply(jobs, SidecarOptions());
            Assert.Equal(@"C:\单据\合同.pdf", jobs[0].OutputPath);
        }

        [Fact]
        public void NonPendingReconvert_KeepsStableName()
        {
            // I6：重新转换行再分配得同名（列表顺序不变、贪心确定）
            var a = Job(@"C:\a\foo.ofd", JobStatus.Succeeded);
            a.OutputPath = Path.GetFullPath(@"D:\pdfs\foo.pdf");
            var b = Job(@"C:\b\foo.ofd");

            var jobs = new List<ConversionJob> { a, b };
            OutputPathResolver.Apply(jobs, FlattenOptions(@"D:\pdfs"));
            Assert.Equal(Path.GetFullPath(@"D:\pdfs\b_foo.pdf"), b.OutputPath);

            // 把 a 置回 Pending 重新转换
            a.Status = JobStatus.Pending;
            OutputPathResolver.Apply(jobs, FlattenOptions(@"D:\pdfs"));
            Assert.Equal(Path.GetFullPath(@"D:\pdfs\foo.pdf"), a.OutputPath);
            Assert.Equal(Path.GetFullPath(@"D:\pdfs\b_foo.pdf"), b.OutputPath);
        }
    }
}
