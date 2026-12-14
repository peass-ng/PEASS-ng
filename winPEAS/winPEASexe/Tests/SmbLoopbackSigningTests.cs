using Microsoft.VisualStudio.TestTools.UnitTesting;
using winPEAS.Checks;

namespace winPEAS.Tests
{
    [TestClass]
    public class SmbLoopbackSigningTests
    {
        [TestMethod]
        public void OnlyExplicitZeroIsClassifiedAsDisabled()
        {
            Assert.AreEqual(SystemInfo.SmbLoopbackSigningStatus.ExplicitlyDisabled,
                SystemInfo.AssessSmbLoopbackSigning(0));
            Assert.AreEqual(SystemInfo.SmbLoopbackSigningStatus.ExplicitlyEnabled,
                SystemInfo.AssessSmbLoopbackSigning(1));
            Assert.AreEqual(SystemInfo.SmbLoopbackSigningStatus.NotSetOrUnavailable,
                SystemInfo.AssessSmbLoopbackSigning(null));
            Assert.AreEqual(SystemInfo.SmbLoopbackSigningStatus.UnexpectedValue,
                SystemInfo.AssessSmbLoopbackSigning(2));
            Assert.AreEqual(SystemInfo.SmbLoopbackSigningStatus.UnexpectedValue,
                SystemInfo.AssessSmbLoopbackSigning(-1));
        }
    }
}
