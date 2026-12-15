namespace QuietNoize.SaveKit.Tests
{
    using NUnit.Framework;
    using QuietNoize.SaveKit.Internal.Identity;
    using QuietNoize.SaveKit.Internal.Data;
    using QuietNoize.SaveKit.Internal.Serialization;
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading.Tasks;
    using UnityEngine;
    using UnityEngine.TestTools;

    /// <summary>
    /// Operation bookkeeping and load validation of SaveManager. None of these tests
    /// load a scene: they use a file that does not exist, or a save that is
    /// rejected before any scene work starts.
    /// </summary>
    internal sealed class SaveManagerOperationTests
    {
        private readonly List<string> m_tempFiles = new();

        private static string MissingFile()
        {
            return Path.Combine(
                Path.GetTempPath(),
                "SaveKitTests_missing_" + Guid.NewGuid().ToString("N") + ".json"
            );
        }

        private SaveInfo SaveInfoFromJson(string json)
        {
            string path = Path.Combine(
                Path.GetTempPath(),
                "SaveKitTests_" + Guid.NewGuid().ToString("N") + ".json"
            );

            File.WriteAllText(path, json);
            m_tempFiles.Add(path);

            return JsonSaveSerializer.FromJson<GameSnapshot>(json).ToSaveInfo(path);
        }

        /// <summary>
        /// Builds a save file and returns its SaveInfo, so the game identifier
        /// and version can be anything (the constructor always stamps the current ones).
        /// </summary>
        private SaveInfo SaveInfoFromSave(
            string gameIdentifier,
            string gameVersion,
            params string[] activeScenes)
        {
            string scenes = string.Join(",", activeScenes.Select(name => "\"" + name + "\""));

            string json =
                "{\"m_gameVersion\":\"" + gameVersion + "\"," +
                "\"m_gameIdentifier\":\"" + gameIdentifier + "\"," +
                "\"m_activeScenes\":[" + scenes + "]," +
                "\"m_sceneSnapshots\":[]}";

            return SaveInfoFromJson(json);
        }

        [TearDown]
        public void TearDown()
        {
            LogAssert.ignoreFailingMessages = false;

            foreach (string path in m_tempFiles)
            {
                if (File.Exists(path))
                    File.Delete(path);
            }

            m_tempFiles.Clear();
        }

        // ---- Loading from a file ---------------------------------------------------

        [UnityTest]
        public IEnumerator Load_MissingFile_FaultsTheTask_RaisesFailedAndCompleted_AndClearsBusy()
        {
            // SaveManager logs the failure as an error + exception on purpose.
            LogAssert.ignoreFailingMessages = true;

            using (var events = new SaveManagerEventLog())
            {
                Assert.IsFalse(SaveManager.IsBusy, "Another test left SaveManager busy.");

                Task task = SaveManager.LoadGameFromFileAsync(MissingFile());
                yield return new WaitUntil(() => task.IsCompleted);

                // A missing file is read as "no content", which is then rejected as empty JSON.
                Assert.IsTrue(task.IsFaulted);
                Assert.IsInstanceOf<ArgumentException>(task.Exception.GetBaseException());

                Assert.AreEqual(1, events.LoadStarted, "OnLoadStarted");
                Assert.AreEqual(1, events.LoadFailed, "OnLoadFailed");
                Assert.AreSame(task.Exception.GetBaseException(), events.LastLoadFailure);
                Assert.AreEqual(1, events.LoadCompleted, "OnLoadCompleted must also fire when loading fails.");
                Assert.AreEqual(0, events.LoadSucceeded, "OnLoadSucceeded");
                Assert.IsFalse(SaveManager.IsBusy, "SaveManager must not stay busy after a failure.");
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

            // The first one fails for its own reason (no usable content), not because of the second.
            Assert.IsInstanceOf<ArgumentException>(first.Exception.GetBaseException());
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

            // Both fail because the file is unusable; neither is rejected as "busy".
            Assert.IsInstanceOf<ArgumentException>(second.Exception.GetBaseException());
            StringAssert.DoesNotContain("still running", second.Exception.GetBaseException().Message);
        }

        // ---- Loading from a SaveInfo: which saves are accepted ---------------------

        [UnityTest]
        public IEnumerator LoadSave_FromAnotherGame_IsRejected()
        {
            LogAssert.ignoreFailingMessages = true;

            SaveInfo foreign = SaveInfoFromSave(
                "com.someone.else", Application.version, "Level1");

            using (var events = new SaveManagerEventLog())
            {
                Task task = SaveManager.LoadGameAsync(foreign);
                yield return new WaitUntil(() => task.IsCompleted);

                Assert.IsTrue(task.IsFaulted);
                Exception failure = task.Exception.GetBaseException();
                Assert.IsInstanceOf<InvalidOperationException>(failure);
                StringAssert.Contains("different game", failure.Message);

                Assert.AreEqual(1, events.LoadFailed, "OnLoadFailed");
                Assert.AreEqual(1, events.LoadCompleted, "OnLoadCompleted");
                Assert.AreEqual(0, events.LoadSucceeded, "OnLoadSucceeded");
                Assert.AreEqual(0, events.VersionMismatches, "The game is checked before the version.");
                Assert.IsFalse(SaveManager.IsBusy);
            }
        }

        [UnityTest]
        public IEnumerator LoadSave_FromAnotherGame_IsRejected_EvenWhenVersionMismatchIsIgnored()
        {
            LogAssert.ignoreFailingMessages = true;

            SaveInfo foreign = SaveInfoFromSave(
                "com.someone.else", Application.version, "Level1");

            Task task = SaveManager.LoadGameAsync(foreign, ignoreVersionMismatch: true);
            yield return new WaitUntil(() => task.IsCompleted);

            Assert.IsTrue(task.IsFaulted);
            StringAssert.Contains("different game", task.Exception.GetBaseException().Message);
        }

        [UnityTest]
        public IEnumerator LoadSave_WithoutGameIdentifier_IsRejected()
        {
            // Saves written before the identifier was stored cannot be proven to belong
            // to this game, so they are rejected the same way as a foreign save.
            LogAssert.ignoreFailingMessages = true;

            SaveInfo legacy = SaveInfoFromJson(
                "{\"m_activeScenes\":[\"Level1\"],\"m_sceneSnapshots\":[]}"
            );

            Task task = SaveManager.LoadGameAsync(legacy);
            yield return new WaitUntil(() => task.IsCompleted);

            Assert.IsTrue(task.IsFaulted);
            Assert.IsInstanceOf<InvalidOperationException>(task.Exception.GetBaseException());
            StringAssert.Contains("different game", task.Exception.GetBaseException().Message);
        }

        [UnityTest]
        public IEnumerator LoadSave_WithOtherVersion_IsRejected_AndRaisesVersionMismatch()
        {
            LogAssert.ignoreFailingMessages = true;

            string savedVersion = Application.version + "-saved";
            SaveInfo old = SaveInfoFromSave(GameIdentity.Identifier, savedVersion, "Level1");

            using (var events = new SaveManagerEventLog())
            {
                Task task = SaveManager.LoadGameAsync(old);
                yield return new WaitUntil(() => task.IsCompleted);

                Assert.IsTrue(task.IsFaulted);
                Exception failure = task.Exception.GetBaseException();
                Assert.IsInstanceOf<InvalidOperationException>(failure);
                StringAssert.Contains("version mismatch", failure.Message);

                Assert.AreEqual(1, events.VersionMismatches, "OnVersionMismatch");
                Assert.AreEqual(savedVersion, events.MismatchSavedVersion);
                Assert.AreEqual(GameIdentity.Version, events.MismatchCurrentVersion);
                Assert.AreEqual(1, events.LoadFailed, "OnLoadFailed");
                Assert.AreEqual(1, events.LoadCompleted, "OnLoadCompleted");
                Assert.IsFalse(SaveManager.IsBusy);
            }
        }

        [UnityTest]
        public IEnumerator LoadSave_WithOtherVersion_CanBeLoadedWhenMismatchIsIgnored()
        {
            LogAssert.ignoreFailingMessages = true;

            // No active scenes: once the version check is passed, SceneLoader refuses the
            // empty scene list. That keeps the test away from real scene loading while
            // still proving the version check was skipped (the failure is an
            // ArgumentException from SceneLoader, not the InvalidOperationException of the check).
            SaveInfo old = SaveInfoFromSave(
                GameIdentity.Identifier, Application.version + "-saved");

            using (var events = new SaveManagerEventLog())
            {
                Task task = SaveManager.LoadGameAsync(old, ignoreVersionMismatch: true);
                yield return new WaitUntil(() => task.IsCompleted);

                Assert.IsTrue(task.IsFaulted);
                Exception failure = task.Exception.GetBaseException();
                Assert.IsInstanceOf<ArgumentException>(failure);
                StringAssert.DoesNotContain("version mismatch", failure.Message);

                Assert.AreEqual(0, events.VersionMismatches, "OnVersionMismatch must not fire when ignored.");
            }
        }
    }
}
