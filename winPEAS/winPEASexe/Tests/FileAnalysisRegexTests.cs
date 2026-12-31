using Microsoft.VisualStudio.TestTools.UnitTesting;
using winPEAS.Checks;

namespace winPEAS.Tests
{
    [TestClass]
    public class FileAnalysisRegexTests
    {
        [TestMethod]
        public void PythonNamedGroupsAreMatchedAsDotNetNamedGroups()
        {
            const string pattern = @"(?P<scheme>https?)://(?P<host>[A-Za-z0-9.-]+)/(?P<path>[^\s]+)";
            const string line = "see http://example.test/admin for details";

            var results = FileAnalysis.SearchContent(line, pattern, false);

            CollectionAssert.AreEqual(new[] { "http://example.test/admin" }, results);
        }

        [TestMethod]
        public void PythonNamedBackreferencesAndLiteralGroupSyntaxArePreserved()
        {
            const string backreferencePattern = @"(?P<quote>['""])(?P<value>[A-Za-z0-9_-]+)(?P=quote)";
            var backreferenceResults = FileAnalysis.SearchContent(
                "token=\"abc_123\" password='xyz-789'", backreferencePattern, false);
            CollectionAssert.AreEqual(new[] { "\"abc_123\"", "'xyz-789'" }, backreferenceResults);

            const string escapedLiteralPattern = @"\(\?P<(?P<name>[a-z]+)>";
            var escapedLiteralResults = FileAnalysis.SearchContent(
                "literal (?P<key>value", escapedLiteralPattern, false);
            CollectionAssert.AreEqual(new[] { "(?P<key>" }, escapedLiteralResults);

            const string characterClassPattern = @"[(?P<]+";
            var characterClassResults = FileAnalysis.SearchContent("(?P", characterClassPattern, false);
            CollectionAssert.AreEqual(new[] { "(?P" }, characterClassResults);
        }
    }
}
