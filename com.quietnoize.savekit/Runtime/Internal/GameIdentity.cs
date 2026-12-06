namespace QuietNoize.SaveKit.Internal
{
    using UnityEngine;

    internal static class GameIdentity
    {
        internal static string Identifier
        {
            get
            {
                string formattedCompanyName = Application.companyName
                    .Replace(" ", "").ToLowerInvariant();

                string formattedGameName = Application.productName
                    .Replace(" ", "").ToLowerInvariant();

                return $"com.{formattedCompanyName}.{formattedGameName}";
            }
        }

        internal static string Version => Application.version;
    }
}
