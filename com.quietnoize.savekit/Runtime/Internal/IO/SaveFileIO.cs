namespace QuietNoize.SaveKit.Internal.IO
{
    using System;
    using System.IO;
    using System.Text;
    using System.Threading.Tasks;

    internal static class SaveFileIO
    {
        private const string TempExtension = ".tmp";
        private const string BackupExtension = ".bak";

        public static void Write(string content, string path, bool compress)
        {
            if (content == null)
                throw new ArgumentNullException(nameof(content));
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("Target path cannot be null or empty.", nameof(path));

            EnsureDirectoryExists(path);

            byte[] payload = compress
                ? SaveCompression.Compress(content)
                : Encoding.UTF8.GetBytes(content);

            string tempPath = path + TempExtension;
            string backupPath = path + BackupExtension;

            try
            {
                using (var stream = new FileStream(
                    tempPath,
                    FileMode.Create,
                    FileAccess.Write,
                    FileShare.None,
                    bufferSize: 4096,
                    useAsync: false))
                {
                    stream.Write(payload, 0, payload.Length);
                    stream.Flush(flushToDisk: true);
                }

                if (File.Exists(path))
                {
                    File.Copy(path, backupPath, overwrite: true);
                }

                ReplaceFile(tempPath, path);
            }
            catch
            {
                TryDeleteFile(tempPath);
                throw;
            }
        }

        public static async Task WriteAsync(string content, string path, bool compress)
        {
            if (content == null)
                throw new ArgumentNullException(nameof(content));
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("Target path cannot be null or empty.", nameof(path));

            EnsureDirectoryExists(path);

            byte[] payload = compress
                ? SaveCompression.Compress(content)
                : Encoding.UTF8.GetBytes(content);

            string tempPath = path + TempExtension;
            string backupPath = path + BackupExtension;

            try
            {
                using (var stream = new FileStream(
                    tempPath,
                    FileMode.Create,
                    FileAccess.Write,
                    FileShare.None,
                    bufferSize: 4096,
                    useAsync: true))
                {
                    await stream.WriteAsync(payload, 0, payload.Length).ConfigureAwait(false);
                    stream.Flush(flushToDisk: true);
                }

                if (File.Exists(path))
                {
                    File.Copy(path, backupPath, overwrite: true);
                }

                ReplaceFile(tempPath, path);
            }
            catch
            {
                TryDeleteFile(tempPath);
                throw;
            }
        }

        public static string Read(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("Target path cannot be null or empty.", nameof(path));

            if (!File.Exists(path))
            {
                UnityEngine.Debug.LogWarning($"[{nameof(SaveFileIO)}] File not found at '{path}'.");
                return null;
            }

            byte[] data = File.ReadAllBytes(path);
            return SaveCompression.DecompressOrPlainText(data);
        }

        public static async Task<string> ReadAsync(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("Target path cannot be null or empty.", nameof(path));

            if (!File.Exists(path))
            {
                UnityEngine.Debug.LogWarning($"[{nameof(SaveFileIO)}] File not found at '{path}'.");
                return null;
            }

            byte[] data;
            using (var stream = new FileStream(
                path,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                bufferSize: 4096,
                useAsync: true))
            using (var buffer = new MemoryStream())
            {
                await stream.CopyToAsync(buffer).ConfigureAwait(false);
                data = buffer.ToArray();
            }

            return SaveCompression.DecompressOrPlainText(data);
        }

        private static void EnsureDirectoryExists(string filePath)
        {
            string directory = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }
        }

        private static void ReplaceFile(string sourceTempPath, string destinationPath)
        {
#if NET6_0_OR_GREATER || NETCOREAPP3_0_OR_GREATER
            File.Move(sourceTempPath, destinationPath, overwrite: true);
#else
            if (File.Exists(destinationPath))
            {
                File.Delete(destinationPath);
            }

            File.Move(sourceTempPath, destinationPath);
#endif
        }

        private static void TryDeleteFile(string filePath)
        {
            try
            {
                if (File.Exists(filePath))
                {
                    File.Delete(filePath);
                }
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning(
                    $"[{nameof(SaveFileIO)}] Failed to clean up temporary file '{filePath}': {ex.Message}"
                );
            }
        }
    }
}