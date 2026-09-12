namespace OfdPipe.Core
{
    /// <summary>
    /// 作业生命周期状态。网格以中文显示；枚举名不面向用户。
    /// </summary>
    public enum JobStatus
    {
        Pending,
        Running,
        Succeeded,
        SucceededWithWarnings,
        Skipped,
        Failed,
        Cancelled
    }
}
