namespace QuietNoize.SaveKit.Tests
{
    using NUnit.Framework;
    using QuietNoize.SaveKit.Internal.IO;
    using System.IO.Compression;
    using System.Text;

    internal sealed class SaveCompressionTests
    {
        [Test]
        public void Compress_ProducesGZipMagicHeader()
        {
            byte[] compressed = SaveCompression.Compress("{\"health\":100}");

            Assert.IsNotNull(compressed);
            Assert.GreaterOrEqual(compressed.Length, 2);
            Assert.AreEqual(0x1F, compressed[0]);
            Assert.AreEqual(0x8B, compressed[1]);
        }

        [Test]
        public void CompressAndDecompress_RoundTripAsciiJson()
        {
            const string json = "{\"m_gameVersion\":\"1.0.0\",\"m_sceneSnapshots\":[]}";

            byte[] compressed = SaveCompression.Compress(json);
            string restored = SaveCompression.DecompressOrPlainText(compressed);

            Assert.AreEqual(json, restored);
        }

        [Test]
        public void CompressAndDecompress_RoundTripUtf8UnicodeAndEmoji()
        {
            const string json = "{\"name\":\"Герой — Игрок\",\"tag\":\"🛡️⚔️\"}";

            byte[] compressed = SaveCompression.Compress(json);
            string restored = SaveCompression.DecompressOrPlainText(compressed);

            Assert.AreEqual(json, restored);
        }

        [Test]
        public void CompressAndDecompress_EmptyString_ReturnsNullOrEmpty()
        {
            byte[] compressed = SaveCompression.Compress(string.Empty);
            string restored = SaveCompression.DecompressOrPlainText(compressed);

            Assert.IsTrue(string.IsNullOrEmpty(restored));
        }

        [TestCase(CompressionLevel.Optimal)]
        [TestCase(CompressionLevel.Fastest)]
        [TestCase(CompressionLevel.NoCompression)]
        public void CompressAndDecompress_AllCompressionLevels_RoundTrip(CompressionLevel level)
        {
            string json = new string('a', 4096);

            byte[] compressed = SaveCompression.Compress(json, level);
            string restored = SaveCompression.DecompressOrPlainText(compressed);

            Assert.AreEqual(json, restored);
        }

        [Test]
        public void Compress_LargeRepetitivePayload_ShrinksSignificantly()
        {
            string json = new string('x', 10000);
            byte[] raw = Encoding.UTF8.GetBytes(json);

            byte[] compressed = SaveCompression.Compress(json);

            Assert.Less(compressed.Length, raw.Length / 10);
        }

        [Test]
        public void DecompressOrPlainText_NullData_ReturnsNull()
        {
            Assert.IsNull(SaveCompression.DecompressOrPlainText(null));
        }

        [Test]
        public void DecompressOrPlainText_EmptyData_ReturnsNull()
        {
            Assert.IsNull(SaveCompression.DecompressOrPlainText(new byte[0]));
        }

        [Test]
        public void DecompressOrPlainText_PlainTextUtf8Bytes_ReturnsOriginalString()
        {
            const string json = "{\"plain\":true,\"title\":\"Сохранение\"}";
            byte[] plainBytes = Encoding.UTF8.GetBytes(json);

            string restored = SaveCompression.DecompressOrPlainText(plainBytes);

            Assert.AreEqual(json, restored);
        }

        [Test]
        public void DecompressOrPlainText_SingleBytePlainText_ReturnsSingleCharString()
        {
            byte[] singleByte = Encoding.UTF8.GetBytes("{");

            string restored = SaveCompression.DecompressOrPlainText(singleByte);

            Assert.AreEqual("{", restored);
        }
    }
}
