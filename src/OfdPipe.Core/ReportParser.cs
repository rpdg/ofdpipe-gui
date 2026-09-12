using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace OfdPipe.Core
{
    /// <summary>
    /// 标准引擎：用 DCJS 解析 --report JSON（无 BOM）。
    /// 迷你引擎不用。DCJS 默认忽略未知 JSON 成员；省略的成员给 null 而非 []（调用方须空合并）。
    /// </summary>
    public static class ReportParser
    {
        /// <summary>
        /// 从文件解析 report JSON。成功返回 true 且 out doc 非空；
        /// 失败返回 false 且 out error 为异常原文（不抛）。
        /// </summary>
        public static bool TryParseFile(string path, out ReportDocument doc, out string error)
        {
            doc = null;
            error = null;
            try
            {
                using (var fs = File.OpenRead(path))
                using (var ms = new MemoryStream())
                {
                    fs.CopyTo(ms);
                    ms.Position = 0;
                    var serializer = new DataContractJsonSerializer(typeof(ReportDocument));
                    doc = serializer.ReadObject(ms) as ReportDocument;
                    if (doc == null)
                    {
                        error = "报告 JSON 反序列化为 null";
                        return false;
                    }
                    return true;
                }
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        /// <summary>
        /// 把 item.Warnings 折叠成 WarningGroup（按 kind+message 聚合）。
        /// warnings 可为 null（DCJS 省略成员时），先空合并再折叠。
        /// </summary>
        public static IList<WarningGroup> FoldWarnings(IList<ReportWarning> warnings)
        {
            var groups = new List<WarningGroup>();
            if (warnings == null) return groups;

            var index = new Dictionary<WarningKey, WarningGroup>();
            foreach (var w in warnings)
            {
                if (w == null) continue;
                var key = new WarningKey(w.Kind ?? string.Empty, w.Message ?? string.Empty);
                if (!index.TryGetValue(key, out var group))
                {
                    group = new WarningGroup { Kind = key.Kind, Message = key.Message, Count = 0 };
                    groups.Add(group);
                    index.Add(key, group);
                }
                group.Count++;
                if (w.Hard) group.Hard = true;
                if (group.Location == null && !string.IsNullOrEmpty(w.Location))
                    group.Location = w.Location;
            }
            return groups;
        }

        /// <summary>把 item.Fonts 映射为 FontRecord（null 空合并）。</summary>
        public static IList<FontRecord> ToFontRecords(IList<ReportFont> fonts)
        {
            var list = new List<FontRecord>();
            if (fonts == null) return list;
            foreach (var f in fonts)
            {
                if (f == null) continue;
                list.Add(new FontRecord
                {
                    Name = f.Name,
                    Missing = f.Missing,
                    HitCount = f.HitCount,
                    Source = f.Source
                });
            }
            return list;
        }

        private readonly struct WarningKey : System.IEquatable<WarningKey>
        {
            public WarningKey(string kind, string message) { Kind = kind; Message = message; }

            public string Kind { get; }
            public string Message { get; }

            public bool Equals(WarningKey other) =>
                string.Equals(Kind, other.Kind, System.StringComparison.Ordinal) &&
                string.Equals(Message, other.Message, System.StringComparison.Ordinal);

            public override bool Equals(object obj) => obj is WarningKey other && Equals(other);

            public override int GetHashCode()
            {
                unchecked
                {
                    return ((Kind?.GetHashCode() ?? 0) * 397) ^ (Message?.GetHashCode() ?? 0);
                }
            }
        }
    }
}
