namespace QuietNoize.SaveKit.Tests
{
    using NUnit.Framework;
    using QuietNoize.SaveKit.Internal;
    using System.Collections.Generic;

    internal sealed class ProgressReporterTests
    {
        [Test]
        public void Constructor_ReportsZeroImmediately()
        {
            var values = new List<float>();

            new ProgressReporter(values.Add);

            CollectionAssert.AreEqual(new[] { 0f }, values);
        }

        [Test]
        public void Report_NeverGoesBackwards()
        {
            var values = new List<float>();
            var reporter = new ProgressReporter(values.Add);

            reporter.Report(0.5f);
            reporter.Report(0.2f);
            reporter.Report(0.7f);

            CollectionAssert.AreEqual(new[] { 0f, 0.5f, 0.5f, 0.7f }, values);
        }

        [Test]
        public void Report_ClampsToZeroAndOne()
        {
            var values = new List<float>();
            var reporter = new ProgressReporter(values.Add);

            reporter.Report(-3f);
            reporter.Report(42f);

            Assert.AreEqual(0f, values[1]);
            Assert.AreEqual(1f, values[2]);
        }

        [Test]
        public void Complete_ReportsOne()
        {
            var values = new List<float>();
            var reporter = new ProgressReporter(values.Add);

            reporter.Complete();

            Assert.AreEqual(1f, values[values.Count - 1]);
        }

        [Test]
        public void NullHandler_IsAllowed()
        {
            var reporter = new ProgressReporter(null);

            Assert.DoesNotThrow(() =>
            {
                reporter.Report(0.5f);
                reporter.Complete();
            });
        }
    }
}
