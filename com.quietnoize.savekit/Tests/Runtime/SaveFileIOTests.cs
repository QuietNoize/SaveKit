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
        public void Write_OverExistingFile_KeepsThePreviousVersionAsBackup()
        {
            string path = PathFor("slot1.json");

            SaveFileIO.Write("first", path, compress: false);
            SaveFileIO.Write("second", path, compress: false);

            Assert.AreEqual("second", SaveFileIO.Read(path));
            Assert.AreEqual("first", SaveFileIO.Read(path + ".bak"));
            Assert.IsFalse(File.Exists(path + ".tmp"), "The temp file must be gone after a successful write.");
        }

        [Test]
        public void Write_NullContent_Throws()
        {
            Assert.Throws<ArgumentNullException>(() =>
                SaveFileIO.Write(null, PathFor("slot1.json"), compress: false));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void Write_EmptyPath_Throws(string path)
        {
            Assert.Throws<ArgumentException>(() => SaveFileIO.Write("x", path, compress: false));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void Read_EmptyPath_Throws(string path)
        {
            Assert.Throws<ArgumentException>(() => SaveFileIO.Read(path));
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

        // ---- Reading a whole folder ------------------------------------------------

        // A real save folder: a save, its backup and a half-written temp file.
        private void CreateFolderWithBackupAndTempFile()
        {
            SaveFileIO.Write("old", PathFor("a.json"), compress: false);
            SaveFileIO.Write("one", PathFor("a.json"), compress: false); // leaves a.json.bak
            SaveFileIO.Write("three", PathFor("c.json"), compress: true);

            File.WriteAllText(PathFor("b.json.tmp"), "half-written");
        }

        [Test]
        public void ReadAll_ReturnsEverySave_AndIgnoresBackupAndTempFiles()
        {
            CreateFolderWithBackupAndTempFile();

            CollectionAssert.AreEquivalent(
                new[] { "one", "three" },
                SaveFileIO.ReadAll(m_directory)
            );
        }

        [Test]
        public void ReadAll_SkipsEmptyFiles_AndWarns()
        {
            SaveFileIO.Write("one", PathFor("a.json"), compress: false);
            File.WriteAllBytes(PathFor("empty.json"), new byte[0]);

            LogAssert.Expect(LogType.Warning, new Regex("is empty or could not be read"));

            CollectionAssert.AreEqual(new[] { "one" }, SaveFileIO.ReadAll(m_directory));
        }

        [Test]
        public void ReadAll_MissingDirectory_ReturnsEmptyAndWarns()
        {
            LogAssert.Expect(LogType.Warning, new Regex("Directory not found"));

            Assert.IsEmpty(SaveFileIO.ReadAll(PathFor("no_such_folder")));
        }

        [TestCase(null)]
        [TestCase("")]
        public void ReadAll_EmptyPath_Throws(string directory)
        {
            Assert.Throws<ArgumentException>(() => SaveFileIO.ReadAll(directory));
        }

        [Test]
        public void ReadAllWithPaths_MapsEachSaveToItsContent_AndIgnoresBackupAndTempFiles()
        {
            CreateFolderWithBackupAndTempFile();

            var result = SaveFileIO.ReadAllWithPaths(m_directory);

            Assert.AreEqual(2, result.Count);
            Assert.AreEqual("one", result[PathFor("a.json")]);
            Assert.AreEqual("three", result[PathFor("c.json")]);
        }

        [Test]
        public void ReadAllWithPaths_MissingDirectory_ReturnsNullAndWarns()
        {
            LogAssert.Expect(LogType.Warning, new Regex("Directory not found"));

            Assert.IsNull(SaveFileIO.ReadAllWithPaths(PathFor("no_such_folder")));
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
        public IEnumerator WriteAsync_OverExistingFile_KeepsThePreviousVersionAsBackup()
        {
            string path = PathFor("slot2.json");

            Task first = SaveFileIO.WriteAsync("first", path, compress: false);
            yield return new WaitUntil(() => first.IsCompleted);
            Assert.IsFalse(first.IsFaulted, first.Exception?.ToString());

            Task second = SaveFileIO.WriteAsync("second", path, compress: false);
            yield return new WaitUntil(() => second.IsCompleted);
            Assert.IsFalse(second.IsFaulted, second.Exception?.ToString());

            Assert.AreEqual("second", SaveFileIO.Read(path));
            Assert.AreEqual("first", SaveFileIO.Read(path + ".bak"));
            Assert.IsFalse(File.Exists(path + ".tmp"), "The temp file must be gone after a successful write.");
        }

        [UnityTest]
        public IEnumerator ReadAllAsync_ReturnsEverySave_AndIgnoresBackupAndTempFiles()
        {
            CreateFolderWithBackupAndTempFile();

            Task<string[]> read = SaveFileIO.ReadAllAsync(m_directory);
            yield return new WaitUntil(() => read.IsCompleted);
            Assert.IsFalse(read.IsFaulted, read.Exception?.ToString());

            CollectionAssert.AreEquivalent(new[] { "one", "three" }, read.Result);
        }

        [UnityTest]
        public IEnumerator ReadAllAsync_MissingDirectory_ReturnsEmptyAndWarns()
        {
            LogAssert.Expect(LogType.Warning, new Regex("Directory not found"));

            Task<string[]> read = SaveFileIO.ReadAllAsync(PathFor("no_such_folder"));
            yield return new WaitUntil(() => read.IsCompleted);

            Assert.IsFalse(read.IsFaulted, read.Exception?.ToString());
            Assert.IsEmpty(read.Result);
        }

        [UnityTest]
        public IEnumerator ReadAllWithPathsAsync_MapsEachSaveToItsContent_AndIgnoresBackupAndTempFiles()
        {
            CreateFolderWithBackupAndTempFile();

            var read = SaveFileIO.ReadAllWithPathsAsync(m_directory);
            yield return new WaitUntil(() => read.IsCompleted);
            Assert.IsFalse(read.IsFaulted, read.Exception?.ToString());

            Assert.AreEqual(2, read.Result.Count);
            Assert.AreEqual("one", read.Result[PathFor("a.json")]);
            Assert.AreEqual("three", read.Result[PathFor("c.json")]);
        }

        [UnityTest]
        public IEnumerator ReadAllWithPathsAsync_MissingDirectory_ReturnsNullAndWarns()
        {
            LogAssert.Expect(LogType.Warning, new Regex("Directory not found"));

            var read = SaveFileIO.ReadAllWithPathsAsync(PathFor("no_such_folder"));
            yield return new WaitUntil(() => read.IsCompleted);

            Assert.IsFalse(read.IsFaulted, read.Exception?.ToString());
            Assert.IsNull(read.Result);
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

        // ---- Deleting (synchronous) ------------------------------------------------

        [Test]
        public void Delete_ExistingFile_RemovesMainBackupAndTempFiles_AndReturnsTrue()
        {
            string path = PathFor("slot1.json");
            SaveFileIO.Write("first", path, compress: false);
            SaveFileIO.Write("second", path, compress: false); // leaves .bak
            File.WriteAllText(path + ".tmp", "temp");

            bool deleted = SaveFileIO.Delete(path);

            Assert.IsTrue(deleted);
            Assert.IsFalse(File.Exists(path));
            Assert.IsFalse(File.Exists(path + ".bak"));
            Assert.IsFalse(File.Exists(path + ".tmp"));
        }

        [Test]
        public void Delete_MissingFile_LogsWarningAndReturnsFalse()
        {
            LogAssert.Expect(LogType.Warning, new Regex(@"\[SaveFileIO\] File not found"));

            bool deleted = SaveFileIO.Delete(PathFor("missing.json"));

            Assert.IsFalse(deleted);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void Delete_InvalidPath_Throws(string path)
        {
            Assert.Throws<ArgumentException>(() => SaveFileIO.Delete(path));
        }

        // ---- Deleting (asynchronous) -----------------------------------------------

        [UnityTest]
        public IEnumerator DeleteAsync_ExistingFile_RemovesMainBackupAndTempFiles_AndReturnsTrue()
        {
            string path = PathFor("slot_async.json");
            SaveFileIO.Write("first", path, compress: false);
            SaveFileIO.Write("second", path, compress: false);
            File.WriteAllText(path + ".tmp", "temp");

            Task<bool> deleteTask = SaveFileIO.DeleteAsync(path);
            yield return new WaitUntil(() => deleteTask.IsCompleted);

            Assert.IsFalse(deleteTask.IsFaulted, deleteTask.Exception?.ToString());
            Assert.IsTrue(deleteTask.Result);
            Assert.IsFalse(File.Exists(path));
            Assert.IsFalse(File.Exists(path + ".bak"));
            Assert.IsFalse(File.Exists(path + ".tmp"));
        }

        [UnityTest]
        public IEnumerator DeleteAsync_MissingFile_LogsWarningAndReturnsFalse()
        {
            LogAssert.Expect(LogType.Warning, new Regex(@"\[SaveFileIO\] File not found"));

            Task<bool> deleteTask = SaveFileIO.DeleteAsync(PathFor("missing_async.json"));
            yield return new WaitUntil(() => deleteTask.IsCompleted);

            Assert.IsFalse(deleteTask.IsFaulted, deleteTask.Exception?.ToString());
            Assert.IsFalse(deleteTask.Result);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void DeleteAsync_InvalidPath_Throws(string path)
        {
            Assert.Throws<ArgumentException>(() => SaveFileIO.DeleteAsync(path));
        }
    }
}