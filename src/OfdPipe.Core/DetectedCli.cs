namespace OfdPipe.Core
{
    /// <summary>启动探测结果：引擎 + exe 绝对路径 + 产品名。运行中冻结。</summary>
    public sealed class DetectedCli
    {
        public CliEngine Engine { get; set; }
        public string ExePath { get; set; }

        /// <summary>"ofdpipe" | "ofdpipe-mini" | "ofdpipe-trial"。仅用于展示。</summary>
        public string ProductName { get; set; }
    }
}
