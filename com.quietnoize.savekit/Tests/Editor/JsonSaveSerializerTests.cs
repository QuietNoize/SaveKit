namespace QuietNoize.SaveKit.Tests
{
    using NUnit.Framework;
    using QuietNoize.SaveKit.Data;
    using QuietNoize.SaveKit.Internal.Data;
    using QuietNoize.SaveKit.Internal.Serialization;
    using System;

    internal sealed class JsonSaveSerializerTests
    {
        private static GameSnapshot Sample()
        {
            return new GameSnapshot(
                "test_save",
                new[] { "Level1" },
                new[] { new SceneSnapshot("Level1", Array.Empty<GameObjectSnapshot>()) },
                null
            );
        }

        [Test]
        public void ToJson_Null_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => JsonSaveSerializer.ToJson<string>(null));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void FromJson_EmptyInput_Throws(string json)
        {
            Assert.Throws<ArgumentException>(() => JsonSaveSerializer.FromJson<GameSnapshot>(json));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void TryFromJson_EmptyInput_ReturnsFalse(string json)
        {
            Assert.IsFalse(JsonSaveSerializer.TryFromJson<GameSnapshot>(json, out _));
        }

        [Test]
        public void TryFromJson_MalformedJson_ReturnsFalse()
        {
            Assert.IsFalse(JsonSaveSerializer.TryFromJson<GameSnapshot>("{ this is not json", out _));
        }

        [Test]
        public void TryFromJson_ValidJson_ReturnsSnapshot()
        {
            string json = JsonSaveSerializer.ToJson(Sample());

            Assert.IsTrue(JsonSaveSerializer.TryFromJson(json, out GameSnapshot restored));
            CollectionAssert.AreEqual(new[] { "Level1" }, restored.ActiveScenes);
        }

        [Test]
        public void ToJson_PrettyPrint_ProducesMultipleLines()
        {
            string pretty = JsonSaveSerializer.ToJson(Sample(), true);
            string compact = JsonSaveSerializer.ToJson(Sample(), false);

            StringAssert.Contains("\n", pretty);
            Assert.IsFalse(compact.Contains("\n"));
            Assert.Less(compact.Length, pretty.Length);
        }

        [Test]
        public void RoundTrip_KeepsSceneNames()
        {
            string json = JsonSaveSerializer.ToJson(Sample());

            GameSnapshot restored = JsonSaveSerializer.FromJson<GameSnapshot>(json);

            CollectionAssert.AreEqual(new[] { "Level1" }, restored.ActiveScenes);
            Assert.AreEqual("Level1", restored.SceneSnapshots[0].Name);
        }
    }
}
