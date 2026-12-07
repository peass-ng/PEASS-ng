using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace winPEAS.Tests
{
    [TestClass]
    public class CredentialFileColorPatternTests
    {
        [TestMethod]
        public void CredentialColorPattern_MatchesDockerAndAccessTokenFilesSeparately()
        {
            FieldInfo patternField = typeof(winPEAS.Checks.FilesInfo).GetField(
                "_patternsFileCredsColor",
                BindingFlags.NonPublic | BindingFlags.Static);

            Assert.IsNotNull(patternField, "The credential filename color pattern was not found.");
            string pattern = (string)patternField.GetValue(null);

            Assert.IsTrue(Regex.IsMatch("docker-compose.yml", pattern),
                "docker-compose.yml should be highlighted as a credential-related filename.");
            Assert.IsTrue(Regex.IsMatch("access_tokens.db", pattern),
                "access_tokens.db should be highlighted as a credential-related filename.");
        }
    }
}
