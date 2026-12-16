using Microsoft.VisualStudio.TestTools.UnitTesting;
using winPEAS.Checks;

namespace winPEAS.Tests
{
    [TestClass]
    public class AdcsLocalRegistryTests
    {
        [TestMethod]
        public void MemberServerCaChecksCaSettingsWithoutDcMappings()
        {
            var result = ActiveDirectoryInfo.AssessLocalAdcsRegistry(false, "Issuing CA", 0);

            Assert.IsFalse(result.CheckDcMappings);
            Assert.IsTrue(result.CheckCaSettings);
            Assert.AreEqual(ActiveDirectoryInfo.Esc11RegistryStatus.Candidate, result.Esc11Status);
        }

        [TestMethod]
        public void DomainControllerMappingsDoNotRequireLocalCa()
        {
            var result = ActiveDirectoryInfo.AssessLocalAdcsRegistry(true, null, null);

            Assert.IsTrue(result.CheckDcMappings);
            Assert.IsFalse(result.CheckCaSettings);
        }

        [TestMethod]
        public void MemberServerWithoutCaSkipsBothLocalChecks()
        {
            var result = ActiveDirectoryInfo.AssessLocalAdcsRegistry(false, "  ", null);

            Assert.IsFalse(result.CheckDcMappings);
            Assert.IsFalse(result.CheckCaSettings);
        }

        [TestMethod]
        public void MissingOrUnreadableInterfaceFlagsAreUnknown()
        {
            var result = ActiveDirectoryInfo.AssessLocalAdcsRegistry(false, "Issuing CA", null);

            Assert.IsTrue(result.CheckCaSettings);
            Assert.AreEqual(ActiveDirectoryInfo.Esc11RegistryStatus.Unknown, result.Esc11Status);
        }

        [TestMethod]
        public void ZeroInterfaceFlagsAreAnEsc11Candidate()
        {
            var result = ActiveDirectoryInfo.AssessLocalAdcsRegistry(true, "Issuing CA", 0);

            Assert.IsTrue(result.CheckDcMappings);
            Assert.IsTrue(result.CheckCaSettings);
            Assert.AreEqual(ActiveDirectoryInfo.Esc11RegistryStatus.Candidate, result.Esc11Status);
        }

        [TestMethod]
        public void EncryptionBitProtectsAgainstEsc11Relay()
        {
            var result = ActiveDirectoryInfo.AssessLocalAdcsRegistry(false, "Issuing CA", 0x200);

            Assert.AreEqual(ActiveDirectoryInfo.Esc11RegistryStatus.Protected, result.Esc11Status);
            Assert.AreEqual(
                ActiveDirectoryInfo.Esc11RegistryStatus.Protected,
                ActiveDirectoryInfo.AssessLocalAdcsRegistry(false, "Issuing CA", 0x201).Esc11Status);
        }

        [TestMethod]
        public void CertighostChaseRequiresEnterpriseCaAndTheSpecificEditFlag()
        {
            Assert.AreEqual(ActiveDirectoryInfo.CertighostChaseStatus.Enabled,
                ActiveDirectoryInfo.AssessCertighostChase(0, 0x00100000));
            Assert.AreEqual(ActiveDirectoryInfo.CertighostChaseStatus.Enabled,
                ActiveDirectoryInfo.AssessCertighostChase(1, 0x00140000));
            Assert.AreEqual(ActiveDirectoryInfo.CertighostChaseStatus.Disabled,
                ActiveDirectoryInfo.AssessCertighostChase(0, 0x00040000));
            Assert.AreEqual(ActiveDirectoryInfo.CertighostChaseStatus.NotEnterpriseCa,
                ActiveDirectoryInfo.AssessCertighostChase(3, 0x00100000));
            Assert.AreEqual(ActiveDirectoryInfo.CertighostChaseStatus.NotEnterpriseCa,
                ActiveDirectoryInfo.AssessCertighostChase(4, null));
        }

        [TestMethod]
        public void CertighostChaseReportsMissingRegistryValuesAsUnknown()
        {
            Assert.AreEqual(ActiveDirectoryInfo.CertighostChaseStatus.UnknownCaType,
                ActiveDirectoryInfo.AssessCertighostChase(null, 0x00100000));
            Assert.AreEqual(ActiveDirectoryInfo.CertighostChaseStatus.UnknownCaType,
                ActiveDirectoryInfo.AssessCertighostChase(5, 0x00100000));
            Assert.AreEqual(ActiveDirectoryInfo.CertighostChaseStatus.UnknownCaType,
                ActiveDirectoryInfo.AssessCertighostChase(2, 0x00100000));
            Assert.AreEqual(ActiveDirectoryInfo.CertighostChaseStatus.UnknownEditFlags,
                ActiveDirectoryInfo.AssessCertighostChase(1, null));
        }
    }
}
