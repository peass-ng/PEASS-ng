using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using winPEAS.Checks;
using winPEAS.Helpers;
using winPEAS.Helpers.Search;

namespace winPEAS.Tests
{
    [TestClass]
    public class SearchHelperRuntimeTests
    {
        [TestMethod]
        public void FontExtensionsAreExcludedWithoutChangingArchiveSelection()
        {
            Assert.IsFalse(SearchHelper.ShouldRetainInventoryFile("font.woff2", ".woff2"));
            Assert.IsFalse(SearchHelper.ShouldRetainInventoryFile("font.WOFF3", ".WOFF3"));
            Assert.IsFalse(SearchHelper.ShouldRetainInventoryFile("ordinary.zip", ".ZIP"));
            Assert.IsTrue(SearchHelper.ShouldRetainInventoryFile("backup.ZIP", ".ZIP"));
            Assert.IsTrue(SearchHelper.ShouldRetainInventoryFile("service.exe", ".EXE"));
        }

        [TestMethod]
        public void McAfeeSitelistSearchKeepsInventoryOrderMatchesAndDuplicates()
        {
            string root = Path.Combine(Path.GetTempPath(), "winpeas-mcafee-" + Guid.NewGuid().ToString("N"));
            string programData = Path.Combine(root, "ProgramData");
            string programDataFile = Path.Combine(programData, "SiteList.XML");
            string oldDrive = SearchHelper.SystemDrive;
            var oldProgramFiles = SearchHelper.ProgramFiles;
            var oldProgramFilesX86 = SearchHelper.ProgramFilesX86;
            var oldDocumentsAndSettings = SearchHelper.DocumentsAndSettings;
            var oldRootDirUsers = SearchHelper.RootDirUsers;
            try
            {
                Directory.CreateDirectory(programData);
                File.WriteAllText(programDataFile, "test");
                SearchHelper.SystemDrive = root;
                SearchHelper.ProgramFiles = new List<CustomFileInfo>
                {
                    new CustomFileInfo("SiteList.XML", ".XML", "pf-match", 0, false),
                    new CustomFileInfo("sitelist.xml", ".xml", "pf-directory", 0, true),
                    new CustomFileInfo("other.xml", ".xml", "pf-other", 0, false)
                };
                SearchHelper.ProgramFilesX86 = new List<CustomFileInfo>
                {
                    new CustomFileInfo("sitelist.xml", ".xml", "x86-match", 0, false)
                };
                SearchHelper.DocumentsAndSettings = new List<CustomFileInfo>
                {
                    new CustomFileInfo("sitelist.xml", ".xml", "legacy-match", 0, false)
                };
                SearchHelper.RootDirUsers = new List<CustomFileInfo>
                {
                    new CustomFileInfo("sitelist.xml", ".xml", "pf-match", 0, false)
                };

                CollectionAssert.AreEqual(
                    new[] { "pf-match", "x86-match", programDataFile, "legacy-match", "pf-match" },
                    SearchHelper.SearchMcAfeeSitelistFiles().ToArray());

                Directory.Delete(programData, true);
                CollectionAssert.AreEqual(
                    new[] { "pf-match", "x86-match", "legacy-match", "pf-match" },
                    SearchHelper.SearchMcAfeeSitelistFiles().ToArray());
            }
            finally
            {
                SearchHelper.SystemDrive = oldDrive;
                SearchHelper.ProgramFiles = oldProgramFiles;
                SearchHelper.ProgramFilesX86 = oldProgramFilesX86;
                SearchHelper.DocumentsAndSettings = oldDocumentsAndSettings;
                SearchHelper.RootDirUsers = oldRootDirUsers;
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        [TestMethod]
        public void DocumentSearchKeepsScopeOrderAndSingleDiagramPattern()
        {
            var oldUsers = SearchHelper.RootDirUsers;
            var oldCurrentUser = SearchHelper.RootDirCurrentUser;
            try
            {
                SearchHelper.RootDirUsers = new List<CustomFileInfo>
                {
                    new CustomFileInfo("notes.DOCX", ".DOCX", "users-doc", 0, false),
                    new CustomFileInfo("architecture-DiAgRaM.txt", ".txt", "users-diagram", 0, false),
                    new CustomFileInfo("diagram.pdf", ".pdf", "users-both", 0, false),
                    new CustomFileInfo("other.txt", ".txt", "users-other", 0, false),
                    new CustomFileInfo("diagram", ".txt", "users-directory", 0, true),
                    new CustomFileInfo("notes.DOCX", ".DOCX", "users-doc", 0, false)
                };
                SearchHelper.RootDirCurrentUser = new List<CustomFileInfo>
                {
                    new CustomFileInfo("personal.PDF", ".PDF", "current-pdf", 0, false),
                    new CustomFileInfo("nonmatch.txt", ".txt", "current-other", 0, false)
                };

                CollectionAssert.AreEqual(
                    new[] { "users-doc", "users-diagram", "users-both", "users-doc" },
                    SearchHelper.SearchUsersDocs());
                CollectionAssert.AreEqual(new[] { "current-pdf" }, SearchHelper.SearchCurrentUserDocs());

                SearchHelper.RootDirUsers = new List<CustomFileInfo>
                {
                    new CustomFileInfo(null, ".pdf", "malformed", 0, false)
                };
                Assert.ThrowsException<NullReferenceException>(() => SearchHelper.SearchUsersDocs());

                SearchHelper.RootDirUsers = new List<CustomFileInfo>
                {
                    new CustomFileInfo("diagram.txt", null, "malformed-extension", 0, false)
                };
                Assert.ThrowsException<NullReferenceException>(() => SearchHelper.SearchUsersDocs());
                SearchHelper.RootDirUsers.Clear();
                CollectionAssert.AreEqual(new string[0], SearchHelper.SearchUsersDocs());
            }
            finally
            {
                SearchHelper.RootDirUsers = oldUsers;
                SearchHelper.RootDirCurrentUser = oldCurrentUser;
            }
        }

        [TestMethod]
        public void FileInventoryEmitsOneDirectoryRecordForRepeatedFiles()
        {
            string root = Path.Combine(Path.GetTempPath(), "winpeas-inventory-" + Guid.NewGuid().ToString("N"));
            string child = Path.Combine(root, "child");
            string other = Path.Combine(root, "other");
            try
            {
                Directory.CreateDirectory(child);
                Directory.CreateDirectory(other);
                Directory.CreateDirectory(Path.Combine(root, "empty"));
                File.WriteAllText(Path.Combine(root, "top.txt"), "top");
                File.WriteAllText(Path.Combine(child, "one.txt"), "one");
                File.WriteAllText(Path.Combine(child, "two.txt"), "two");
                File.WriteAllText(Path.Combine(child, "ignored.woff2"), "font");
                File.WriteAllText(Path.Combine(other, "three.txt"), "three");

                var records = SearchHelper.GetFilesFast(root);
                CollectionAssert.AreEquivalent(new[] { "top.txt", "one.txt", "two.txt", "three.txt" },
                    records.Where(record => !record.IsDirectory).Select(record => record.Filename).ToArray());
                var directories = records.Where(record => record.IsDirectory).ToArray();
                CollectionAssert.AreEquivalent(new[] { child, other },
                    directories.Select(record => record.FullPath).ToArray());
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        [TestMethod]
        public void FileInventoryKeepsRealFilesAndDoesNotEnterJunctions()
        {
            string parent = Path.Combine(Path.GetTempPath(), "winpeas-search-" + Guid.NewGuid().ToString("N"));
            string root = Path.Combine(parent, "root");
            string external = Path.Combine(parent, "external");
            string real = Path.Combine(root, "real");
            string link = Path.Combine(root, "link");

            try
            {
                Directory.CreateDirectory(real);
                Directory.CreateDirectory(external);
                File.WriteAllText(Path.Combine(real, "local-review.txt"), "local");
                File.WriteAllText(Path.Combine(external, "linked-review.txt"), "linked");

                using (var process = new Process())
                {
                    process.StartInfo.FileName = "cmd.exe";
                    process.StartInfo.Arguments = "/d /c mklink /J \"" + link + "\" \"" + external + "\"";
                    process.StartInfo.UseShellExecute = false;
                    process.StartInfo.CreateNoWindow = true;
                    process.Start();
                    Assert.IsTrue(process.WaitForExit(5000), "Junction creation timed out.");
                    Assert.AreEqual(0, process.ExitCode, "Junction creation failed.");
                }

                var paths = SearchHelper.GetFilesFast(root, "*.txt").Select(file => file.FullPath).ToList();
                Assert.IsTrue(paths.Any(path => path.EndsWith("local-review.txt", StringComparison.OrdinalIgnoreCase)));
                Assert.IsFalse(paths.Any(path => path.EndsWith("linked-review.txt", StringComparison.OrdinalIgnoreCase)));
            }
            finally
            {
                if (Directory.Exists(link)) Directory.Delete(link);
                if (Directory.Exists(parent)) Directory.Delete(parent, true);
            }
        }

        [TestMethod]
        public void ReusedRegexesPreserveSearchContentResults()
        {
            const string pattern = @"(?i)(password|token)\s*[:=]\s*[^\s,;]+";
            string[] lines =
            {
                "user=alice password: Secret123 token=abc.def",
                "no credentials here",
                "PASSWORD = another-secret; token: second-token",
                "token=x token=y token=z"
            };

            var matchRegex = new Regex(pattern, RegexOptions.IgnoreCase, TimeSpan.FromSeconds(120));
            var captureRegex = new Regex(pattern, RegexOptions.IgnoreCase);

            foreach (string line in lines)
            {
                var singleUseResults = FileAnalysis.SearchContent(line, pattern, true);
                var reusedResults = FileAnalysis.SearchContent(line, pattern, matchRegex, captureRegex);
                CollectionAssert.AreEqual(singleUseResults, reusedResults);
            }

            CollectionAssert.AreEqual(
                new[] { "password: Secret123", "token=abc.def" },
                FileAnalysis.SearchContent(lines[0], pattern, matchRegex, captureRegex));
            Assert.AreEqual(0,
                FileAnalysis.SearchContent(lines[1], pattern, matchRegex, captureRegex).Count);
        }

        [TestMethod]
        public void ReusedRegexesPreserveMatchFilteringAndLimit()
        {
            const string pattern = @"\b\w+\b";
            const string line = "a bb ccc dddd eeeee ffffff ggggggg hhhhhhhh iiiiiiiii jjjjjjjjjj " +
                "kkkkkkkkkkk llllllllllll mmmmmmmmmmmmm nnnnnnnnnnnnnn";
            var matchRegex = new Regex(pattern, RegexOptions.None, TimeSpan.FromSeconds(120));
            var captureRegex = new Regex(pattern);

            var reusedResults = FileAnalysis.SearchContent(line, pattern, matchRegex, captureRegex);
            CollectionAssert.AreEqual(
                FileAnalysis.SearchContent(line, pattern, false),
                reusedResults);
            Assert.AreEqual(9, reusedResults.Count);
        }

        [TestMethod]
        public void CredentialFilenamePredicatePreservesLegacyMatches()
        {
            string[] names =
            {
                "credential.txt", "CREDENTIAL_backup.xml", "myPassword.kdbx",
                "PASSWORDS.csv", "service-account.txt", "pass-word.txt", "paſsword.txt",
                string.Empty
            };

            foreach (string name in names)
            {
                string lowered = name.ToLower();
                bool legacyMatch = Regex.IsMatch(lowered, ".*credential.*", RegexOptions.IgnoreCase) ||
                    Regex.IsMatch(lowered, ".*password.*", RegexOptions.IgnoreCase);
                Assert.AreEqual(legacyMatch, SearchHelper.IsCredentialFilename(name), name);
            }

            Assert.IsFalse(SearchHelper.IsCredentialFilename(null));
        }
    }
}
