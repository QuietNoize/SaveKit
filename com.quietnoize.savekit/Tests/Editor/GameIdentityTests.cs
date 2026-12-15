namespace QuietNoize.SaveKit.Tests
{
    using NUnit.Framework;
    using QuietNoize.SaveKit.Internal.Identity;
    using System;
    using UnityEngine;

    internal sealed class GameIdentityTests
    {
        [Test]
        public void Identifier_IsNonEmptyGuidAndStableAcrossCalls()
        {
            string first = GameIdentity.Identifier;
            string second = GameIdentity.Identifier;

            Assert.IsFalse(string.IsNullOrWhiteSpace(first));
            Assert.IsTrue(Guid.TryParse(first, out _), $"Expected a GUID identifier, got '{first}'.");
            Assert.AreEqual(first, second);
        }

        [Test]
        public void DeveloperNameAndVersion_MatchUnityApplicationInfo()
        {
            Assert.AreEqual(Application.companyName, GameIdentity.Developer);
            Assert.AreEqual(Application.productName, GameIdentity.Name);
            Assert.AreEqual(Application.version, GameIdentity.Version);
        }
    }
}
