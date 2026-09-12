namespace OfdPipe.Core
{
    /// <summary>解析后折叠的警告（按 kind+message 聚合）。原始 162 条列表被丢弃。</summary>
    public sealed class WarningGroup
    {
        public string Kind { get; set; }           // MissingResource
        public string Message { get; set; }        // 原文
        public int Count { get; set; }
        public bool Hard { get; set; }             // 任一条 hard=true 则 true
        public string Location { get; set; }       // 首次非空 location，可空
    }
}
