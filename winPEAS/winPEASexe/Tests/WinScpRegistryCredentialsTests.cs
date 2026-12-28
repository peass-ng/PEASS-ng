using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using winPEAS.Checks;

namespace winPEAS.Tests
{
    [TestClass]
    public class WinScpRegistryCredentialsTests
    {
        [TestMethod]
        public void MissingSettingUsesTheVendorDefault()
        {
            Assert.AreEqual((bool?)false, FilesInfo.AssessWinScpMasterPassword(2, 0, 0, null));
            Assert.AreEqual((bool?)false,
                FilesInfo.AssessWinScpMasterPassword(0, 4, 4, BitConverter.GetBytes(0U)));
        }

        [TestMethod]
        public void AnyNonzeroDwordEnablesMasterPasswordProtection()
        {
            foreach (uint value in new[] { 1U, 2U, uint.MaxValue })
            {
                Assert.AreEqual((bool?)true,
                    FilesInfo.AssessWinScpMasterPassword(0, 4, 4, BitConverter.GetBytes(value)));
            }
        }

        [TestMethod]
        public void ReadFailuresAndMalformedSettingsAreUnknownNotDisabled()
        {
            byte[] flag = BitConverter.GetBytes(0U);
            Assert.IsNull(FilesInfo.AssessWinScpMasterPassword(5, 4, 4, flag)); // Access denied.
            Assert.IsNull(FilesInfo.AssessWinScpMasterPassword(234, 4, 8, flag)); // Buffer too small.
            Assert.IsNull(FilesInfo.AssessWinScpMasterPassword(0, 1, 4, flag)); // String, not DWORD.
            Assert.IsNull(FilesInfo.AssessWinScpMasterPassword(0, 3, 4, flag)); // Binary, not DWORD.
            Assert.IsNull(FilesInfo.AssessWinScpMasterPassword(0, 4, 0, flag));
            Assert.IsNull(FilesInfo.AssessWinScpMasterPassword(0, 4, 8, flag));
            Assert.IsNull(FilesInfo.AssessWinScpMasterPassword(0, 4, 4, null));
            Assert.IsNull(FilesInfo.AssessWinScpMasterPassword(0, 4, 4, new byte[3]));
        }

        [TestMethod]
        public void NonemptyStringMetadataIsOnlyACandidateWithoutMasterPassword()
        {
            Assert.IsTrue(FilesInfo.IsWinScpPasswordArtifact(0, 1, 4, false));
            Assert.IsTrue(FilesInfo.IsWinScpPasswordArtifact(0, 1, 1024, false));
            Assert.IsFalse(FilesInfo.IsWinScpPasswordArtifact(0, 1, 1024, true));
            Assert.IsFalse(FilesInfo.IsWinScpPasswordArtifact(0, 1, 1024, null));
        }

        [TestMethod]
        public void EmptyMalformedMissingAndUnreadableMetadataDoNotProduceCandidates()
        {
            foreach (uint size in new[] { 0U, 1U, 2U, 3U, 7U })
                Assert.IsFalse(FilesInfo.IsWinScpPasswordArtifact(0, 1, size, false));
            foreach (uint type in new[] { 0U, 2U, 3U, 4U, 7U, 11U })
                Assert.IsFalse(FilesInfo.IsWinScpPasswordArtifact(0, type, 128, false));
            foreach (int error in new[] { 2, 5, 234 })
                Assert.IsFalse(FilesInfo.IsWinScpPasswordArtifact(error, 1, 128, false));
        }

        [TestMethod]
        public void UsesOnlyTheDocumentedVendorPathAndPasswordValueNames()
        {
            Assert.AreEqual(@"Software\Martin Prikryl\WinSCP 2", FilesInfo.WinScpRegistryPath);
            CollectionAssert.AreEqual(new[] { "Password", "ProxyPasswordEnc", "TunnelPassword" },
                FilesInfo.WinScpPasswordValueNames);
        }
    }
}
