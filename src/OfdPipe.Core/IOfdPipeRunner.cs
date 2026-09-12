using System;
using System.Threading;
using System.Threading.Tasks;

namespace OfdPipe.Core
{
    /// <summary>
    /// 进程监督抽象（假 runner 可注入供 ConversionSession 单测）。
    /// 不得向外抛：启动失败进 StartException，其它进 ParseError / stderr 字段（L4）。
    /// </summary>
    public interface IOfdPipeRunner
    {
        Task<FileConversionResult> ConvertAsync(
            string exePath,
            string inputPath,
            string outputPath,
            CliEngine engine,
            CancellationToken cancellationToken);

        Task<string> TryGetVersionAsync(string exePath, TimeSpan timeout, CancellationToken ct);
    }
}
