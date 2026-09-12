using System;
using OfdPipe.Core;
using Xunit;

namespace OfdPipe.Core.Tests
{
    public class ConversionJobTests
    {
        [Fact]
        public void ClearResultFields_RaisesOnce()
        {
            var job = new ConversionJob(Guid.NewGuid(), @"C:\a\x.ofd");
            job.WarningCount = 3;
            job.Message = "old";
            job.PageCount = 1;
            job.ElapsedMs = 10;
            job.ErrorText = "err";
            job.ProcessExitCode = 2;
            job.ExitClass = "error";

            int raises = 0;
            job.PropertyChanged += (s, e) =>
            {
                raises++;
                Assert.Equal(string.Empty, e.PropertyName);
            };

            job.ClearResultFields();

            Assert.Equal(1, raises);
            Assert.Equal(0, job.WarningCount);
            Assert.Null(job.Message);
            Assert.Null(job.PageCount);
            Assert.Null(job.ElapsedMs);
            Assert.Null(job.ErrorText);
            Assert.Null(job.ProcessExitCode);
            Assert.Null(job.ExitClass);
        }
    }
}
