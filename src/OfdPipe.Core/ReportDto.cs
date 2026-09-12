using System.Collections.Generic;
using System.Runtime.Serialization;

namespace OfdPipe.Core
{
    /// <summary>标准引擎 --report JSON 的 DCJS DTO。迷你引擎不用。</summary>
    [DataContract]
    public sealed class ReportDocument
    {
        [DataMember(Name = "schema_version", IsRequired = false)]
        public int SchemaVersion { get; set; }

        [DataMember(Name = "summary", IsRequired = false)]
        public ReportSummary Summary { get; set; }

        [DataMember(Name = "items", IsRequired = false)]
        public List<ReportItem> Items { get; set; }
    }

    [DataContract]
    public sealed class ReportSummary
    {
        [DataMember(Name = "input_root", IsRequired = false)] public string InputRoot { get; set; }
        [DataMember(Name = "output_root", IsRequired = false)] public string OutputRoot { get; set; }
        [DataMember(Name = "total", IsRequired = false)] public int Total { get; set; }
        [DataMember(Name = "ok", IsRequired = false)] public int Ok { get; set; }
        [DataMember(Name = "fail", IsRequired = false)] public int Fail { get; set; }
        [DataMember(Name = "skipped", IsRequired = false)] public int Skipped { get; set; }
        [DataMember(Name = "warnings", IsRequired = false)] public int Warnings { get; set; }
        [DataMember(Name = "elapsed_ms", IsRequired = false)] public int ElapsedMs { get; set; }
    }

    [DataContract]
    public sealed class ReportItem
    {
        [DataMember(Name = "input", IsRequired = false)] public string Input { get; set; }
        [DataMember(Name = "output", IsRequired = false)] public string Output { get; set; } // 可 null
        [DataMember(Name = "ok", IsRequired = false)] public bool Ok { get; set; }
        [DataMember(Name = "exit_class", IsRequired = false)] public string ExitClass { get; set; }
        [DataMember(Name = "total_pages", IsRequired = false)] public int? TotalPages { get; set; }
        [DataMember(Name = "elapsed_ms", IsRequired = false)] public int? ElapsedMs { get; set; }
        [DataMember(Name = "skipped_texts", IsRequired = false)] public int? SkippedTexts { get; set; }
        [DataMember(Name = "warning_count", IsRequired = false)] public int? WarningCount { get; set; }
        [DataMember(Name = "warnings", IsRequired = false)] public List<ReportWarning> Warnings { get; set; }
        [DataMember(Name = "fonts", IsRequired = false)] public List<ReportFont> Fonts { get; set; }
        [DataMember(Name = "error", IsRequired = false)] public string Error { get; set; }
    }

    [DataContract]
    public sealed class ReportWarning
    {
        [DataMember(Name = "kind", IsRequired = false)] public string Kind { get; set; }
        [DataMember(Name = "message", IsRequired = false)] public string Message { get; set; }
        [DataMember(Name = "location", IsRequired = false)] public string Location { get; set; }
        [DataMember(Name = "hard", IsRequired = false)] public bool Hard { get; set; }
    }

    [DataContract]
    public sealed class ReportFont
    {
        [DataMember(Name = "name", IsRequired = false)] public string Name { get; set; }
        [DataMember(Name = "missing", IsRequired = false)] public bool Missing { get; set; }
        [DataMember(Name = "hit_count", IsRequired = false)] public int HitCount { get; set; }
        [DataMember(Name = "source", IsRequired = false)] public string Source { get; set; }
    }
}
