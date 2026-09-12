using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.ComponentModel;

namespace OfdPipe.Core
{
    /// <summary>
    /// 进程监督单点（K5、K10、K12）。编号步骤 1–6 顺序不可调换：
    /// Start → CopyToAsync stdout+stderr → ct.Register(TryKill) → WaitForExit → await copy → UTF-8。
    /// 转换与 -V 探测共用同一组 PSI flags。只返回 FileConversionResult，不改 ConversionJob。
    /// </summary>
    public sealed class OfdPipeProcessRunner : IOfdPipeRunner
    {
        public async Task<FileConversionResult> ConvertAsync(
            string exePath,
            string inputPath,
            string outputPath,
            CliEngine engine,
            CancellationToken cancellationToken)
        {
            var result = new FileConversionResult();
            result.OutputBefore = OutputCleanup.Snapshot(outputPath);

            // 标准引擎独有 temp report（K9）。迷你引擎不写。
            string reportPath = null;
            if (engine == CliEngine.Standard)
            {
                reportPath = BuildTempReportPath();
            }

            var sw = Stopwatch.StartNew();
            try
            {
                var args = ProcessArgumentBuilder.BuildConversion(engine, reportPath, inputPath, outputPath);
                var psi = BuildStartInfo(exePath, args);

                Process p;
                try
                {
                    p = Process.Start(psi); // 步骤 1
                }
                catch (Exception ex) // 启动失败进 StartException（L4），不抛
                {
                    result.StartException = ex;
                    result.ElapsedMs = sw.ElapsedMilliseconds;
                    return result;
                }

                var run = await DrainAsync(p, cancellationToken); // 步骤 2–6
                sw.Stop();
                result.ElapsedMs = sw.ElapsedMilliseconds;
                result.Killed = run.Killed;
                result.ExitCode = run.ExitCode;
                result.StandardOutputText = run.Stdout;
                result.StandardErrorText = run.Stderr;

                // kill 路径不读 report（映射规则 Killed 优先）
                if (!run.Killed && engine == CliEngine.Standard && reportPath != null && File.Exists(reportPath))
                {
                    if (ReportParser.TryParseFile(reportPath, out var doc, out var err))
                    {
                        result.Report = doc;
                    }
                    else
                    {
                        result.ParseError = err;
                    }
                }

                // K20：kill 路径删除不完整输出
                if (run.Killed && outputPath != null)
                {
                    var after = OutputCleanup.Snapshot(outputPath);
                    if (OutputCleanup.ShouldDeleteOutput(result.OutputBefore, after.Existed, after.LastWriteTimeUtc, after.FileLength))
                    {
                        OutputCleanup.TryDeleteFileWithRetry(outputPath);
                        result.DeletedIncompleteOutput = true;
                    }
                }
            }
            finally
            {
                if (reportPath != null)
                {
                    try { File.Delete(reportPath); }
                    catch (IOException) { /* 忽略 */ }
                    catch (UnauthorizedAccessException) { }
                }
            }

            return result;
        }

        public async Task<string> TryGetVersionAsync(string exePath, TimeSpan timeout, CancellationToken ct)
        {
            try
            {
                var psi = BuildStartInfo(exePath, ProcessArgumentBuilder.BuildVersion());
                Process p;
                try
                {
                    p = Process.Start(psi);
                }
                catch
                {
                    return null; // 失败/超时返回 null，不抛给 UI
                }

                using (var cts = CancellationTokenSource.CreateLinkedTokenSource(ct))
                {
                    cts.CancelAfter(timeout);
                    var run = await DrainAsync(p, cts.Token);
                    if (run.Killed) return null; // 超时走 TryKill
                    return run.Stdout?.Trim();
                }
            }
            catch
            {
                return null;
            }
        }

        /// <summary>标准引擎 temp report 路径（每个进程一次 guid），目录不存在则创建。</summary>
        private static string BuildTempReportPath()
        {
            var dir = Path.Combine(Path.GetTempPath(), "OfdPipeGui");
            try { Directory.CreateDirectory(dir); }
            catch (IOException) { }
            return Path.Combine(dir, "report-" + Guid.NewGuid().ToString("N") + ".json");
        }

        private static ProcessStartInfo BuildStartInfo(string exePath, string arguments)
        {
            return new ProcessStartInfo
            {
                FileName = exePath,                       // 绝对路径，与 GUI 同目录
                Arguments = arguments,                    // 见 ProcessArgumentBuilder
                WorkingDirectory = Path.GetDirectoryName(exePath),
                UseShellExecute = false,                  // 禁止：会弹 console 窗口、无法重定向
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                RedirectStandardInput = false
            };
        }

        /// <summary>步骤 2–6 的共享排水实现（conversion 与 -V 相同）。</summary>
        private static async Task<ProcessRun> DrainAsync(Process p, CancellationToken ct)
        {
            // 2. 立刻开始排空管道（在 WaitForExit 之前），防止管道满死锁（K12；mini stderr 13KiB）
            var stdoutMs = new MemoryStream();
            var stderrMs = new MemoryStream();
            var stdoutTask = p.StandardOutput.BaseStream.CopyToAsync(stdoutMs);
            var stderrTask = p.StandardError.BaseStream.CopyToAsync(stderrMs);

            // 3. 在等待之前注册 Kill。仅当回调对活进程 Kill 才置 killed（I9/J1：int + Interlocked/Volatile）
            int killed = 0;
            Action tryKill = () =>
            {
                try
                {
                    if (p != null && !p.HasExited)
                    {
                        p.Kill();
                        Interlocked.Exchange(ref killed, 1);
                    }
                }
                catch (InvalidOperationException) { /* 已退出 */ }
                catch (Win32Exception) { /* 已退出（J2） */ }
            };

            using (ct.Register(tryKill))
            {
                // 4. 等待 net48 无 WaitForExitAsync；Task.Run 只等进程，不写 ConversionJob
                await Task.Run(() =>
                {
                    while (!p.WaitForExit(200))
                    {
                        if (Volatile.Read(ref killed) != 0)
                        {
                            // kill 后进程卡住：WaitForExit(3000) 封顶，不二次 Kill
                            p.WaitForExit(3000);
                            break;
                        }
                    }
                });
            }

            bool wasKilled = Volatile.Read(ref killed) != 0;

            // 4b.（I1）Kill 路径终结：3s 封顶后若仍 !HasExited，p.Dispose() 关管道句柄，
            // 使 CopyToAsync 任务 fault 完成；否则第 5 步 drain await 会永久挂起。
            bool exited = true;
            try { exited = p.HasExited; }
            catch (InvalidOperationException) { }
            if (wasKilled && !exited)
            {
                try { p.Dispose(); }
                catch { /* 忽略 */ }
            }

            // 5. 排空结束（I1：吞异常——kill 路径管道可能已被 Dispose）
            try { await Task.WhenAll(stdoutTask, stderrTask); }
            catch { /* 忽略 */ }

            // 6. UTF-8 解码（conversion 与 -V 相同）；kill 路径不解析 stderr 警告
            var stdoutText = new UTF8Encoding(false).GetString(stdoutMs.ToArray());
            var stderrText = new UTF8Encoding(false).GetString(stderrMs.ToArray());

            int? exitCode = null;
            if (!wasKilled)
            {
                try { exitCode = p.ExitCode; }
                catch (InvalidOperationException) { }
            }

            return new ProcessRun(wasKilled, exitCode, stdoutText, stderrText);
        }

        private sealed class ProcessRun
        {
            public ProcessRun(bool killed, int? exitCode, string stdout, string stderr)
            {
                Killed = killed;
                ExitCode = exitCode;
                Stdout = stdout;
                Stderr = stderr;
            }

            public bool Killed { get; }
            public int? ExitCode { get; }
            public string Stdout { get; }
            public string Stderr { get; }
        }
    }
}
