namespace QuietNoize.SaveKit.Tests
{
    using NUnit.Framework;
    using System;
    using System.Collections;
    using System.IO;
    using System.Threading.Tasks;
    using UnityEngine;
    using UnityEngine.TestTools;

    /// <summary>
    /// Operation bookkeeping of SaveManager, using a file that does not exist so no scenes are needed.
    /// </summary>
    internal sealed class SaveManagerOperationTests
    {
        private static string MissingFile()
        {
            return Path.Combine(
                Path.GetTempPath(),
                "SaveKitTests_missing_" + Guid.NewGuid().ToString("N") + ".json"
            );
        }

        [TearDown]
        public void TearDown()
        {
            LogAssert.ignoreFailingMessages = false;
        }

        [UnityTest]
        public IEnumerator Load_MissingFile_FaultsTheTask_AndStillRaisesCompletedAndClearsBusy()
        {
            // SaveManager logs the failure as an error + exception on purpose.
            LogAssert.ignoreFailingMessages = true;

            int started = 0;
            int completed = 0;
            Action onStarted = () => started++;
            Action onCompleted = () => completed++;

            SaveManager.OnLoadStarted += onStarted;
            SaveManager.OnLoadCompleted += onCompleted;

            try
            {
                Assert.IsFalse(SaveManager.IsBusy, "Another test left SaveManager busy.");

                Task task = SaveManager.LoadGameFromFileAsync(MissingFile());
                yield return new WaitUntil(() => task.IsCompleted);

                Assert.IsTrue(task.IsFaulted);
                Assert.IsInstanceOf<FileNotFoundException>(task.Exception.GetBaseException());
                Assert.AreEqual(1, started, "OnLoadStarted");
                Assert.AreEqual(1, completed, "OnLoadCompleted must also fire when loading fails.");
                Assert.IsFalse(SaveManager.IsBusy, "SaveManager must not stay busy after a failure.");
            }
            finally
            {
                SaveManager.OnLoadStarted -= onStarted;
                SaveManager.OnLoadCompleted -= onCompleted;
            }
        }

        [UnityTest]
        public IEnumerator SecondOperation_WhileFirstIsRunning_IsRejected()
        {
            LogAssert.ignoreFailingMessages = true;

            Task first = SaveManager.LoadGameFromFileAsync(MissingFile());
            Task second = SaveManager.LoadGameFromFileAsync(MissingFile());

            yield return new WaitUntil(() => first.IsCompleted && second.IsCompleted);

            Assert.IsTrue(second.IsFaulted);
            Assert.IsInstanceOf<InvalidOperationException>(second.Exception.GetBaseException());
            StringAssert.Contains("still running", second.Exception.GetBaseException().Message);

            // The first one fails for its own reason (missing file), not because of the second.
            Assert.IsInstanceOf<FileNotFoundException>(first.Exception.GetBaseException());
            Assert.IsFalse(SaveManager.IsBusy);
        }

        [UnityTest]
        public IEnumerator AfterAFailedOperation_NextOperationCanStart()
        {
            LogAssert.ignoreFailingMessages = true;

            Task first = SaveManager.LoadGameFromFileAsync(MissingFile());
            yield return new WaitUntil(() => first.IsCompleted);

            Task second = SaveManager.LoadGameFromFileAsync(MissingFile());
            yield return new WaitUntil(() => second.IsCompleted);

            // Both fail because the file is missing; neither is rejected as "busy".
            Assert.IsInstanceOf<FileNotFoundException>(second.Exception.GetBaseException());
        }
    }
}
