using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using OfdPipe.Core;
using Xunit;

namespace OfdPipe.Core.Tests
{
    public class ConversionSessionTests
    {
        private static ConversionJob Job(string source = @"C:\a\x.ofd") =>
            new ConversionJob(Guid.NewGuid(), source);

        private static ConversionOptions Options(CliEngine engine = CliEngine.Mini, bool skipExisting = false) =>
            new ConversionOptions
            {
                Engine = engine,
                OutputMode = OutputMode.Sidecar,
                OfdPipeExePath = @"C:\ofd\ofdpipe-mini.exe",
                SkipExisting = skipExisting
            };

        private static FileConversionResult MiniSuccess(string stderr = "") =>
            new FileConversionResult { ExitCode = 0, StandardErrorText = stderr, ElapsedMs = 12 };

        [Fact]
        public async Task StartException_MarksFailed_AndContinues()
        {
            // 行级启动失败：该行 Failed，循环继续下一 Pending（L4）
            var runner = new FakeRunner();
            runner.Push(null);                         // job1: StartException
            runner.Push(MiniSuccess());                // job2: success
            var session = new ConversionSession(runner);
            var jobs = new List<ConversionJob> { Job(), Job() };
            jobs[0].OutputPath = Path.GetTempFileName();
            jobs[1].OutputPath = Path.GetTempFileName();

            await session.RunAsync(jobs, Options(), null, CancellationToken.None);

            Assert.Equal(JobStatus.Failed, jobs[0].Status);
            Assert.NotNull(jobs[0].ErrorText);
            Assert.Equal(JobStatus.Succeeded, jobs[1].Status);
            Assert.Equal(2, runner.CallCount);
        }

        [Fact]
        public async Task CancelMidRun_LeavesLaterPending()
        {
            // job 2 阻塞直到 cancel → 返回 Killed=true → Succeeded, Cancelled, Pending, Pending
            var runner = new FakeRunner();
            runner.Push(MiniSuccess());     // job1
            runner.PushBlockUntilKill();    // job2 阻塞直到取消，返回 Killed
            var session = new ConversionSession(runner);

            var jobs = new List<ConversionJob> { Job(), Job(), Job(), Job() };
            foreach (var j in jobs) j.OutputPath = Path.GetFullPath(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".pdf"));

            using (var cts = new CancellationTokenSource())
            {
                var run = session.RunAsync(jobs, Options(), null, cts.Token);
                // 等 job1 完成、job2 开始阻塞
                await runner.WaitForBlockedCall(TimeSpan.FromSeconds(5));
                cts.Cancel();
                await run;
            }

            Assert.Equal(JobStatus.Succeeded, jobs[0].Status);
            Assert.Equal(JobStatus.Cancelled, jobs[1].Status);
            Assert.Equal("已取消", jobs[1].Message);
            Assert.Equal(JobStatus.Pending, jobs[2].Status);
            Assert.Equal(JobStatus.Pending, jobs[3].Status);
        }

        [Fact]
        public async Task RunnerThrow_DoesNotBreakLoop()
        {
            // L4：job 2 抛异常 → Succeeded, Failed, Succeeded, Succeeded（后续不 break）
            var runner = new FakeRunner();
            runner.Push(MiniSuccess());  // job1
            runner.PushThrow();          // job2 抛
            runner.Push(MiniSuccess());  // job3
            runner.Push(MiniSuccess());  // job4
            var session = new ConversionSession(runner);
            var jobs = new List<ConversionJob> { Job(), Job(), Job(), Job() };
            foreach (var j in jobs) j.OutputPath = Path.GetFullPath(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".pdf"));

            await session.RunAsync(jobs, Options(), null, CancellationToken.None);

            Assert.Equal(new[] { JobStatus.Succeeded, JobStatus.Failed, JobStatus.Succeeded, JobStatus.Succeeded },
                jobs.Select(j => j.Status).ToArray());
            Assert.NotNull(jobs[1].ErrorText);
            Assert.Equal(4, runner.CallCount);
        }

        [Fact]
        public async Task SkipExisting_PrecheckSkipsWithoutRunner()
        {
            // SkipExisting + 输出已存在 → Skipped，不调 CLI（M4/N4）
            var runner = new FakeRunner();
            runner.Push(MiniSuccess());
            var session = new ConversionSession(runner);

            var existing = Path.GetTempFileName(); // 文件存在
            var job = Job();
            job.OutputPath = existing;
            var vol = new List<ConversionJob> { job };

            try
            {
                await session.RunAsync(vol, Options(skipExisting: true), null, CancellationToken.None);
                Assert.Equal(JobStatus.Skipped, job.Status);
                Assert.Equal("输出已存在，已跳过", job.Message);
                Assert.Equal(0, runner.CallCount); // 不启动进程
            }
            finally
            {
                File.Delete(existing);
            }
        }

        [Fact]
        public async Task MiniSuccess_WritesScalarsOnlyOnSuccess()
        {
            var runner = new FakeRunner();
            runner.Push(MiniSuccess("warning [MissingResource]: ColorSpace 5 referenced but not found, defaulting to RGB 8-bit\n"));
            var session = new ConversionSession(runner);
            var jobs = new List<ConversionJob> { Job() };
            jobs[0].OutputPath = Path.GetFullPath(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".pdf"));

            await session.RunAsync(jobs, Options(), null, CancellationToken.None);

            Assert.Equal(JobStatus.SucceededWithWarnings, jobs[0].Status);
            Assert.Equal(1, jobs[0].WarningCount);        // 折叠行数
            Assert.Null(jobs[0].PageCount);               // 迷你页数 null
            Assert.NotNull(jobs[0].ElapsedMs);            // 成功两态写入
            Assert.Single(jobs[0].WarningGroups);
        }

        [Fact]
        public async Task Standard_FillsPageAndFontsFromJson()
        {
            var runner = new FakeRunner();
            runner.Push(new FileConversionResult
            {
                ExitCode = 0,
                ElapsedMs = 5,
                Report = new ReportDocument
                {
                    Items = new List<ReportItem>
                    {
                        new ReportItem
                        {
                            Ok = true,
                            ExitClass = "success",
                            TotalPages = 3,
                            WarningCount = 0,
                            Warnings = new List<ReportWarning>(),
                            Fonts = new List<ReportFont> { new ReportFont { Name = "宋体", Missing = false, HitCount = 2, Source = "System" } }
                        }
                    }
                }
            });
            var session = new ConversionSession(runner);
            var jobs = new List<ConversionJob> { Job() };
            jobs[0].OutputPath = Path.GetFullPath(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".pdf"));

            await session.RunAsync(jobs, Options(CliEngine.Standard), null, CancellationToken.None);

            Assert.Equal(JobStatus.Succeeded, jobs[0].Status);
            Assert.Equal(3, jobs[0].PageCount);
            Assert.NotNull(jobs[0].ElapsedMs);
            Assert.Single(jobs[0].Fonts);
            Assert.Equal("宋体", jobs[0].Fonts[0].Name);
        }

        [Fact]
        public async Task Reentrancy_SecondCallReturnsImmediately()
        {
            var runner = new FakeRunner();
            runner.Push(MiniSuccess()); // job1 完成
            runner.Push(MiniSuccess()); // job2 完成
            var session = new ConversionSession(runner);
            var jobs = new List<ConversionJob> { Job(), Job() };
            foreach (var j in jobs) j.OutputPath = Path.GetFullPath(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".pdf"));

            var t1 = session.RunAsync(jobs, Options(), null, CancellationToken.None);
            // 第二个并发调用（实际 UI 禁止；防御 G1）
            var t2 = session.RunAsync(jobs, Options(), null, CancellationToken.None);

            await Task.WhenAll(t1, t2);

            // 只跑了一轮：两个作业都被处理
            Assert.Equal(2, runner.CallCount);
            Assert.Equal(JobStatus.Succeeded, jobs[0].Status);
            Assert.Equal(JobStatus.Succeeded, jobs[1].Status);
        }

        // ——— FakeRunner ———

        private sealed class FakeRunner : IOfdPipeRunner
        {
            // null → StartException；FileConversionResult → 直接返回；Block → 阻塞直到取消再返回 Killed
            private readonly Queue<object> _queue = new Queue<object>();
            private readonly TaskCompletionSource<bool> _blockEntered = new TaskCompletionSource<bool>();
            private int _callCount;

            public int CallCount => _callCount;

            public void Push(FileConversionResult result) => _queue.Enqueue(result);
            public void PushThrow() => _queue.Enqueue(ThrowSentinel.Instance);
            public void PushBlockUntilKill() => _queue.Enqueue(BlockSentinel.Instance);

            public async Task WaitForBlockedCall(TimeSpan timeout)
            {
                var task = _blockEntered.Task;
                var done = await Task.WhenAny(task, Task.Delay(timeout));
                Assert.True(done == task, "job2 未在超时内进入阻塞");
            }

            public Task<FileConversionResult> ConvertAsync(
                string exePath, string inputPath, string outputPath, CliEngine engine, CancellationToken ct)
            {
                Interlocked.Increment(ref _callCount);
                var behavior = _queue.Count > 0 ? _queue.Dequeue() : new FileConversionResult { ExitCode = 0 };
                return RunBehavior(behavior, ct);
            }

            public Task<string> TryGetVersionAsync(string exePath, TimeSpan timeout, CancellationToken ct)
            {
                return Task.FromResult<string>(null);
            }

            private async Task<FileConversionResult> RunBehavior(object behavior, CancellationToken ct)
            {
                if (behavior == ThrowSentinel.Instance)
                {
                    throw new InvalidOperationException("fake boom");
                }
                if (behavior == BlockSentinel.Instance)
                {
                    _blockEntered.TrySetResult(true);
                    try { await Task.Delay(Timeout.Infinite, ct); }
                    catch (OperationCanceledException) { }
                    return new FileConversionResult { Killed = true, ExitCode = null };
                }
                var result = behavior as FileConversionResult;
                if (result == null)
                {
                    // null 队列项 = 启动失败
                    return new FileConversionResult { StartException = new System.ComponentModel.Win32Exception(2, "找不到文件") };
                }
                return result;
            }

            private sealed class ThrowSentinel { public static readonly ThrowSentinel Instance = new ThrowSentinel(); }
            private sealed class BlockSentinel { public static readonly BlockSentinel Instance = new BlockSentinel(); }
        }
    }
}
