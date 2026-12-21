using Microsoft.VisualStudio.TestTools.UnitTesting;
using winPEAS.Checks;

namespace winPEAS.Tests
{
    [TestClass]
    public class VmwareToolsVersionTests
    {
        [TestMethod]
        public void ClassifiesVendorFixBoundary()
        {
            foreach (string version in new[] { "11.3.5", "12.0.0", "12.5.0", "12.5.0.24276846" })
            {
                Assert.AreEqual(ApplicationsInfo.VmwareToolsVersionStatus.Candidate,
                    ApplicationsInfo.ClassifyVmwareToolsVersion(version), version);
            }
            foreach (string version in new[] { "12.5.1", "12.5.1.0", "12.5.4", "13.0.0" })
            {
                Assert.AreEqual(ApplicationsInfo.VmwareToolsVersionStatus.Fixed,
                    ApplicationsInfo.ClassifyVmwareToolsVersion(version), version);
            }
        }

        [TestMethod]
        public void DoesNotGuessFromMalformedOrUnlistedVersions()
        {
            foreach (string version in new[] { null, "", "12.5", "12.5.1-preview", "10.3.0", "unknown", "12.5.0\nspoof" })
            {
                Assert.AreEqual(ApplicationsInfo.VmwareToolsVersionStatus.Unknown,
                    ApplicationsInfo.ClassifyVmwareToolsVersion(version), version ?? "null");
            }
        }
    }
}
