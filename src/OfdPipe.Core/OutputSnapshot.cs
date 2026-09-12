using System;

namespace OfdPipe.Core
{
    /// <summary>
    /// 启动前对目标 .pdf 的采样。取消 Kill 后用于 ShouldDeleteOutput 判断
    /// （大小 + 时间戳双重比对以补偿 FAT32 2s 时间戳精度，J5）。
    /// </summary>
    public sealed class OutputSnapshot
    {
        public bool Existed { get; set; }
        public DateTime? LastWriteTimeUtc { get; set; }
        public long? FileLength { get; set; }
    }
}
