using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace OfdPipe.Core
{
    /// <summary>
    /// 迷你引擎：把 stderr 行 <c>warning [Kind]: message</c> 折叠成 WarningGroup（按 kind+message 聚合）。
    /// 只解析 warning 行，不计入 error: 行；失败时整段 stderr 由 Session 进 ErrorText（M5）。
    /// 前缀是小写 "warning "，大小写敏感。
    /// </summary>
    public static class WarningParser
    {
        // warning [MissingResource]: message...
        private static readonly Regex WarningLine = new Regex(
            @"^warning \[([^\]]+)\]: (.*)$",
            RegexOptions.Compiled);

        /// <summary>解析迷你 stderr。不匹配的行被忽略。返回按 (Kind, Message) 聚合的分组。</summary>
        public static IList<WarningGroup> Parse(string stderr)
        {
            var groups = new List<WarningGroup>();
            if (string.IsNullOrEmpty(stderr)) return groups;

            var index = new Dictionary<WarningKey, WarningGroup>();
            foreach (var rawLine in SplitLines(stderr))
            {
                var line = rawLine.TrimEnd('\r');
                var m = WarningLine.Match(line);
                if (!m.Success) continue;

                var kind = m.Groups[1].Value;
                var message = m.Groups[2].Value;
                var key = new WarningKey(kind, message);
                if (index.TryGetValue(key, out var group))
                {
                    group.Count++;
                }
                else
                {
                    var g = new WarningGroup { Kind = kind, Message = message, Count = 1 };
                    groups.Add(g);
                    index.Add(key, g);
                }
            }
            return groups;
        }

        /// <summary>stderr 是否含有至少一行 warning [..]: ..（迷你成功(警告)判定）。</summary>
        public static bool ContainsWarningLine(string stderr)
        {
            if (string.IsNullOrEmpty(stderr)) return false;
            foreach (var rawLine in SplitLines(stderr))
            {
                if (WarningLine.IsMatch(rawLine.TrimEnd('\r'))) return true;
            }
            return false;
        }

        private static IEnumerable<string> SplitLines(string text)
        {
            string line;
            int start = 0;
            while (start <= text.Length)
            {
                int idx = text.IndexOf('\n', start);
                if (idx < 0)
                {
                    line = text.Substring(start);
                    yield return line;
                    yield break;
                }
                line = text.Substring(start, idx - start);
                yield return line;
                start = idx + 1;
            }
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
