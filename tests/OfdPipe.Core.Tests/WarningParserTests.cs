using System;
using System.IO;
using System.Linq;
using OfdPipe.Core;
using Xunit;

namespace OfdPipe.Core.Tests
{
    public class WarningParserTests
    {
        [Fact]
        public void HandlesNullAndEmpty()
        {
            Assert.Empty(WarningParser.Parse(null));
            Assert.Empty(WarningParser.Parse(string.Empty));
            Assert.Empty(WarningParser.Parse("   "));
        }

        [Fact]
        public void FoldsByKindAndMessage_IgnoresNonWarning()
        {
            var path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "fixtures", "stderr-mixed.txt");
            var text = File.ReadAllText(path);

            var groups = WarningParser.Parse(text);

            Assert.Equal(3, groups.Count);
            // DrawParam ID 4 ... ×3
            var drawParam = groups.Single(g =>
                g.Kind == "MissingResource" && g.Message == "DrawParam ID 4 not found in resources");
            Assert.Equal(3, drawParam.Count);
            // ColorSpace 5 ... ×1
            var colorSpace = groups.Single(g =>
                g.Kind == "MissingResource" && g.Message == "ColorSpace 5 referenced but not found, defaulting to RGB 8-bit");
            Assert.Equal(1, colorSpace.Count);
            // seal 1 ... ×1（error: 行不计入）
            Assert.Single(groups, g => g.Message.StartsWith("seal 1:"));
        }

        [Fact]
        public void ContainsWarningLine_DetectsOnlyWarningPrefix()
        {
            Assert.True(WarningParser.ContainsWarningLine("warning [A]: x\n"));
            Assert.True(WarningParser.ContainsWarningLine("warning [MissingResource]: message"));
            Assert.False(WarningParser.ContainsWarningLine("error: read failed"));
            Assert.False(WarningParser.ContainsWarningLine("warning message without bracket"));
        }

        [Fact]
        public void CaseSensitivePrefix()
        {
            Assert.False(WarningParser.ContainsWarningLine("WARNING [A]: x"));
        }
    }
}
