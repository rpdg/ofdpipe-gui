namespace OfdPipe.Core
{
    /// <summary>
    /// 一次「开始」的会话级选项。
    /// <see cref="Engine"/> 与 <see cref="OfdPipeExePath"/> 来自启动探测结果，运行中不换。
    /// </summary>
    public sealed class ConversionOptions
    {
        /// <summary>已选 CLI 的绝对路径（与 GUI 同目录）。</summary>
        public string OfdPipeExePath { get; set; }

        /// <summary>启动时冻结的引擎（Standard / Mini）。</summary>
        public CliEngine Engine { get; set; }

        /// <summary>输出路径策略。</summary>
        public OutputMode OutputMode { get; set; }

        /// <summary>Flatten 输出目录；Flatten 时由 GUI 保证非空（GetFullPath 后）。</summary>
        public string FlattenDirectory { get; set; }

        /// <summary>跳过已存在 PDF：Session 在启动进程前 File.Exists(OutputPath)。</summary>
        public bool SkipExisting { get; set; }
    }
}
