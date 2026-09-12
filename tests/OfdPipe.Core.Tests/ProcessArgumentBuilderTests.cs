using OfdPipe.Core;
using Xunit;

namespace OfdPipe.Core.Tests
{
    public class ProcessArgumentBuilderTests
    {
        [Fact]
        public void Mini_OnlyTwoPaths_NoOptions()
        {
            var args = ProcessArgumentBuilder.BuildConversion(
                CliEngine.Mini, null, @"D:\单据\合同.ofd", @"D:\单据\合同.pdf");

            Assert.Equal("\"D:\\单据\\合同.ofd\" \"D:\\单据\\合同.pdf\"", args);
            Assert.DoesNotContain("--", args);
            Assert.DoesNotContain("-", args.Substring(0, args.IndexOf(' ')));
        }

        [Fact]
        public void Standard_QuietReportThenPaths()
        {
            var args = ProcessArgumentBuilder.BuildConversion(
                CliEngine.Standard,
                @"C:\Users\foo\AppData\Local\Temp\OfdPipeGui\report-9f3c.json",
                @"D:\单据\合同.ofd",
                @"D:\单据\合同.pdf");

            Assert.Contains("--quiet --report", args);
            Assert.Contains("report-9f3c.json", args);
            Assert.Contains("\"D:\\单据\\合同.ofd\"", args);
            Assert.Contains("\"D:\\单据\\合同.pdf\"", args);
            Assert.DoesNotContain("--skip-existing", args);
        }

        [Fact]
        public void PathWithSpaces_IsQuoted()
        {
            var args = ProcessArgumentBuilder.BuildConversion(
                CliEngine.Mini, null, @"D:\my docs\a ofd.ofd", @"D:\my docs\out.pdf");

            Assert.Equal("\"D:\\my docs\\a ofd.ofd\" \"D:\\my docs\\out.pdf\"", args);
        }

        [Fact]
        public void QuotedParam_EscapesEmbeddedQuote()
        {
            // 防御：真实路径不含 "（V1 前提），这里验证转义规则
            var raw = @"D:\we""ird\f.ofd";
            var quoted = ProcessArgumentBuilder.Quote(raw);
            Assert.Equal("\"D:\\we\"\"ird\\f.ofd\"", quoted);
        }

        [Fact]
        public void SimplePath_AlwaysQuoted()
        {
            // 恒引号包裹（对 argv 解析恒安全；flags 不走 Quote 保持裸参）
            Assert.Equal(@"""C:\plain\a.ofd""", ProcessArgumentBuilder.Quote(@"C:\plain\a.ofd"));
        }

        [Fact]
        public void VersionArg_IsDashVForBothEngines()
        {
            Assert.Equal("-V", ProcessArgumentBuilder.BuildVersion());
        }
    }
}
