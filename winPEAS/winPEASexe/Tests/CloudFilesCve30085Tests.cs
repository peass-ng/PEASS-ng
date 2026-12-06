using Microsoft.VisualStudio.TestTools.UnitTesting;
using winPEAS.Checks;

namespace winPEAS.Tests
{
    [TestClass]
    public class CloudFilesCve30085Tests
    {
        [TestMethod]
        public void Server2022HotpatchRangeRemainsUncertain()
        {
            Assert.AreEqual(SystemInfo.CloudFilesPatchStatus.BelowFixed,
                SystemInfo.AssessCloudFilesPatchStatus(20348, 2521, 2527));
            Assert.AreEqual(SystemInfo.CloudFilesPatchStatus.HotpatchUncertain,
                SystemInfo.AssessCloudFilesPatchStatus(20348, 2522, 2527));
            Assert.AreEqual(SystemInfo.CloudFilesPatchStatus.HotpatchUncertain,
                SystemInfo.AssessCloudFilesPatchStatus(20348, 2526, 2527));
            Assert.AreEqual(SystemInfo.CloudFilesPatchStatus.Fixed,
                SystemInfo.AssessCloudFilesPatchStatus(20348, 2527, 2527));
        }

        [TestMethod]
        public void MissingRevisionAndOtherBuildsDoNotClaimHotpatch()
        {
            Assert.AreEqual(SystemInfo.CloudFilesPatchStatus.Unknown,
                SystemInfo.AssessCloudFilesPatchStatus(20348, null, 2527));
            Assert.AreEqual(SystemInfo.CloudFilesPatchStatus.Unknown,
                SystemInfo.AssessCloudFilesPatchStatus(20348, -1, 2527));
            Assert.AreEqual(SystemInfo.CloudFilesPatchStatus.BelowFixed,
                SystemInfo.AssessCloudFilesPatchStatus(22631, 3736, 3737));
            Assert.AreEqual(SystemInfo.CloudFilesPatchStatus.Fixed,
                SystemInfo.AssessCloudFilesPatchStatus(22631, 3737, 3737));
        }
    }
}
