using System;

namespace OfdPipe.Core
{
    /// <summary>
    /// Runner 的纯产物。状态机以它为输入。Runner 不写 ConversionJob。
    /// </summary>
    public sealed class FileConversionResult
    {
        /// <summary>仅当 TryKill 回调对仍存活的进程真正调用 Kill 才为 true。</summary>
        public bool Killed { get; set; }

        public int? ExitCode { get; set; }

        public string StandardErrorText { get; set; }
        public string StandardOutputText { get; set; }

        /// <summary>标准引擎 --report JSON；缺失/解析失败/HTTP 式为 null。迷你恒 null。</summary>
        public ReportDocument Report { get; set; }

        /// <summary>JSON 解析失败时非空（见 ReportParser.ParseError）。</summary>
        public string ParseError { get; set; }

        public OutputSnapshot OutputBefore { get; set; }

        /// <summary>取消 Kill 后 ShouldDeleteOutput 命中并删除不完整 PDF。</summary>
        public bool DeletedIncompleteOutput { get; set; }

        /// <summary>标准：Runner Stopwatch 精确测量（成功两态由 Session 写入 job）。</summary>
        public long? ElapsedMs { get; set; }

        /// <summary>进程从未启动（如 Win32Exception）时非空。进程级失败不抛（L4）。</summary>
        public Exception StartException { get; set; }
    }
}
