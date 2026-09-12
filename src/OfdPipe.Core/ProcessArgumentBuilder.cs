using System;
using System.Text;

namespace OfdPipe.Core
{
    /// <summary>
    /// 面向文件路径的参数引号规则（非通用 argv 编码器；net48 无 ProcessStartInfo.ArgumentList）。
    /// 每个含空白或含 " 的参数用双引号包裹；参数内 " 变 ""（防御；真实路径不含 "）。
    /// 按引擎固定顺序拼装。转换与 -V 探测共用 K5 flags。
    /// </summary>
    public static class ProcessArgumentBuilder
    {
        /// <summary>
        /// 转换参数串。
        /// 标准：--quiet --report &lt;reportPath&gt; &lt;inputAbs&gt; &lt;outputAbs&gt;（无 --skip-existing）。
        /// 迷你：仅 &lt;inputAbs&gt; &lt;outputAbs&gt;（禁止任何 - option）。
        /// </summary>
        public static string BuildConversion(CliEngine engine, string reportPath, string inputAbs, string outputAbs)
        {
            switch (engine)
            {
                case CliEngine.Standard:
                    return "--quiet --report " + Quote(reportPath) + " " + Quote(inputAbs) + " " + Quote(outputAbs);
                case CliEngine.Mini:
                    return Quote(inputAbs) + " " + Quote(outputAbs);
                default:
                    throw new ArgumentOutOfRangeException(nameof(engine));
            }
        }

        /// <summary>版本探测参数：两种引擎均为 -V。</summary>
        public static string BuildVersion()
        {
            return "-V";
        }

        /// <summary>
        /// 始终用双引号包裹参数（路径恒有绝对前缀；引号包裹对 CommandLineToArgvW/Rust argv 恒安全，
        /// 与 design 示例中的带引号命令行一致）。内嵌 " 变 ""。
        /// flags（--quiet / -V）不走此方法，保持裸参。
        /// </summary>
        public static string Quote(string arg)
        {
            if (arg == null) throw new ArgumentNullException(nameof(arg));
            var sb = new StringBuilder(arg.Length + 2);
            sb.Append('"');
            foreach (var c in arg)
            {
                if (c == '"') sb.Append("\"\"");
                else sb.Append(c);
            }
            sb.Append('"');
            return sb.ToString();
        }
    }
}
