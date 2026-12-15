namespace QuietNoize.SaveKit.Tests
{
    using NUnit.Framework;
    using QuietNoize.SaveKit.Internal.Identity;
    using QuietNoize.SaveKit.Internal.Data;
    using QuietNoize.SaveKit.Internal.IO;
    using QuietNoize.SaveKit.Internal.Serialization;
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.RegularExpressions;
    using System.Threading.Tasks;
    using UnityEngine;
    using UnityEngine.TestTools;

    /// <summary>
    /// Saving the game to a file and listing the saves in a folder.
    /// </summary>
    internal sealed class SaveManagerFileTests
    {
        private string m_directory;

        [SetUp]
        public void SetUp()
        {
            m_directory = Path.Combine(
                Path.GetTempPath(),
                "SaveKitTests_" + Guid.NewGuid().ToString("N")
            );

            Directory.CreateDirectory(m_directory);
        }

        [TearDown]
        public void TearDown()
        {
            LogAssert.ignoreFailingMessages = false;

            if (Directory.Exists(m_directory))
                Directory.Delete(m_directory, true);
        }

        private string PathFor(string fileName)
        {
            return Path.Combine(m_directory, fileName);
        }

        private static GameSnapshot SnapshotOf(string sceneName)
        {
            return new GameSnapshot(
                new[] { sceneName },
                new[] { new SceneSnapshot(sceneName, Array.Empty<GameObjectSnapshot>()) },
                null
            );
        }

        private void WriteSave(string fileName, string sceneName, bool compress = false)
        {
            SaveFileIO.Write(
                JsonSaveSerializer.ToJson(SnapshotOf(sceneName)),
                PathFor(fileName),
                compress
            );
        }

        private static string[] FirstScenes(IEnumerable<SaveInfo> snapshots)
        {
            return snapshots.Select(snapshot => snapshot.ActiveScenes[0]).ToArray();
        }

        // ---- Saving ----------------------------------------------------------------

        [UnityTest]
        public IEnumerator SaveGameToFile_WritesSaveWithGameInfoAndMetadata_AndRaisesEvents()
        {
            string path = PathFor("slot1.json");
            var metadata = new TestSaveMetadata { Title = "Chapter 1", PlaytimeSeconds = 3600 };

            using (var events = new SaveManagerEventLog())
            {
                Task task = SaveManager.SaveGameToFileAsync(path, null, false, metadata);
                yield return new WaitUntil(() => task.IsCompleted);

                Assert.IsFalse(task.IsFaulted, task.Exception?.ToString());

                Assert.AreEqual(1, events.SaveStarted, "OnSaveStarted");
                Assert.AreEqual(1, events.SaveSucceeded, "OnSaveSucceeded");
                Assert.AreEqual(1, events.SaveCompleted, "OnSaveCompleted");
                Assert.AreEqual(0, events.SaveFailed, "OnSaveFailed");
                Assert.IsFalse(SaveManager.IsBusy);
            }

            Assert.IsTrue(File.Exists(path));

            SaveInfo[] saves = SaveManager.GetAllSavesFromDirectory(m_directory);
            Assert.AreEqual(1, saves.Length);

            SaveInfo saved = saves[0];
            Assert.AreEqual("slot1", saved.SaveTitle);
            Assert.AreEqual(path, saved.FilePath);
            Assert.AreEqual(GameIdentity.Version, saved.GameVersion);
            Assert.AreEqual(GameIdentity.Identifier, saved.GameIdentifier);
            Assert.AreEqual(GameIdentity.Developer, saved.GameDeveloper);
            Assert.AreEqual(GameIdentity.Name, saved.GameName);
            Assert.IsNotEmpty(saved.ActiveScenes, "The scene the test runs in must be recorded.");

            Assert.IsTrue(saved.TryGetMetadata(out TestSaveMetadata restored));
            Assert.AreEqual("Chapter 1", restored.Title);
            Assert.AreEqual(3600, restored.PlaytimeSeconds);
        }

        [UnityTest]
        public IEnumerator SaveGameToFile_Compressed_WritesGZip_AndCanStillBeListed()
        {
            string path = PathFor("slot1.json");

            Task task = SaveManager.SaveGameToFileAsync(path, true);
            yield return new WaitUntil(() => task.IsCompleted);
            Assert.IsFalse(task.IsFaulted, task.Exception?.ToString());

            byte[] rawBytes = File.ReadAllBytes(path);
            Assert.GreaterOrEqual(rawBytes.Length, 2);
            Assert.AreEqual(0x1F, rawBytes[0]);
            Assert.AreEqual(0x8B, rawBytes[1]);

            Assert.AreEqual(1, SaveManager.GetAllSavesFromDirectory(m_directory).Length);
        }

        [UnityTest]
        public IEnumerator SaveGameToFile_WithEmptyPath_FaultsTheTask_RaisesFailedAndCompleted()
        {
            LogAssert.ignoreFailingMessages = true;

            using (var events = new SaveManagerEventLog())
            {
                Task task = SaveManager.SaveGameToFileAsync(string.Empty, null, false, null);
                yield return new WaitUntil(() => task.IsCompleted);

                Assert.IsTrue(task.IsFaulted);
                Assert.IsInstanceOf<ArgumentException>(task.Exception.GetBaseException());

                Assert.AreEqual(1, events.SaveStarted, "OnSaveStarted");
                Assert.AreEqual(1, events.SaveFailed, "OnSaveFailed");
                Assert.AreSame(task.Exception.GetBaseException(), events.LastSaveFailure);
                Assert.AreEqual(1, events.SaveCompleted, "OnSaveCompleted must also fire when saving fails.");
                Assert.AreEqual(0, events.SaveSucceeded, "OnSaveSucceeded");
                Assert.IsFalse(SaveManager.IsBusy, "SaveManager must not stay busy after a failure.");
            }
        }

        // ---- Listing saves (synchronous) -------------------------------------------

        [Test]
        public void GetAllSavesFromDirectory_ReadsPlainAndCompressedSaves()
        {
            WriteSave("a.json", "SceneA");
            WriteSave("b.json", "SceneB", compress: true);

            SaveInfo[] saves = SaveManager.GetAllSavesFromDirectory(m_directory);

            CollectionAssert.AreEquivalent(new[] { "SceneA", "SceneB" }, FirstScenes(saves));
            Assert.IsFalse(SaveManager.IsBusy);
        }

        [Test]
        public void GetAllSavesFromDirectory_IgnoresTempAndBackupFiles()
        {
            WriteSave("a.json", "SceneA");

            // What an interrupted or repeated save leaves behind next to the real save.
            File.Copy(PathFor("a.json"), PathFor("a.json.bak"));
            File.Copy(PathFor("a.json"), PathFor("a.json.tmp"));

            SaveInfo[] saves = SaveManager.GetAllSavesFromDirectory(m_directory);

            Assert.AreEqual(1, saves.Length);
        }

        [Test]
        public void GetAllSavesFromDirectory_MissingDirectory_ReturnsEmptyAndWarns()
        {
            LogAssert.Expect(LogType.Warning, new Regex("Directory not found"));

            SaveInfo[] saves = SaveManager.GetAllSavesFromDirectory(PathFor("no_such_folder"));

            Assert.IsEmpty(saves);
        }

        [Test]
        public void GetAllSavesFromDirectory_SkipsCorruptFile_AndStillReturnsTheRest()
        {
            WriteSave("good.json", "SceneA");
            File.WriteAllText(PathFor("broken.json"), "{ this is not json");

            LogAssert.Expect(LogType.Warning, new Regex("Failed to deserialize snapshot"));

            SaveInfo[] saves = SaveManager.GetAllSavesFromDirectory(m_directory);

            CollectionAssert.AreEqual(new[] { "SceneA" }, FirstScenes(saves));
        }

        [Test]
        public void GetAllSavesFromDirectory_SkipsForeignGameSaves_AndStillReturnsCurrentGame()
        {
            WriteSave("mine.json", "SceneA");
            SaveFileIO.Write(
                "{\"m_gameIdentifier\":\"com.other.game\",\"m_gameVersion\":\"1.0\",\"m_activeScenes\":[\"SceneOther\"],\"m_sceneSnapshots\":[]}",
                PathFor("foreign.json"),
                compress: false
            );

            LogAssert.Expect(LogType.Warning, new Regex("belongs to a different game"));

            SaveInfo[] saves = SaveManager.GetAllSavesFromDirectory(m_directory);

            CollectionAssert.AreEqual(new[] { "SceneA" }, FirstScenes(saves));
        }

        // ---- Listing saves (asynchronous) ------------------------------------------

        [UnityTest]
        public IEnumerator GetAllSavesFromDirectoryAsync_ReturnsSaves_RaisesEvents_AndReportsProgress()
        {
            WriteSave("a.json", "SceneA");
            WriteSave("b.json", "SceneB", compress: true);
            WriteSave("a.json.bak", "SceneOld");

            var progress = new List<float>();

            using (var events = new SaveManagerEventLog())
            {
                Task<SaveInfo[]> task = SaveManager.GetAllSavesFromDirectoryAsync(
                    m_directory,
                    progress.Add
                );
                yield return new WaitUntil(() => task.IsCompleted);

                Assert.IsFalse(task.IsFaulted, task.Exception?.ToString());
                CollectionAssert.AreEquivalent(new[] { "SceneA", "SceneB" }, FirstScenes(task.Result));

                Assert.AreEqual(1, events.SnapshotsStarted, "OnGetAllSavesFromDirectoryStarted");
                Assert.AreEqual(1, events.SnapshotsSucceeded, "OnGetAllSavesFromDirectorySucceeded");
                Assert.AreEqual(1, events.SnapshotsCompleted, "OnGetAllSavesFromDirectoryCompleted");
                Assert.AreEqual(0, events.SnapshotsFailed, "OnGetAllSavesFromDirectoryFailed");
                Assert.IsFalse(SaveManager.IsBusy);
            }

            Assert.AreEqual(0f, progress.First(), "Progress starts at zero.");
            Assert.AreEqual(1f, progress.Last(), "Progress ends at one.");
            CollectionAssert.AreEqual(progress.OrderBy(value => value).ToArray(), progress.ToArray());
        }

        [UnityTest]
        public IEnumerator GetAllSavesFromDirectoryAsync_MissingDirectory_ReturnsEmptyAndWarns()
        {
            LogAssert.Expect(LogType.Warning, new Regex("Directory not found"));

            Task<SaveInfo[]> task = SaveManager.GetAllSavesFromDirectoryAsync(PathFor("no_such_folder"));
            yield return new WaitUntil(() => task.IsCompleted);

            Assert.IsFalse(task.IsFaulted, task.Exception?.ToString());
            Assert.IsEmpty(task.Result);
        }

        [UnityTest]
        public IEnumerator GetAllSavesFromDirectoryAsync_SkipsForeignGameSaves_AndStillReturnsCurrentGame()
        {
            WriteSave("mine.json", "SceneA");
            SaveFileIO.Write(
                "{\"m_gameIdentifier\":\"com.other.game\",\"m_gameVersion\":\"1.0\",\"m_activeScenes\":[\"SceneOther\"],\"m_sceneSnapshots\":[]}",
                PathFor("foreign.json"),
                compress: false
            );

            LogAssert.Expect(LogType.Warning, new Regex("belongs to a different game"));

            Task<SaveInfo[]> task = SaveManager.GetAllSavesFromDirectoryAsync(m_directory);
            yield return new WaitUntil(() => task.IsCompleted);

            Assert.IsFalse(task.IsFaulted, task.Exception?.ToString());
            CollectionAssert.AreEqual(new[] { "SceneA" }, FirstScenes(task.Result));
        }

        // ---- Deleting saves (synchronous) ------------------------------------------

        [Test]
        public void DeleteSaveFromPath_RemovesSaveAndBackup_AndRaisesEvents()
        {
            string path = PathFor("delete_sync.json");
            WriteSave("delete_sync.json", "SceneA");
            WriteSave("delete_sync.json", "SceneB");

            using (var events = new SaveManagerEventLog())
            {
                SaveManager.DeleteSaveFromPath(path);

                Assert.IsFalse(File.Exists(path));
                Assert.IsFalse(File.Exists(path + ".bak"));
                Assert.AreEqual(1, events.DeleteStarted, "OnDeleteStarted");
                Assert.AreEqual(1, events.DeleteSucceeded, "OnDeleteSucceeded");
                Assert.AreEqual(1, events.DeleteCompleted, "OnDeleteCompleted");
                Assert.AreEqual(0, events.DeleteFailed, "OnDeleteFailed");
                Assert.IsFalse(SaveManager.IsBusy);
            }
        }

        [Test]
        public void DeleteSave_RemovesSaveFromSaveInfo_AndRaisesEvents()
        {
            WriteSave("slot_info.json", "SceneA");
            SaveInfo[] saves = SaveManager.GetAllSavesFromDirectory(m_directory);
            Assert.AreEqual(1, saves.Length);

            using (var events = new SaveManagerEventLog())
            {
                SaveManager.DeleteSave(saves[0]);

                Assert.IsFalse(File.Exists(saves[0].FilePath));
                Assert.AreEqual(1, events.DeleteStarted);
                Assert.AreEqual(1, events.DeleteSucceeded);
                Assert.AreEqual(1, events.DeleteCompleted);
                Assert.AreEqual(0, events.DeleteFailed);
            }
        }

        [Test]
        public void DeleteSaveFromPath_InvalidPath_RaisesFailedAndCompletedEvents()
        {
            LogAssert.ignoreFailingMessages = true;

            try
            {
                using (var events = new SaveManagerEventLog())
                {
                    Assert.Throws<ArgumentException>(() => SaveManager.DeleteSaveFromPath(""));

                    Assert.AreEqual(1, events.DeleteStarted);
                    Assert.AreEqual(0, events.DeleteSucceeded);
                    Assert.AreEqual(1, events.DeleteFailed);
                    Assert.AreEqual(1, events.DeleteCompleted);
                    Assert.IsFalse(SaveManager.IsBusy);
                }
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }
        }

        // ---- Deleting saves (asynchronous) -----------------------------------------

        [UnityTest]
        public IEnumerator DeleteSaveFromPathAsync_RemovesSaveAndBackup_AndRaisesEvents()
        {
            string path = PathFor("delete_async.json");
            WriteSave("delete_async.json", "SceneA");
            WriteSave("delete_async.json", "SceneB");

            using (var events = new SaveManagerEventLog())
            {
                Task task = SaveManager.DeleteSaveFromPathAsync(path);
                yield return new WaitUntil(() => task.IsCompleted);

                Assert.IsFalse(task.IsFaulted, task.Exception?.ToString());
                Assert.IsFalse(File.Exists(path));
                Assert.IsFalse(File.Exists(path + ".bak"));
                Assert.AreEqual(1, events.DeleteStarted, "OnDeleteStarted");
                Assert.AreEqual(1, events.DeleteSucceeded, "OnDeleteSucceeded");
                Assert.AreEqual(1, events.DeleteCompleted, "OnDeleteCompleted");
                Assert.AreEqual(0, events.DeleteFailed, "OnDeleteFailed");
                Assert.IsFalse(SaveManager.IsBusy);
            }
        }

        [UnityTest]
        public IEnumerator DeleteSaveAsync_RemovesSaveFromSaveInfo_AndRaisesEvents()
        {
            WriteSave("slot_info_async.json", "SceneA");
            SaveInfo[] saves = SaveManager.GetAllSavesFromDirectory(m_directory);
            Assert.AreEqual(1, saves.Length);

            using (var events = new SaveManagerEventLog())
            {
                Task task = SaveManager.DeleteSaveAsync(saves[0]);
                yield return new WaitUntil(() => task.IsCompleted);

                Assert.IsFalse(task.IsFaulted, task.Exception?.ToString());
                Assert.IsFalse(File.Exists(saves[0].FilePath));
                Assert.AreEqual(1, events.DeleteStarted);
                Assert.AreEqual(1, events.DeleteSucceeded);
                Assert.AreEqual(1, events.DeleteCompleted);
                Assert.AreEqual(0, events.DeleteFailed);
            }
        }
    }
}
