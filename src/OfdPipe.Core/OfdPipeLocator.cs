using System;
using System.IO;

namespace OfdPipe.Core
{
    /// <summary>
    /// 启动探测（N1）：仅 BaseDirectory。ofdpipe.exe → Standard；否则 ofdpipe-mini.exe → Mini；
    /// 再否则 ofdpipe-trial.exe → Mini（兜底，试用版契约同 mini）；都没有 → null。
    /// 多份并存时按此序优先（标准 &gt; 迷你 &gt; 试用）。运行期不换引擎。
    /// </summary>
    public static class OfdPipeLocator
    {
        public const string StandardExeName = "ofdpipe.exe";
        public const string MiniExeName = "ofdpipe-mini.exe";
        public const string TrialExeName = "ofdpipe-trial.exe";

        /// <summary>探测同目录 CLI。返回 null 表示三份都缺失。</summary>
        public static DetectedCli TryDetect()
        {
            var dir = AppDomain.CurrentDomain.BaseDirectory;
            var standard = Path.Combine(dir, StandardExeName);
            if (File.Exists(standard))
            {
                return new DetectedCli
                {
                    Engine = CliEngine.Standard,
                    ExePath = standard,
                    ProductName = "ofdpipe"
                };
            }

            var mini = Path.Combine(dir, MiniExeName);
            if (File.Exists(mini))
            {
                return new DetectedCli
                {
                    Engine = CliEngine.Mini,
                    ExePath = mini,
                    ProductName = "ofdpipe-mini"
                };
            }

            // 兜底：仅当 ofdpipe / ofdpipe-mini 都没有时才使用试用版；契约同 mini。
            var trial = Path.Combine(dir, TrialExeName);
            if (File.Exists(trial))
            {
                return new DetectedCli
                {
                    Engine = CliEngine.Mini,
                    ExePath = trial,
                    ProductName = "ofdpipe-trial"
                };
            }

            return null;
        }
    }
}
