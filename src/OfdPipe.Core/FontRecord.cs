namespace OfdPipe.Core
{
    /// <summary>字体记录。标准引擎 JSON 来源；迷你引擎无字体。</summary>
    public sealed class FontRecord
    {
        public string Name { get; set; }
        public bool Missing { get; set; }
        public int HitCount { get; set; }
        public string Source { get; set; }
    }
}
