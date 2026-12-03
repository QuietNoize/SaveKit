namespace QuietNoize.SaveKit.Internal.IO
{
    using System.IO;
    using System.IO.Compression;
    using System.Text;

    internal static class SaveCompression
    {
        public static byte[] Compress(string json, CompressionLevel level = CompressionLevel.Optimal)
        {
            byte[] raw = Encoding.UTF8.GetBytes(json);
            using (var output = new MemoryStream())
            {
                using (var gzip = new GZipStream(output, level, leaveOpen: true))
                {
                    gzip.Write(raw, 0, raw.Length);
                }

                return output.ToArray();
            }
        }

        public static string DecompressOrPlainText(byte[] data)
        {
            if (data == null || data.Length == 0)
                return null;

            if (!IsGZip(data))
                return Encoding.UTF8.GetString(data);

            using (var input = new MemoryStream(data))
            using (var gzip = new GZipStream(input, CompressionMode.Decompress))
            using (var reader = new StreamReader(gzip, Encoding.UTF8))
            {
                return reader.ReadToEnd();
            }
        }

        private static bool IsGZip(byte[] data)
        {
            return data.Length >= 2 && data[0] == 0x1F && data[1] == 0x8B;
        }
    }
}