namespace QuietNoize.SaveKit.Tests
{
    using NUnit.Framework;
    using QuietNoize.SaveKit.Internal.Data;
    using QuietNoize.SaveKit.Internal.Serialization;

    /// <summary>
    /// Hand-written save files. They pin the JSON field names that are on players' disks.
    /// A failure here means a serialized field was renamed or removed and old saves would break.
    /// When the save format gets an explicit version, add a new fixture per version here.
    /// </summary>
    internal sealed class SaveFormatCompatibilityTests
    {
        // Single quotes are swapped for double quotes to keep the fixtures readable.
        private static string Json(string singleQuoted)
        {
            return singleQuoted.Replace('\'', '"');
        }

        private const string Version052Save = @"{
            'm_activeScenes': ['Level1', 'DontDestroyOnLoad'],
            'm_sceneSnapshots': [{
                'm_name': 'Level1',
                'm_gameObjectSnapshots': [
                    {
                        'm_name': 'Chest',
                        'm_id': 'Chest',
                        'm_isDestroyed': false,
                        'm_isEnabled': true,
                        'm_prefabGuid': 'Prefabs/Chest',
                        'm_order': 3,
                        'm_componentSnapshots': []
                    },
                    {
                        'm_name': '',
                        'm_id': 'Door',
                        'm_isDestroyed': true,
                        'm_isEnabled': false,
                        'm_prefabGuid': '',
                        'm_order': 0,
                        'm_componentSnapshots': []
                    }
                ]
            }]
        }";

        // A save that carries the game information used to validate it on load.
        private const string SaveWithGameInfo = @"{
            'm_gameVersion': '1.2.3',
            'm_gameIdentifier': 'com.example.game',
            'm_activeScenes': ['Level1'],
            'm_sceneSnapshots': [{
                'm_name': 'Level1',
                'm_gameObjectSnapshots': []
            }]
        }";

        [Test]
        public void Save_FromVersion052_CanStillBeRead()
        {
            GameSnapshot game = JsonSaveSerializer.FromJson<GameSnapshot>(Json(Version052Save));

            CollectionAssert.AreEqual(
                new[] { "Level1", "DontDestroyOnLoad" },
                game.ActiveScenes
            );

            SceneSnapshot scene = game.SceneSnapshots[0];
            Assert.AreEqual("Level1", scene.Name);
            Assert.AreEqual(2, scene.GameObjectSnapshots.Length);

            GameObjectSnapshot chest = scene.GameObjectSnapshots[0];
            Assert.AreEqual("Chest", chest.Name);
            Assert.AreEqual("Chest", chest.Id);
            Assert.IsFalse(chest.IsDestroyed);
            Assert.IsTrue(chest.IsEnabled);
            Assert.AreEqual("Prefabs/Chest", chest.PrefabGuid);
            Assert.AreEqual(3, chest.Order);

            GameObjectSnapshot door = scene.GameObjectSnapshots[1];
            Assert.AreEqual("Door", door.Id);
            Assert.IsTrue(door.IsDestroyed);
            Assert.IsFalse(door.IsEnabled);
        }

        [Test]
        public void Save_WithGameInfo_ExposesVersionAndIdentifier()
        {
            GameSnapshot game = JsonSaveSerializer.FromJson<GameSnapshot>(Json(SaveWithGameInfo));

            Assert.AreEqual("1.2.3", game.GameVersion);
            Assert.AreEqual("com.example.game", game.GameIdentifier);
            Assert.IsNull(game.Metadata);
            Assert.AreEqual("Level1", game.SceneSnapshots[0].Name);
        }

        [Test]
        public void Save_FromBeforeGameInfoWasStored_HasNoVersionOrIdentifier()
        {
            // SaveManager refuses to load such a save: with no identifier it cannot be
            // proven to belong to this game (see SaveManagerOperationTests).
            GameSnapshot game = JsonSaveSerializer.FromJson<GameSnapshot>(Json(Version052Save));

            Assert.That(game.GameVersion, Is.Null.Or.Empty);
            Assert.That(game.GameIdentifier, Is.Null.Or.Empty);
            Assert.IsNull(game.Metadata);
        }

        [Test]
        public void GameSnapshot_WritesGameInfoUnderStableFieldNames()
        {
            var game = new GameSnapshot(
                new[] { "Level1" },
                new[] { new SceneSnapshot("Level1", new GameObjectSnapshot[0]) },
                new TestSaveMetadata { Title = "Slot" }
            );

            string json = JsonSaveSerializer.ToJson(game, false);

            StringAssert.Contains("\"m_gameVersion\"", json);
            StringAssert.Contains("\"m_gameIdentifier\"", json);
            StringAssert.Contains("\"m_gameDeveloper\"", json);
            StringAssert.Contains("\"m_gameName\"", json);
            StringAssert.Contains("\"m_activeScenes\"", json);
            StringAssert.Contains("\"m_sceneSnapshots\"", json);
            StringAssert.Contains("\"m_metadata\"", json);
        }

        [Test]
        public void Save_WithUnknownExtraFields_StillLoads()
        {
            // A save written by a newer version that added fields must not crash an older reader.
            string json = Json(@"{
                'm_activeScenes': ['Level1'],
                'm_futureField': 123,
                'm_sceneSnapshots': [{
                    'm_name': 'Level1',
                    'm_somethingNew': 'x',
                    'm_gameObjectSnapshots': []
                }]
            }");

            GameSnapshot game = JsonSaveSerializer.FromJson<GameSnapshot>(json);

            Assert.AreEqual("Level1", game.SceneSnapshots[0].Name);
        }

        [Test]
        public void Save_MissingNewerFields_FallsBackToDefaults()
        {
            // A save written before m_order and m_prefabGuid existed must still load.
            string json = Json(@"{
                'm_activeScenes': ['Level1'],
                'm_sceneSnapshots': [{
                    'm_name': 'Level1',
                    'm_gameObjectSnapshots': [{
                        'm_name': 'Old',
                        'm_id': 'Old',
                        'm_isDestroyed': false,
                        'm_isEnabled': true,
                        'm_componentSnapshots': []
                    }]
                }]
            }");

            GameSnapshot game = JsonSaveSerializer.FromJson<GameSnapshot>(json);
            GameObjectSnapshot old = game.SceneSnapshots[0].GameObjectSnapshots[0];

            Assert.AreEqual("Old", old.Id);
            Assert.AreEqual(0, old.Order);
            Assert.That(old.PrefabGuid, Is.Null.Or.Empty);
        }

        [Test]
        public void Save_WithDeveloperAndName_ExposesThemInSaveInfo()
        {
            string json = Json(@"{
                'm_gameIdentifier': 'com.example.game',
                'm_gameDeveloper': 'Example Studio',
                'm_gameName': 'Example Quest',
                'm_gameVersion': '2.0.1',
                'm_activeScenes': ['Level1'],
                'm_sceneSnapshots': []
            }");

            GameSnapshot game = JsonSaveSerializer.FromJson<GameSnapshot>(json);
            SaveInfo info = game.ToSaveInfo("saves/autosave.json");

            Assert.AreEqual("autosave", info.SaveTitle);
            Assert.AreEqual("com.example.game", info.GameIdentifier);
            Assert.AreEqual("Example Studio", info.GameDeveloper);
            Assert.AreEqual("Example Quest", info.GameName);
            Assert.AreEqual("2.0.1", info.GameVersion);
        }
    }
}