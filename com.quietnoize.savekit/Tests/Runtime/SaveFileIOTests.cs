namespace QuietNoize.SaveKit.Tests
{
    using NUnit.Framework;
    using QuietNoize.SaveKit.Internal.IO;
    using System;
    using System.Collections;
    using System.IO;
    using System.Text;
    using System.Text.RegularExpressions;
    using System.Threading.Tasks;
    using UnityEngine;
    using UnityEngine.TestTools;

    internal sealed class SaveFileIOTests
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
            if (Directory.Exists(m_directory))
                Directory.Delete(m_directory, true);
        }

        private string PathFor(string fileName)
        {
            return Path.Combine(m_directory, fileName);
        }

        // ---- Synchronous -----------------------------------------------------------

        [Test]
        public void WriteThenRead_ReturnsSameContent()
        {
            string path = PathFor("slot1.json");
            const string content = "{\"name\":\"Привет, мир\",\"n\":1}";

            SaveFileIO.Write(content, path, compress: false);

            Assert.AreEqual(content, SaveFileIO.Read(path));
        }

        [Test]
        public void WriteCompressedThenRead_ReturnsSameContentAndWritesGZip()
        {
            string path = PathFor("slot1_compressed.json");
            string content = "{\"data\":\"" + new string('a', 5000) + "\"}";

            SaveFileIO.Write(content, path, compress: true);

            byte[] rawBytes = File.ReadAllBytes(path);
            Assert.GreaterOrEqual(rawBytes.Length, 2);
            Assert.AreEqual(0x1F, rawBytes[0]);
            Assert.AreEqual(0x8B, rawBytes[1]);
            Assert.Less(rawBytes.Length, Encoding.UTF8.GetByteCount(content));
            Assert.AreEqual(content, SaveFileIO.Read(path));
        }

        [Test]
        public void Write_OverExistingLongerFile_LeavesNoOldTail()
        {
            string path = PathFor("slot1.json");

            SaveFileIO.Write(new string('x', 5000), path, compress: false);
            SaveFileIO.Write("short", path, compress: false);

            Assert.AreEqual("short", SaveFileIO.Read(path));
        }

        [Test]
        public void Write_LeavesOnlyTheTargetFile()
        {
            // Guards atomic write (temp file + replace): no temp or backup
            // files may be left lying around after the first save.
            string path = PathFor("slot1.json");

            SaveFileIO.Write("content", path, compress: false);

            string[] files = Directory.GetFiles(m_directory);

            Assert.AreEqual(1, files.Length, string.Join(", ", files));
            Assert.AreEqual(path, files[0]);
        }

        [Test]
        public void Read_MissingFile_LogsWarningAndReturnsNull()
        {
            LogAssert.Expect(LogType.Warning, new Regex(@"\[SaveFileIO\] File not found"));

            string result = SaveFileIO.Read(PathFor("missing.json"));

            Assert.IsNull(result);
        }

        [Test]
        public void Write_ToMissingDirectory_CreatesDirectoryAndWrites()
        {
            string path = Path.Combine(m_directory, "no_such_folder", "slot1.json");

            SaveFileIO.Write("x", path, compress: false);

            Assert.IsTrue(File.Exists(path));
            Assert.AreEqual("x", SaveFileIO.Read(path));
        }

        // ---- Asynchronous ----------------------------------------------------------

        [UnityTest]
        public IEnumerator WriteAsyncThenReadAsync_ReturnsSameContent()
        {
            string path = PathFor("slot2.json");
            string content = new string('я', 200000);

            Task write = SaveFileIO.WriteAsync(content, path, compress: false);
            yield return new WaitUntil(() => write.IsCompleted);
            Assert.IsFalse(write.IsFaulted, write.Exception?.ToString());

            Task<string> read = SaveFileIO.ReadAsync(path);
            yield return new WaitUntil(() => read.IsCompleted);
            Assert.IsFalse(read.IsFaulted, read.Exception?.ToString());

            Assert.AreEqual(content, read.Result);
        }

        [UnityTest]
        public IEnumerator WriteAsyncCompressedThenReadAsync_ReturnsSameContent()
        {
            string path = PathFor("slot2_compressed.json");
            string content = new string('я', 200000);

            Task write = SaveFileIO.WriteAsync(content, path, compress: true);
            yield return new WaitUntil(() => write.IsCompleted);
            Assert.IsFalse(write.IsFaulted, write.Exception?.ToString());

            byte[] rawBytes = File.ReadAllBytes(path);
            Assert.GreaterOrEqual(rawBytes.Length, 2);
            Assert.AreEqual(0x1F, rawBytes[0]);
            Assert.AreEqual(0x8B, rawBytes[1]);

            Task<string> read = SaveFileIO.ReadAsync(path);
            yield return new WaitUntil(() => read.IsCompleted);
            Assert.IsFalse(read.IsFaulted, read.Exception?.ToString());

            Assert.AreEqual(content, read.Result);
        }

        [UnityTest]
        public IEnumerator ReadAsync_MissingFile_LogsWarningAndReturnsNull()
        {
            LogAssert.Expect(LogType.Warning, new Regex(@"\[SaveFileIO\] File not found"));

            Task<string> read = SaveFileIO.ReadAsync(PathFor("missing.json"));
            yield return new WaitUntil(() => read.IsCompleted);

            Assert.IsFalse(read.IsFaulted, read.Exception?.ToString());
            Assert.IsNull(read.Result);
        }
    }
}