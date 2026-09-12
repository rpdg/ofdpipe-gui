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
    /// 进程监督：Start → 排空管道 → Register(Kill) → WaitForExit → 读完管道 → UTF-8。
    /// 顺序不可调换（先等再读会在管道满时死锁）。只返回 FileConversionResult，不改 ConversionJob。
    /// ConvertAsync 不向外抛：启动失败进 StartException，其余进 ParseError。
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
            string reportPath = null;
            var sw = Stopwatch.StartNew();
            try
            {
                result.OutputBefore = OutputCleanup.Snapshot(outputPath);
                if (engine == CliEngine.Standard)
                    reportPath = BuildTempReportPath();

                var args = ProcessArgumentBuilder.BuildConversion(engine, reportPath, inputPath, outputPath);
                var psi = BuildStartInfo(exePath, args);

                Process p;
                try
                {
                    p = Process.Start(psi);
                }
                catch (Exception ex)
                {
                    result.StartException = ex;
                    return result;
                }
                if (p == null)
                {
                    result.StartException = new InvalidOperationException("无法启动转换进程。");
                    return result;
                }

                ProcessRun run;
                try
                {
                    run = await DrainAsync(p, cancellationToken);
                }
                catch (Exception ex)
                {
                    result.ParseError = ex.ToString();
                    return result;
                }

                result.Killed = run.Killed;
                result.ExitCode = run.ExitCode;
                result.StandardOutputText = run.Stdout;
                result.StandardErrorText = run.Stderr;

                if (!run.Killed && engine == CliEngine.Standard && reportPath != null && File.Exists(reportPath))
                {
                    if (ReportParser.TryParseFile(reportPath, out var doc, out var err))
                        result.Report = doc;
                    else
                        result.ParseError = err;
                }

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
            catch (Exception ex)
            {
                // L4：ConvertAsync 不向外抛。进程已 Start（此 catch 前 StartException 必为 null），
                // 未吞异常按契约进 ParseError；不得塞进 StartException（语义=进程从未启动）。
                if (string.IsNullOrEmpty(result.ParseError))
                    result.ParseError = ex.ToString();
            }
            finally
            {
                sw.Stop();
                result.ElapsedMs = sw.ElapsedMilliseconds;
                if (reportPath != null)
                {
                    try { File.Delete(reportPath); }
                    catch (IOException) { }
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

        /// <summary>标准引擎每进程一份 %TEMP%\OfdPipeGui\report-{guid}.json；目录不存在则创建。</summary>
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
                FileName = exePath,
                Arguments = arguments,
                WorkingDirectory = Path.GetDirectoryName(exePath),
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                RedirectStandardInput = false
            };
        }

        /// <summary>转换与 -V 共用的排水。Kill 必须在 WaitForExit 期间注册，否则取消按钮无效。</summary>
        private static async Task<ProcessRun> DrainAsync(Process p, CancellationToken ct)
        {
            try
            {
                var stdoutMs = new MemoryStream();
                var stderrMs = new MemoryStream();
                var stdoutTask = p.StandardOutput.BaseStream.CopyToAsync(stdoutMs);
                var stderrTask = p.StandardError.BaseStream.CopyToAsync(stderrMs);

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
                    catch (InvalidOperationException) { }
                    catch (Win32Exception) { }
                };

                using (ct.Register(tryKill))
                {
                    await Task.Run(() =>
                    {
                        while (!p.WaitForExit(200))
                        {
                            if (Volatile.Read(ref killed) != 0)
                            {
                                p.WaitForExit(3000);
                                break;
                            }
                        }
                    });
                }

                bool wasKilled = Volatile.Read(ref killed) != 0;

                bool exited = true;
                try { exited = p.HasExited; }
                catch (InvalidOperationException) { }

                if (wasKilled && !exited)
                {
                    // I1：Kill 后 3s 仍未退出（僵尸 / 内核挂起 / 子进程持写端）。
                    // 实测（net48 探针）：此时 Process.Dispose() 或 BaseStream.Close() 都不能解除
                    // 挂起的 CopyToAsync——管道写端被残留进程持有，ReadFile 会一直阻塞。
                    // 排空永无界等待会把死锁带进 UI（DrainAsync 不返回 → IsRunning 恒 true →
                    // FormClosing 禁用窗体死循环）。Killed 路径本就不读输出，
                    // 直接关闭流并跳过排空等待，确保取消后 UI 在 ~3s 内拿回控制权（ADR-0002 I1）。
                    try { p.StandardOutput.BaseStream.Close(); } catch { }
                    try { p.StandardError.BaseStream.Close(); } catch { }
                    try { p.Dispose(); } catch { }
                    ObserveDrain(stdoutTask, stderrTask); // 吞掉 closed-stream 引发的中断异常，避免未观察任务崩溃
                }
                else
                {
                    // 自然退出或被 Kill 后 3s 内退出的进程：管道写端已关，排空可正常完成。
                    try { await Task.WhenAll(stdoutTask, stderrTask); }
                    catch { }
                }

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
            finally
            {
                try { p.Dispose(); }
                catch { }
            }
        }

        /// <summary>
        /// 观察被弃置的排空任务并吞掉其异常。kill-hang 路径关闭流后 CopyToAsync 会以 IOException
        /// fault；net48 中未观察的任务异常视为未处理，可能触发进程级崩溃（TaskScheduler 默认策略）。
        /// </summary>
        private static void ObserveDrain(params Task[] tasks)
        {
            foreach (var t in tasks)
            {
                t.ContinueWith(
                    x => { try { x.GetAwaiter().GetResult(); } catch { } },
                    TaskContinuationOptions.OnlyOnFaulted);
            }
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
