using System;
using System.IO;
using System.Linq;
using OfdPipe.Core;
using Xunit;

namespace OfdPipe.Core.Tests
{
    public class ReportParserTests
    {
        private static string Fixture(string name) =>
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "fixtures", name);

        [Fact]
        public void ParsesSuccessWithWarnings()
        {
            Assert.True(ReportParser.TryParseFile(
                Fixture("report-success-warnings.json"), out var doc, out var err));

            Assert.NotNull(doc);
            Assert.Equal(1, doc.SchemaVersion);
            var item = doc.Items.Single();
            Assert.True(item.Ok);
            Assert.Equal(1, item.TotalPages);
            Assert.Equal(162, item.WarningCount);
            Assert.Equal(3, item.Warnings.Count);
            Assert.Equal(3, item.Fonts.Count);
        }

        [Fact]
        public void ParsesErrorWithNullOutput()
        {
            Assert.True(ReportParser.TryParseFile(
                Fixture("report-error.json"), out var doc, out var err));

            var item = doc.Items.Single();
            Assert.False(item.Ok);
            Assert.Null(item.Output);
            Assert.Equal("error", item.ExitClass);
            Assert.Contains("invalid Zip archive", item.Error);
        }

        [Fact]
        public void MissingReportFile_FailsWithError()
        {
            Assert.False(ReportParser.TryParseFile(
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "no-such.json"), out var doc, out var err));
            Assert.Null(doc);
            Assert.NotNull(err);
        }

        [Fact]
        public void MalformedJson_FailsWithError()
        {
            var tmp = Path.GetTempFileName();
            try
            {
                File.WriteAllText(tmp, "{ not json");
                Assert.False(ReportParser.TryParseFile(tmp, out var doc, out var err));
                Assert.Null(doc);
                Assert.NotNull(err);
            }
            finally
            {
                File.Delete(tmp);
            }
        }

        [Fact]
        public void SparseItem_NullWarnings_EmptyMerge()
        {
            // 省略 warnings/fonts 成员时 DCJS 给 null，FoldWarnings/ToFontRecords 必须空合并
            var json = "{\"items\":[{\"ok\":true,\"exit_class\":\"success\",\"total_pages\":2}]}";
            var tmp = Path.GetTempFileName();
            try
            {
                File.WriteAllText(tmp, json);
                Assert.True(ReportParser.TryParseFile(tmp, out var doc, out var err));
                var item = doc.Items.Single();
                Assert.Empty(ReportParser.FoldWarnings(item.Warnings));
                Assert.Empty(ReportParser.ToFontRecords(item.Fonts));
            }
            finally
            {
                File.Delete(tmp);
            }
        }

        [Fact]
        public void FoldWarnings_AggregatesHardAndLocation()
        {
            var warnings = new System.Collections.Generic.List<ReportWarning>
            {
                new ReportWarning { Kind = "A", Message = "m1", Hard = true },
                new ReportWarning { Kind = "A", Message = "m1" },
                new ReportWarning { Kind = "A", Message = "m2", Location = "page 1", Hard = true },
            };

            var groups = ReportParser.FoldWarnings(warnings);

            Assert.Equal(2, groups.Count);
            var g1 = groups.Single(g => g.Message == "m1");
            Assert.Equal(2, g1.Count);
            Assert.True(g1.Hard); // 任一条 hard=true 则 true
            Assert.Null(g1.Location); // 首次非空
            var g2 = groups.Single(g => g.Message == "m2");
            Assert.Equal(1, g2.Count);
            Assert.Equal("page 1", g2.Location);
            Assert.True(g2.Hard);
        }
    }
}
