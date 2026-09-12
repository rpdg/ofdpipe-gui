using System;
using System.IO;
using System.Threading;

namespace OfdPipe.Core
{
    /// <summary>
    /// 取消 Kill 后是否删除目标 PDF。任何 true 条件（新出现 / 时间戳变 / 大小变）都判定为产生脏输出并删除
    /// （K20；大小+时间戳双重校验补偿 FAT32 2s 时间戳精度，J5）。
    /// </summary>
    public static class OutputCleanup
    {
        /// <summary>启动前对目标路径采样。</summary>
        public static OutputSnapshot Snapshot(string outputPath)
        {
            var snapshot = new OutputSnapshot { Existed = false };
            try
            {
                var info = new FileInfo(outputPath);
                if (info.Exists)
                {
                    snapshot.Existed = true;
                    snapshot.LastWriteTimeUtc = info.LastWriteTimeUtc;
                    snapshot.FileLength = info.Length;
                }
            }
            catch (IOException) { /* 采样失败按不存在处理 */ }
            catch (UnauthorizedAccessException) { }
            return snapshot;
        }

        /// <summary>
        /// 是否删除进程后的目标文件（J5 双重比对，补偿 FAT32 2s 时间戳精度）。
        /// </summary>
        public static bool ShouldDeleteOutput(
            OutputSnapshot before,
            bool existsAfter,
            DateTime? lastWriteTimeUtcAfter,
            long? lengthAfter)
        {
            if (!existsAfter) return false;
            if (!before.Existed) return true;
            // FAT32 2s 精度补偿：时间戳或文件大小任一改变均判定为产生脏输出
            return lastWriteTimeUtcAfter != before.LastWriteTimeUtc ||
                   lengthAfter != before.FileLength;
        }

        /// <summary>删除文件带微重试（避开 Kill 后的内核句柄撕裂延迟）与异常吸收。</summary>
        public static void TryDeleteFileWithRetry(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            for (int i = 0; i < 3; i++)
            {
                try
                {
                    if (File.Exists(path)) File.Delete(path);
                    return;
                }
                catch (IOException)
                {
                    if (i < 2) Thread.Sleep(50);
                }
                catch { return; }
            }
        }
    }
}
