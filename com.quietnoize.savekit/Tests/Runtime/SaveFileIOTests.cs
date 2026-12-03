namespace QuietNoize.SaveKit.Tests
{
    using NUnit.Framework;
    using QuietNoize.SaveKit.Internal.IO;
    using System;
    using System.Collections;
    using System.IO;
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

            SaveFileIO.Write(content, path);

            Assert.AreEqual(content, SaveFileIO.Read(path));
        }

        [Test]
        public void Write_OverExistingLongerFile_LeavesNoOldTail()
        {
            string path = PathFor("slot1.json");

            SaveFileIO.Write(new string('x', 5000), path);
            SaveFileIO.Write("short", path);

            Assert.AreEqual("short", SaveFileIO.Read(path));
        }

        [Test]
        public void Write_LeavesOnlyTheTargetFile()
        {
            // Guards a future atomic write (temp file + replace): no temp or backup
            // files may be left lying around after a successful save.
            string path = PathFor("slot1.json");

            SaveFileIO.Write("content", path);

            string[] files = Directory.GetFiles(m_directory);

            Assert.AreEqual(1, files.Length, string.Join(", ", files));
            Assert.AreEqual(path, files[0]);
        }

        [Test]
        public void Read_MissingFile_Throws()
        {
            Assert.Throws<FileNotFoundException>(() => SaveFileIO.Read(PathFor("missing.json")));
        }

        [Test]
        public void Write_ToMissingDirectory_Throws()
        {
            string path = Path.Combine(m_directory, "no_such_folder", "slot1.json");

            Assert.Throws<DirectoryNotFoundException>(() => SaveFileIO.Write("x", path));
        }

        // ---- Asynchronous ----------------------------------------------------------

        [UnityTest]
        public IEnumerator WriteAsyncThenReadAsync_ReturnsSameContent()
        {
            string path = PathFor("slot2.json");
            string content = new string('я', 200000);

            Task write = SaveFileIO.WriteAsync(content, path);
            yield return new WaitUntil(() => write.IsCompleted);
            Assert.IsFalse(write.IsFaulted, write.Exception?.ToString());

            Task<string> read = SaveFileIO.ReadAsync(path);
            yield return new WaitUntil(() => read.IsCompleted);
            Assert.IsFalse(read.IsFaulted, read.Exception?.ToString());

            Assert.AreEqual(content, read.Result);
        }

        [UnityTest]
        public IEnumerator ReadAsync_MissingFile_Faults()
        {
            Task<string> read = SaveFileIO.ReadAsync(PathFor("missing.json"));
            yield return new WaitUntil(() => read.IsCompleted);

            Assert.IsTrue(read.IsFaulted);
            Assert.IsInstanceOf<FileNotFoundException>(read.Exception.GetBaseException());
        }
    }
}
