using System;
using System.Linq;
using OfdPipe.Core;
using Xunit;

namespace OfdPipe.Core.Tests
{
    public class JobStatusMapperTests
    {
        private static FileConversionResult MiniResult(int exitCode, string stderr = "")
        {
            return new FileConversionResult { ExitCode = exitCode, StandardErrorText = stderr };
        }

        private static FileConversionResult StandardResult(Action<ReportDocument> setup = null)
        {
            var doc = new ReportDocument { Items = new System.Collections.Generic.List<ReportItem> { new ReportItem() } };
            setup?.Invoke(doc);
            return new FileConversionResult { ExitCode = 0, Report = doc };
        }

        [Theory]
        [InlineData("success", 0, JobStatus.Succeeded)]
        [InlineData("success", 5, JobStatus.SucceededWithWarnings)]
        [InlineData("skipped", 0, JobStatus.Skipped)]
        public void Standard_ViaExitClassAndWarnings(string exitClass, int warnings, JobStatus expected)
        {
            var result = StandardResult(doc =>
            {
                var item = doc.Items[0];
                item.Ok = true;
                item.ExitClass = exitClass;
                item.WarningCount = warnings;
            });
            Assert.Equal(expected, JobStatusMapper.Map(result, CliEngine.Standard));
        }

        [Fact]
        public void Standard_OkFalse_Failed()
        {
            var result = StandardResult(doc => { doc.Items[0].Ok = false; });
            Assert.Equal(JobStatus.Failed, JobStatusMapper.Map(result, CliEngine.Standard));
        }

        [Fact]
        public void Standard_MissingReport_Failed()
        {
            var result = new FileConversionResult { ExitCode = 0, Report = null };
            Assert.Equal(JobStatus.Failed, JobStatusMapper.Map(result, CliEngine.Standard));
        }

        [Fact]
        public void Mini_ExitZero_NoWarnings_Succeeded()
        {
            Assert.Equal(JobStatus.Succeeded, JobStatusMapper.Map(MiniResult(0), CliEngine.Mini));
        }

        [Fact]
        public void Mini_ExitZero_WithWarning_SucceededWithWarnings()
        {
            var result = MiniResult(0, "warning [MissingResource]: ColorSpace 5 referenced but not found, defaulting to RGB 8-bit\n");
            Assert.Equal(JobStatus.SucceededWithWarnings, JobStatusMapper.Map(result, CliEngine.Mini));
        }

        [Fact]
        public void Mini_NonZero_Failed()
        {
            Assert.Equal(JobStatus.Failed, JobStatusMapper.Map(MiniResult(2, "error: read x: 系统找不到指定的文件。 (os error 2)"), CliEngine.Mini));
        }

        [Fact]
        public void Killed_TakesPrecedenceOverReportAndExit()
        {
            // Killed 最优先（两种引擎）
            var standard = StandardResult(doc => doc.Items[0].Ok = true);
            standard.Killed = true;
            Assert.Equal(JobStatus.Cancelled, JobStatusMapper.Map(standard, CliEngine.Standard));

            var mini = MiniResult(0);
            mini.Killed = true;
            Assert.Equal(JobStatus.Cancelled, JobStatusMapper.Map(mini, CliEngine.Mini));
        }

        [Fact]
        public void StartException_Failed()
        {
            var result = new FileConversionResult { StartException = new InvalidOperationException("boom") };
            Assert.Equal(JobStatus.Failed, JobStatusMapper.Map(result, CliEngine.Mini));
        }

        [Fact]
        public void ExitCodeNull_Failed()
        {
            Assert.Equal(JobStatus.Failed, JobStatusMapper.Map(new FileConversionResult(), CliEngine.Mini));
        }

        [Fact]
        public void ToDisplayName_Chinese()
        {
            Assert.Equal("待处理", JobStatusMapper.ToDisplayName(JobStatus.Pending));
            Assert.Equal("转换中", JobStatusMapper.ToDisplayName(JobStatus.Running));
            Assert.Equal("成功", JobStatusMapper.ToDisplayName(JobStatus.Succeeded));
            Assert.Equal("成功(警告)", JobStatusMapper.ToDisplayName(JobStatus.SucceededWithWarnings));
            Assert.Equal("跳过", JobStatusMapper.ToDisplayName(JobStatus.Skipped));
            Assert.Equal("失败", JobStatusMapper.ToDisplayName(JobStatus.Failed));
            Assert.Equal("已取消", JobStatusMapper.ToDisplayName(JobStatus.Cancelled));
        }
    }
}
