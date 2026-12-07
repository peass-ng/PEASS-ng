using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using winPEAS.Checks;

namespace winPEAS.Tests
{
    [TestClass]
    public class AllUsersPowerShellProfileTests
    {
        [TestMethod]
        public void InspectsOnlyTheTwoMachineWideProfileNamesForEachPowerShellHome()
        {
            string home = Path.Combine("C:\\", "Windows", "System32", "WindowsPowerShell", "v1.0");
            string[] paths = SystemInfo.GetAllUsersPowerShellProfilePaths(home);

            Assert.AreEqual(2, paths.Length);
            Assert.AreEqual(Path.Combine(home, "profile.ps1"), paths[0]);
            Assert.AreEqual(Path.Combine(home, "Microsoft.PowerShell_profile.ps1"), paths[1]);

            string pwshHome = Path.Combine("C:\\", "Program Files", "PowerShell", "7");
            string[] pwshPaths = SystemInfo.GetAllUsersPowerShellProfilePaths(pwshHome);
            Assert.AreEqual(Path.Combine(pwshHome, "profile.ps1"), pwshPaths[0]);
            Assert.AreEqual(Path.Combine(pwshHome, "Microsoft.PowerShell_profile.ps1"), pwshPaths[1]);
            Assert.AreEqual(0, SystemInfo.GetAllUsersPowerShellProfilePaths(null).Length);
            Assert.AreEqual(0, SystemInfo.GetAllUsersPowerShellProfilePaths(" ").Length);
        }
    }
}
