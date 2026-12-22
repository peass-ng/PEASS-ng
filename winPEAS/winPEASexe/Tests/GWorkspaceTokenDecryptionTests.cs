using System;
using System.Security.Cryptography;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using winPEAS.Info.CloudInfo;

namespace winPEAS.Tests
{
    [TestClass]
    public class GWorkspaceTokenDecryptionTests
    {
        private static readonly byte[] Key = Convert.FromBase64String("AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8=");
        // AES-256-GCM of UTF-8 "workspace-token" with nonce 00..0b, prefixed by "v10".
        private static readonly byte[] Token = Convert.FromBase64String("djEwAAECAwQFBgcICQoLMG2kcLaVo3jobOPk2owWmrj0wAg+/BYoxsR4hF7MJA==");

        [TestMethod]
        public void DecryptsAuthenticatedChromeToken()
        {
            Assert.AreEqual("workspace-token", GCPJoinedInfo.DecryptWithAESGCM(Token, Key));
        }

        [TestMethod]
        public void RejectsTamperedAuthenticationTag()
        {
            byte[] tampered = (byte[])Token.Clone();
            tampered[tampered.Length - 1] ^= 1;
            Assert.ThrowsException<CryptographicException>(() => GCPJoinedInfo.DecryptWithAESGCM(tampered, Key));
        }

        [TestMethod]
        public void RejectsTruncatedToken()
        {
            Assert.ThrowsException<ArgumentException>(() => GCPJoinedInfo.DecryptWithAESGCM(new byte[] { (byte)'v', (byte)'1', (byte)'0' }, Key));
        }
    }
}
