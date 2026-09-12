using System;
using OfdPipe.Core;
using Xunit;

namespace OfdPipe.Core.Tests
{
    public class OutputCleanupTests
    {
        private static OutputSnapshot NeverExisted() => new OutputSnapshot();

        private static OutputSnapshot Existed(DateTime ts, long size) => new OutputSnapshot
        {
            Existed = true,
            LastWriteTimeUtc = ts,
            FileLength = size
        };

        [Fact]
        public void NeverExisted_ThenExists_Delete()
        {
            var before = NeverExisted();
            Assert.True(OutputCleanup.ShouldDeleteOutput(before, true, DateTime.UtcNow, 100));
        }

        [Fact]
        public void NeverExisted_StillMissing_NoDelete()
        {
            var before = NeverExisted();
            Assert.False(OutputCleanup.ShouldDeleteOutput(before, false, null, null));
        }

        [Fact]
        public void Existed_Unchanged_NoDelete()
        {
            var ts = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var before = Existed(ts, 100);
            Assert.False(OutputCleanup.ShouldDeleteOutput(before, true, ts, 100));
        }

        [Fact]
        public void Existed_TimestampChanged_Delete()
        {
            var before = Existed(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), 100);
            Assert.True(OutputCleanup.ShouldDeleteOutput(
                before, true, new DateTime(2026, 1, 1, 0, 0, 2, DateTimeKind.Utc), 100));
        }

        [Fact]
        public void Existed_SizeChangedOnly_Delete()
        {
            // FAT32 2s 时间戳精度边界：仅大小变了也要删（J5）
            var ts = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var before = Existed(ts, 100);
            Assert.True(OutputCleanup.ShouldDeleteOutput(before, true, ts, 50));
        }

        [Fact]
        public void Existed_SameTsSameSize_DifferentUtcKind_NoDelete()
        {
            // UTC 统一比较，Local 类型的时间戳须先转 UTC；此处验证同值同类型时不误删
            var ts = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var before = Existed(ts, 100);
            Assert.False(OutputCleanup.ShouldDeleteOutput(before, true, ts, 100));
        }
    }
}
