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
                        'm_prefabPath': 'Prefabs/Chest',
                        'm_order': 3,
                        'm_componentSnapshots': []
                    },
                    {
                        'm_name': '',
                        'm_id': 'Door',
                        'm_isDestroyed': true,
                        'm_isEnabled': false,
                        'm_prefabPath': '',
                        'm_order': 0,
                        'm_componentSnapshots': []
                    }
                ]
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
            Assert.AreEqual("Prefabs/Chest", chest.PrefabPath);
            Assert.AreEqual(3, chest.Order);

            GameObjectSnapshot door = scene.GameObjectSnapshots[1];
            Assert.AreEqual("Door", door.Id);
            Assert.IsTrue(door.IsDestroyed);
            Assert.IsFalse(door.IsEnabled);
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
            // A save written before m_order and m_prefabPath existed must still load.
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
            Assert.That(old.PrefabPath, Is.Null.Or.Empty);
        }
    }
}
