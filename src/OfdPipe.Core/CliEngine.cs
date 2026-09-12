namespace OfdPipe.Core
{
    /// <summary>
    /// 启动时冻结的 CLI 引擎。一次进程只使用 TryDetect() 的结果，不热切换（不变式「引擎冻结」）。
    /// </summary>
    public enum CliEngine
    {
        Standard,
        Mini
    }
}
