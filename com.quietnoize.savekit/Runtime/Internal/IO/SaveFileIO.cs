namespace QuietNoize.SaveKit.Internal.IO
{
    using System;
    using System.IO;
    using System.Text;
    using System.Threading.Tasks;
    using System.Collections.Generic;

    internal static class SaveFileIO
    {
        private const string TempExtension = ".tmp";
        private const string BackupExtension = ".bak";

        internal static void Write(string content, string path, bool compress)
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

        internal static async Task WriteAsync(string content, string path, bool compress)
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

        internal static string Read(string path)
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

        internal static async Task<string> ReadAsync(string path)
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

        internal static string[] ReadAll(string directoryPath)
        {
            if (string.IsNullOrWhiteSpace(directoryPath))
                throw new ArgumentException("Directory path cannot be null or empty.", nameof(directoryPath));

            if (!Directory.Exists(directoryPath))
            {
                UnityEngine.Debug.LogWarning($"[{nameof(SaveFileIO)}] Directory not found at '{directoryPath}'.");
                return Array.Empty<string>();
            }

            var results = new List<string>();

            string[] filePaths = Directory.GetFiles(directoryPath);

            foreach (string path in Directory.EnumerateFiles(directoryPath))
            {
                if (IsIgnoredExtension(path))
                    continue;

                string content = Read(path);

                if (string.IsNullOrEmpty(content))
                {
                    UnityEngine.Debug.LogWarning($"[{nameof(SaveFileIO)}] File at '{path}' is empty or could not be read.");
                    continue;
                }

                results.Add(content);
            }

            return results.ToArray();
        }

        public static async Task<string[]> ReadAllAsync(string directoryPath)
        {
            if (string.IsNullOrWhiteSpace(directoryPath))
                throw new ArgumentException("Directory path cannot be null or empty.", nameof(directoryPath));

            if (!Directory.Exists(directoryPath))
            {
                UnityEngine.Debug.LogWarning($"[{nameof(SaveFileIO)}] Directory not found at '{directoryPath}'.");
                return Array.Empty<string>();
            }

            var results = new List<string>();

            foreach (string path in Directory.EnumerateFiles(directoryPath))
            {
                if (IsIgnoredExtension(path))
                    continue;

                string content = await ReadAsync(path).ConfigureAwait(false);

                if (string.IsNullOrEmpty(content))
                {
                    UnityEngine.Debug.LogWarning($"[{nameof(SaveFileIO)}] File at '{path}' is empty or could not be read.");
                    continue;
                }

                results.Add(content);
            }

            return results.ToArray();
        }

        internal static Dictionary<string, string> ReadAllWithPaths(string directoryPath)
        {
            if (string.IsNullOrWhiteSpace(directoryPath))
                throw new ArgumentException("Directory path cannot be null or empty.", nameof(directoryPath));

            if (!Directory.Exists(directoryPath))
            {
                UnityEngine.Debug.LogWarning($"[{nameof(SaveFileIO)}] Directory not found at '{directoryPath}'.");
                return null;
            }

            var results = new Dictionary<string, string>();

            foreach (string path in Directory.EnumerateFiles(directoryPath))
            {
                if (IsIgnoredExtension(path))
                    continue;

                string content = Read(path);

                if (string.IsNullOrEmpty(content))
                {
                    UnityEngine.Debug.LogWarning($"[{nameof(SaveFileIO)}] File at '{path}' is empty or could not be read.");
                    continue;
                }

                results[path] = content;
            }

            return results;
        }

        internal static async Task<Dictionary<string, string>> ReadAllWithPathsAsync(string directoryPath)
        {
            if (string.IsNullOrWhiteSpace(directoryPath))
                throw new ArgumentException("Directory path cannot be null or empty.", nameof(directoryPath));

            if (!Directory.Exists(directoryPath))
            {
                UnityEngine.Debug.LogWarning($"[{nameof(SaveFileIO)}] Directory not found at '{directoryPath}'.");
                return null;
            }

            var results = new Dictionary<string, string>();

            foreach (string path in Directory.EnumerateFiles(directoryPath))
            {
                if (IsIgnoredExtension(path))
                    continue;

                string content = await ReadAsync(path).ConfigureAwait(false);

                if (string.IsNullOrEmpty(content))
                {
                    UnityEngine.Debug.LogWarning($"[{nameof(SaveFileIO)}] File at '{path}' is empty or could not be read.");
                    continue;
                }

                results[path] = content;
            }

            return results;
        }

        internal static bool Delete(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("Target path cannot be null or empty.", nameof(path));

            if (!File.Exists(path))
            {
                UnityEngine.Debug.LogWarning($"[{nameof(SaveFileIO)}] File not found at '{path}'.");
                TryDeleteFile(path + BackupExtension);
                TryDeleteFile(path + TempExtension);
                return false;
            }

            File.Delete(path);
            TryDeleteFile(path + BackupExtension);
            TryDeleteFile(path + TempExtension);

            return true;
        }

        internal static Task<bool> DeleteAsync(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("Target path cannot be null or empty.", nameof(path));

            return Task.Run(() => Delete(path));
        }

        internal static void EnsureDirectoryExists(string filePath)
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

        private static bool IsIgnoredExtension(string path)
        {
            return path.EndsWith(TempExtension, StringComparison.OrdinalIgnoreCase)
                || path.EndsWith(BackupExtension, StringComparison.OrdinalIgnoreCase);
        }

    }
}