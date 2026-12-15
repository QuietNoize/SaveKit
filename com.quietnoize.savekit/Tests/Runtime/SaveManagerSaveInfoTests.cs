namespace QuietNoize.SaveKit.Tests
{
    using NUnit.Framework;
    using QuietNoize.SaveKit.Internal.Data;
    using QuietNoize.SaveKit.Internal.Identity;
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
    /// Reading single-file and cross-game SaveInfo via SaveManager without loading scenes.
    /// </summary>
    internal sealed class SaveManagerSaveInfoTests
    {
        private const string OtherGameId = "com.quietnoize.othergame";
        private const string ThirdGameId = "com.quietnoize.thirdgame";

        private string m_directory;

        [SetUp]
        public void SetUp()
        {
            m_directory = Path.Combine(
                Path.GetTempPath(),
                "SaveKitSaveInfoTests_" + Guid.NewGuid().ToString("N")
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

        private static string BuildSaveJson(
            string gameIdentifier,
            string gameDeveloper,
            string gameName,
            string gameVersion,
            string[] activeScenes,
            object metadata = null)
        {
            var snapshot = new GameSnapshot(
                activeScenes,
                new[] { new SceneSnapshot(activeScenes[0], Array.Empty<GameObjectSnapshot>()) },
                metadata
            );

            string json = JsonSaveSerializer.ToJson(snapshot);

            if (!string.Equals(gameIdentifier, GameIdentity.Identifier, StringComparison.Ordinal))
                json = ReplaceJsonStringField(json, "m_gameIdentifier", gameIdentifier);

            if (!string.Equals(gameDeveloper, GameIdentity.Developer, StringComparison.Ordinal))
                json = ReplaceJsonStringField(json, "m_gameDeveloper", gameDeveloper);

            if (!string.Equals(gameName, GameIdentity.Name, StringComparison.Ordinal))
                json = ReplaceJsonStringField(json, "m_gameName", gameName);

            if (!string.Equals(gameVersion, GameIdentity.Version, StringComparison.Ordinal))
                json = ReplaceJsonStringField(json, "m_gameVersion", gameVersion);

            return json;
        }

        private static string ReplaceJsonStringField(string json, string fieldName, string newValue)
        {
            string pattern = "\"" + Regex.Escape(fieldName) + "\":\"[^\"]*\"";
            string replacement = "\"" + fieldName + "\":\"" + newValue + "\"";
            return Regex.Replace(json, pattern, replacement);
        }

        private string WriteSaveFile(
            string fileName,
            string gameIdentifier,
            string gameDeveloper,
            string gameName,
            string gameVersion,
            string[] activeScenes,
            object metadata = null,
            bool compress = false)
        {
            string path = PathFor(fileName);
            string json = BuildSaveJson(
                gameIdentifier,
                gameDeveloper,
                gameName,
                gameVersion,
                activeScenes,
                metadata
            );

            SaveFileIO.Write(json, path, compress);
            return path;
        }

        private string WriteCurrentGameSave(
            string fileName,
            object metadata = null,
            bool compress = false,
            params string[] activeScenes)
        {
            if (activeScenes == null || activeScenes.Length == 0)
                activeScenes = new[] { "Level1" };

            return WriteSaveFile(
                fileName,
                GameIdentity.Identifier,
                GameIdentity.Developer,
                GameIdentity.Name,
                GameIdentity.Version,
                activeScenes,
                metadata,
                compress
            );
        }

        // ---- GetSaveFromPath (synchronous) -----------------------------------------

        [TestCase(false)]
        [TestCase(true)]
        public void GetSaveFromPath_ValidSave_ReturnsSaveInfoAndRaisesNoDirectoryEvents(bool compress)
        {
            var metadata = new TestSaveMetadata { Title = "Slot 1", PlaytimeSeconds = 123 };
            string path = WriteCurrentGameSave("slot1.json", metadata, compress, "Level1", "UI");

            using (var events = new SaveManagerEventLog())
            {
                SaveInfo info = SaveManager.GetSaveFromPath(path);

                Assert.AreEqual("slot1", info.SaveTitle);
                Assert.AreEqual(path, info.FilePath);
                Assert.AreEqual(GameIdentity.Identifier, info.GameIdentifier);
                Assert.AreEqual(GameIdentity.Developer, info.GameDeveloper);
                Assert.AreEqual(GameIdentity.Name, info.GameName);
                Assert.AreEqual(GameIdentity.Version, info.GameVersion);
                CollectionAssert.AreEqual(new[] { "Level1", "UI" }, info.ActiveScenes);

                Assert.IsTrue(info.TryGetMetadata(out TestSaveMetadata restored));
                Assert.AreEqual("Slot 1", restored.Title);
                Assert.AreEqual(123, restored.PlaytimeSeconds);

                Assert.AreEqual(0, events.SnapshotsStarted);
                Assert.AreEqual(0, events.SnapshotsCompleted);
                Assert.AreEqual(0, events.SnapshotsSucceeded);
                Assert.AreEqual(0, events.SnapshotsFailed);
                Assert.IsFalse(SaveManager.IsBusy);
            }
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void GetSaveFromPath_InvalidPath_ThrowsArgumentException(string path)
        {
            LogAssert.ignoreFailingMessages = true;

            Assert.Throws<ArgumentException>(() => SaveManager.GetSaveFromPath(path));
            Assert.IsFalse(SaveManager.IsBusy);
        }

        [Test]
        public void GetSaveFromPath_MissingFile_ThrowsFileNotFoundException()
        {
            LogAssert.ignoreFailingMessages = true;

            Assert.Throws<FileNotFoundException>(() =>
                SaveManager.GetSaveFromPath(PathFor("does_not_exist.json")));
        }

        [Test]
        public void GetSaveFromPath_CorruptJson_ThrowsArgumentException()
        {
            LogAssert.ignoreFailingMessages = true;

            string path = PathFor("corrupt.json");
            File.WriteAllText(path, "{ invalid json");

            Assert.Throws<ArgumentException>(() => SaveManager.GetSaveFromPath(path));
        }

        [Test]
        public void GetSaveFromPath_ForeignGameSave_ThrowsInvalidOperationException()
        {
            LogAssert.ignoreFailingMessages = true;

            string path = WriteSaveFile(
                "foreign.json",
                OtherGameId,
                "Other Dev",
                "Other Game",
                "1.0.0",
                new[] { "Intro" }
            );

            var ex = Assert.Throws<InvalidOperationException>(() => SaveManager.GetSaveFromPath(path));
            StringAssert.Contains("different game", ex.Message);
        }

        [Test]
        public void GetSaveFromPath_LegacySaveWithoutIdentifier_ThrowsInvalidOperationException()
        {
            LogAssert.ignoreFailingMessages = true;

            string path = PathFor("legacy.json");
            File.WriteAllText(path, "{\"m_activeScenes\":[\"Level1\"],\"m_sceneSnapshots\":[]}");

            var ex = Assert.Throws<InvalidOperationException>(() => SaveManager.GetSaveFromPath(path));
            StringAssert.Contains("different game", ex.Message);
        }

        // ---- GetSaveFromPathAsync --------------------------------------------------

        [UnityTest]
        public IEnumerator GetSaveFromPathAsync_ValidSave_ReturnsSaveInfoAndRaisesNoDirectoryEvents()
        {
            var metadata = new TestSaveMetadata { Title = "Async Slot", PlaytimeSeconds = 456 };
            string path = WriteCurrentGameSave("async_slot.json", metadata, compress: true, "Hub");

            using (var events = new SaveManagerEventLog())
            {
                Task<SaveInfo> task = SaveManager.GetSaveFromPathAsync(path);
                yield return new WaitUntil(() => task.IsCompleted);

                Assert.IsFalse(task.IsFaulted, task.Exception?.ToString());
                SaveInfo info = task.Result;

                Assert.AreEqual("async_slot", info.SaveTitle);
                Assert.AreEqual(path, info.FilePath);
                Assert.AreEqual(GameIdentity.Identifier, info.GameIdentifier);
                Assert.IsTrue(info.TryGetMetadata(out TestSaveMetadata restored));
                Assert.AreEqual("Async Slot", restored.Title);
                Assert.AreEqual(456, restored.PlaytimeSeconds);

                Assert.AreEqual(0, events.SnapshotsStarted);
                Assert.AreEqual(0, events.SnapshotsCompleted);
                Assert.IsFalse(SaveManager.IsBusy);
            }
        }

        [UnityTest]
        public IEnumerator GetSaveFromPathAsync_MissingFile_FaultsWithFileNotFoundException()
        {
            LogAssert.ignoreFailingMessages = true;

            Task<SaveInfo> task = SaveManager.GetSaveFromPathAsync(PathFor("missing_async.json"));
            yield return new WaitUntil(() => task.IsCompleted);

            Assert.IsTrue(task.IsFaulted);
            Assert.IsInstanceOf<FileNotFoundException>(task.Exception.GetBaseException());
            Assert.IsFalse(SaveManager.IsBusy);
        }

        [UnityTest]
        public IEnumerator GetSaveFromPathAsync_ForeignGameSave_FaultsWithInvalidOperationException()
        {
            LogAssert.ignoreFailingMessages = true;

            string path = WriteSaveFile(
                "foreign_async.json",
                OtherGameId,
                "Other Dev",
                "Other Game",
                "1.0.0",
                new[] { "Intro" }
            );

            Task<SaveInfo> task = SaveManager.GetSaveFromPathAsync(path);
            yield return new WaitUntil(() => task.IsCompleted);

            Assert.IsTrue(task.IsFaulted);
            Assert.IsInstanceOf<InvalidOperationException>(task.Exception.GetBaseException());
            StringAssert.Contains("different game", task.Exception.GetBaseException().Message);
            Assert.IsFalse(SaveManager.IsBusy);
        }

        [UnityTest]
        public IEnumerator GetSaveFromPathAsync_WhileAnotherOperationIsRunning_IsRejected()
        {
            LogAssert.ignoreFailingMessages = true;

            string path = WriteCurrentGameSave("busy_check.json");

            Task first = SaveManager.GetSaveFromPathAsync(path);
            Task second = SaveManager.GetSaveFromPathAsync(path);

            yield return new WaitUntil(() => first.IsCompleted && second.IsCompleted);

            Assert.IsFalse(first.IsFaulted, first.Exception?.ToString());
            Assert.IsTrue(second.IsFaulted);
            Assert.IsInstanceOf<InvalidOperationException>(second.Exception.GetBaseException());
            StringAssert.Contains("still running", second.Exception.GetBaseException().Message);
            Assert.IsFalse(SaveManager.IsBusy);
        }

        // ---- GetOtherGameSaveFromPath (synchronous) --------------------------------

        [TestCase(false)]
        [TestCase(true)]
        public void GetOtherGameSaveFromPath_WithoutGameIdentifier_ReturnsSaveInfoAndMetadata(bool compress)
        {
            var metadata = new TestSaveMetadata { Title = "Prequel Finale", PlaytimeSeconds = 7200 };
            string path = WriteSaveFile(
                "prequel.json",
                OtherGameId,
                "QuietNoize Studio",
                "SaveKit Prequel",
                "1.4.0",
                new[] { "Finale", "Credits" },
                metadata,
                compress
            );

            using (var events = new SaveManagerEventLog())
            {
                SaveInfo info = SaveManager.GetOtherGameSaveFromPath(path);

                Assert.AreEqual("prequel", info.SaveTitle);
                Assert.AreEqual(path, info.FilePath);
                Assert.AreEqual(OtherGameId, info.GameIdentifier);
                Assert.AreEqual("QuietNoize Studio", info.GameDeveloper);
                Assert.AreEqual("SaveKit Prequel", info.GameName);
                Assert.AreEqual("1.4.0", info.GameVersion);
                CollectionAssert.AreEqual(new[] { "Finale", "Credits" }, info.ActiveScenes);

                Assert.IsTrue(info.TryGetMetadata(out TestSaveMetadata restored));
                Assert.AreEqual("Prequel Finale", restored.Title);
                Assert.AreEqual(7200, restored.PlaytimeSeconds);

                Assert.AreEqual(0, events.SnapshotsStarted);
                Assert.AreEqual(0, events.SnapshotsCompleted);
            }
        }

        [Test]
        public void GetOtherGameSaveFromPath_WithMatchingGameIdentifier_ReturnsSaveInfo()
        {
            string path = WriteSaveFile(
                "prequel_filtered.json",
                OtherGameId,
                "QuietNoize Studio",
                "SaveKit Prequel",
                "1.4.0",
                new[] { "Finale" }
            );

            SaveInfo info = SaveManager.GetOtherGameSaveFromPath(path, OtherGameId);

            Assert.AreEqual(OtherGameId, info.GameIdentifier);
            Assert.AreEqual("SaveKit Prequel", info.GameName);
        }

        [Test]
        public void GetOtherGameSaveFromPath_MetadataFromDifferentAssembly_StillRestoresByTypeName()
        {
            var metadata = new TestSaveMetadata { Title = "Cross Assembly", PlaytimeSeconds = 99 };
            string json = BuildSaveJson(
                OtherGameId,
                "Other Dev",
                "Other Game",
                "1.0.0",
                new[] { "Scene1" },
                metadata
            );

            json = json.Replace("QuietNoize.SaveKit.Tests.Runtime", "Some.Other.Game.Assembly");

            string path = PathFor("cross_asm.json");
            SaveFileIO.Write(json, path, compress: false);

            SaveInfo info = SaveManager.GetOtherGameSaveFromPath(path);

            Assert.IsTrue(info.TryGetMetadata(out TestSaveMetadata restored));
            Assert.AreEqual("Cross Assembly", restored.Title);
            Assert.AreEqual(99, restored.PlaytimeSeconds);
        }

        [Test]
        public void GetOtherGameSaveFromPath_UnknownMetadataType_WarnsReturnsNullMetadataAndKeepsSaveInfo()
        {
            var metadata = new TestSaveMetadata { Title = "Secret", PlaytimeSeconds = 10 };
            string json = BuildSaveJson(
                OtherGameId,
                "Other Dev",
                "Other Game",
                "2.1.0",
                new[] { "Stage1" },
                metadata
            );

            json = json.Replace("TestSaveMetadata", "MissingMetadataTypeFromOtherGame");

            string path = PathFor("unknown_meta.json");
            SaveFileIO.Write(json, path, compress: false);

            LogAssert.Expect(LogType.Warning, new Regex("metadata of the save.*could not be read"));

            SaveInfo info = SaveManager.GetOtherGameSaveFromPath(path);

            Assert.IsNull(info.Metadata);
            Assert.AreEqual(OtherGameId, info.GameIdentifier);
            Assert.AreEqual("Other Dev", info.GameDeveloper);
            Assert.AreEqual("Other Game", info.GameName);
            Assert.AreEqual("2.1.0", info.GameVersion);
            CollectionAssert.AreEqual(new[] { "Stage1" }, info.ActiveScenes);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void GetOtherGameSaveFromPath_InvalidPath_ThrowsArgumentException(string path)
        {
            LogAssert.ignoreFailingMessages = true;

            Assert.Throws<ArgumentException>(() =>
                SaveManager.GetOtherGameSaveFromPath(path));
        }

        [Test]
        public void GetOtherGameSaveFromPath_MissingFile_ThrowsFileNotFoundException()
        {
            LogAssert.ignoreFailingMessages = true;

            Assert.Throws<FileNotFoundException>(() =>
                SaveManager.GetOtherGameSaveFromPath(PathFor("missing_other.json")));
        }

        [Test]
        public void GetOtherGameSaveFromPath_WrongExplicitGameIdentifier_ThrowsInvalidOperationException()
        {
            LogAssert.ignoreFailingMessages = true;

            string path = WriteSaveFile(
                "third.json",
                ThirdGameId,
                "Third Dev",
                "Third Game",
                "1.0",
                new[] { "Level1" }
            );

            var ex = Assert.Throws<InvalidOperationException>(() =>
                SaveManager.GetOtherGameSaveFromPath(path, OtherGameId));
            StringAssert.Contains("different game", ex.Message);
        }

        // ---- GetOtherGameSaveFromPathAsync -----------------------------------------

        [UnityTest]
        public IEnumerator GetOtherGameSaveFromPathAsync_WithoutGameIdentifier_ReturnsSaveInfo()
        {
            var metadata = new TestSaveMetadata { Title = "Async Prequel", PlaytimeSeconds = 321 };
            string path = WriteSaveFile(
                "other_async.json",
                OtherGameId,
                "Other Dev",
                "Other Game",
                "1.2.0",
                new[] { "Act1" },
                metadata,
                compress: true
            );

            using (var events = new SaveManagerEventLog())
            {
                Task<SaveInfo> task = SaveManager.GetOtherGameSaveFromPathAsync(path);
                yield return new WaitUntil(() => task.IsCompleted);

                Assert.IsFalse(task.IsFaulted, task.Exception?.ToString());
                SaveInfo info = task.Result;

                Assert.AreEqual(OtherGameId, info.GameIdentifier);
                Assert.AreEqual("Other Dev", info.GameDeveloper);
                Assert.AreEqual("Other Game", info.GameName);
                Assert.AreEqual("1.2.0", info.GameVersion);
                Assert.IsTrue(info.TryGetMetadata(out TestSaveMetadata restored));
                Assert.AreEqual("Async Prequel", restored.Title);

                Assert.AreEqual(0, events.SnapshotsStarted);
                Assert.AreEqual(0, events.SnapshotsCompleted);
                Assert.IsFalse(SaveManager.IsBusy);
            }
        }

        [UnityTest]
        public IEnumerator GetOtherGameSaveFromPathAsync_WrongExplicitGameIdentifier_FaultsWithInvalidOperationException()
        {
            LogAssert.ignoreFailingMessages = true;

            string path = WriteCurrentGameSave("current_not_other.json");

            Task<SaveInfo> task = SaveManager.GetOtherGameSaveFromPathAsync(path, OtherGameId);
            yield return new WaitUntil(() => task.IsCompleted);

            Assert.IsTrue(task.IsFaulted);
            Assert.IsInstanceOf<InvalidOperationException>(task.Exception.GetBaseException());
            Assert.IsFalse(SaveManager.IsBusy);
        }

        [UnityTest]
        public IEnumerator GetOtherGameSaveFromPathAsync_WhileAnotherOperationIsRunning_IsRejected()
        {
            LogAssert.ignoreFailingMessages = true;

            string path = WriteSaveFile(
                "busy_other.json",
                OtherGameId,
                "Dev",
                "Game",
                "1.0",
                new[] { "Level1" }
            );

            Task first = SaveManager.GetOtherGameSaveFromPathAsync(path);
            Task second = SaveManager.GetOtherGameSaveFromPathAsync(path);

            yield return new WaitUntil(() => first.IsCompleted && second.IsCompleted);

            Assert.IsFalse(first.IsFaulted, first.Exception?.ToString());
            Assert.IsTrue(second.IsFaulted);
            Assert.IsInstanceOf<InvalidOperationException>(second.Exception.GetBaseException());
            StringAssert.Contains("still running", second.Exception.GetBaseException().Message);
            Assert.IsFalse(SaveManager.IsBusy);
        }

        // ---- GetAllSavesFromOtherGameDirectory (synchronous) -----------------------

        [Test]
        public void GetAllSavesFromOtherGameDirectory_WithoutGameIdentifier_ReturnsAllReadableSaves()
        {
            WriteSaveFile("other1.json", OtherGameId, "Dev", "Other", "1.0", new[] { "A" });
            WriteSaveFile("other2.json", ThirdGameId, "Dev3", "Third", "1.0", new[] { "B" }, compress: true);
            WriteSaveFile("other1.json.bak", OtherGameId, "Dev", "Other", "1.0", new[] { "OldBackup" });
            File.WriteAllText(PathFor("other3.json.tmp"), "half-written");

            WriteCurrentGameSave("mine.json", activeScenes: new[] { "Mine" });
            File.WriteAllText(PathFor("corrupt.json"), "{ bad json");

            LogAssert.ignoreFailingMessages = true;

            SaveInfo[] saves = SaveManager.GetAllSavesFromOtherGameDirectory(m_directory);

            CollectionAssert.AreEquivalent(
                new[] { "A", "B", "Mine" },
                saves.Select(save => save.ActiveScenes[0]).ToArray()
            );
        }

        [Test]
        public void GetAllSavesFromOtherGameDirectory_WithExplicitGameIdentifier_FiltersByGame()
        {
            WriteSaveFile("other1.json", OtherGameId, "Dev", "Other", "1.0", new[] { "A" });
            WriteSaveFile("other2.json", OtherGameId, "Dev", "Other", "1.0", new[] { "B" }, compress: true);
            WriteCurrentGameSave("mine.json", activeScenes: new[] { "Mine" });
            WriteSaveFile("third.json", ThirdGameId, "Dev3", "Third", "1.0", new[] { "Third" });

            LogAssert.ignoreFailingMessages = true;

            SaveInfo[] saves = SaveManager.GetAllSavesFromOtherGameDirectory(m_directory, OtherGameId);

            CollectionAssert.AreEquivalent(
                new[] { "A", "B" },
                saves.Select(save => save.ActiveScenes[0]).ToArray()
            );
        }

        [Test]
        public void GetAllSavesFromOtherGameDirectory_MissingDirectory_ReturnsEmptyAndWarns()
        {
            LogAssert.Expect(LogType.Warning, new Regex("Directory not found"));

            SaveInfo[] saves = SaveManager.GetAllSavesFromOtherGameDirectory(
                PathFor("no_such_dir")
            );

            Assert.IsEmpty(saves);
        }

        // ---- GetAllSavesFromOtherGameDirectoryAsync --------------------------------

        [UnityTest]
        public IEnumerator GetAllSavesFromOtherGameDirectoryAsync_WithoutGameIdentifier_ReturnsAllReadableSavesAndReportsProgress()
        {
            WriteSaveFile("other1.json", OtherGameId, "Dev", "Other", "1.0", new[] { "Scene1" });
            WriteSaveFile("other2.json", ThirdGameId, "Dev3", "Third", "1.0", new[] { "Scene2" }, compress: true);
            WriteCurrentGameSave("mine.json", activeScenes: new[] { "Mine" });

            var progress = new List<float>();

            using (var events = new SaveManagerEventLog())
            {
                Task<SaveInfo[]> task = SaveManager.GetAllSavesFromOtherGameDirectoryAsync(
                    m_directory,
                    progressHandler: progress.Add
                );
                yield return new WaitUntil(() => task.IsCompleted);

                Assert.IsFalse(task.IsFaulted, task.Exception?.ToString());
                CollectionAssert.AreEquivalent(
                    new[] { "Scene1", "Scene2", "Mine" },
                    task.Result.Select(save => save.ActiveScenes[0]).ToArray()
                );

                Assert.AreEqual(0, events.SnapshotsStarted);
                Assert.AreEqual(0, events.SnapshotsCompleted);
                Assert.AreEqual(0, events.SnapshotsSucceeded);
                Assert.AreEqual(0, events.SnapshotsFailed);
                Assert.IsFalse(SaveManager.IsBusy);
            }

            Assert.AreEqual(0f, progress.First(), "Progress starts at zero.");
            Assert.AreEqual(1f, progress.Last(), "Progress ends at one.");
            CollectionAssert.AreEqual(progress.OrderBy(value => value).ToArray(), progress.ToArray());
        }

        [UnityTest]
        public IEnumerator GetAllSavesFromOtherGameDirectoryAsync_WithExplicitGameIdentifier_FiltersByGame()
        {
            WriteSaveFile("other1.json", OtherGameId, "Dev", "Other", "1.0", new[] { "Scene1" });
            WriteSaveFile("other2.json", OtherGameId, "Dev", "Other", "1.0", new[] { "Scene2" }, compress: true);
            WriteCurrentGameSave("mine.json", activeScenes: new[] { "Mine" });

            LogAssert.ignoreFailingMessages = true;

            Task<SaveInfo[]> task = SaveManager.GetAllSavesFromOtherGameDirectoryAsync(
                m_directory,
                OtherGameId
            );
            yield return new WaitUntil(() => task.IsCompleted);

            Assert.IsFalse(task.IsFaulted, task.Exception?.ToString());
            CollectionAssert.AreEquivalent(
                new[] { "Scene1", "Scene2" },
                task.Result.Select(save => save.ActiveScenes[0]).ToArray()
            );
            Assert.IsFalse(SaveManager.IsBusy);
        }

        [UnityTest]
        public IEnumerator GetAllSavesFromOtherGameDirectoryAsync_MissingDirectory_ReturnsEmptyAndWarns()
        {
            LogAssert.Expect(LogType.Warning, new Regex("Directory not found"));

            Task<SaveInfo[]> task = SaveManager.GetAllSavesFromOtherGameDirectoryAsync(
                PathFor("missing_dir")
            );
            yield return new WaitUntil(() => task.IsCompleted);

            Assert.IsFalse(task.IsFaulted, task.Exception?.ToString());
            Assert.IsEmpty(task.Result);
            Assert.IsFalse(SaveManager.IsBusy);
        }
    }
}
