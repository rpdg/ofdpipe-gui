using System;
using System.IO;

namespace OfdPipe.Core
{
    /// <summary>
    /// 启动探测（N1）：仅 BaseDirectory。ofdpipe.exe → Standard；否则 ofdpipe-mini.exe → Mini；
    /// 都没有 → null。两份都在时标准优先。运行期不换引擎。
    /// </summary>
    public static class OfdPipeLocator
    {
        public const string StandardExeName = "ofdpipe.exe";
        public const string MiniExeName = "ofdpipe-mini.exe";

        /// <summary>预期 CLI 版本（I7）；随发布更新。版本对等比较以此为基准。</summary>
        public const string ExpectedCliVersion = "0.1.0-beta.2";

        /// <summary>探测同目录 CLI。返回 null 表示两者都缺失。</summary>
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

            return null;
        }
    }
}
