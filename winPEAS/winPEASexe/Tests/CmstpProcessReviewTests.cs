using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using winPEAS.Info.ProcessInfo;

namespace winPEAS.Tests
{
    [TestClass]
    public class CmstpProcessReviewTests
    {
        private static Dictionary<string, string> Process(string name = "cmstp", string command = "") =>
            new Dictionary<string, string> {
                ["Name"] = name, ["ProcessID"] = "2", ["ExecutablePath"] = "", ["CommandLine"] = command
            };

        [TestMethod]
        public void EmptyOrIncompleteSnapshotsAreSafe()
        {
            Assert.AreEqual(0, CmstpProcessReview.Inspect(null, null).Observations.Count);
            var report = CmstpProcessReview.Inspect(new[] {
                null, new Dictionary<string, string>(), Process("worker")
            }, null);
            Assert.AreEqual(0, report.Observations.Count);
            Assert.IsFalse(report.Truncated);

            report = CmstpProcessReview.Inspect(new[] { Process("CMSTP.EXE", null) }, null);
            Assert.AreEqual(1, report.Observations.Count);
            Assert.AreEqual("", report.Observations[0].CommandLine);
            Assert.AreEqual(0, report.Observations[0].Reasons.Count);
        }

        [TestMethod]
        public void SilentSwitchesAreContextNotAnAbuseVerdict()
        {
            foreach (string command in new[] { "cmstp.exe /s", "cmstp.exe -AU" })
            {
                var observation = CmstpProcessReview.Inspect(new[] { Process(command: command) }, null).Observations[0];
                Assert.AreEqual(0, observation.Reasons.Count);
                Assert.IsTrue(observation.ArgumentStatus.Contains("legitimate installers"));
            }
            var unrelated = CmstpProcessReview.Inspect(
                new[] { Process(command: "cmstp.exe /something") }, null).Observations[0];
            Assert.AreEqual("", unrelated.ArgumentStatus);
        }

        [TestMethod]
        public void MalformedRootDoesNotHideLaterValidRoots()
        {
            string root = Path.Combine(Path.GetTempPath(), "peas-cmstp-review");
            string path = Path.Combine(root, "example.inf");
            Assert.IsTrue(CmstpProcessReview.IsUnderUserRoot(path, new[] { root + '\0', root }));
            Assert.IsTrue(CmstpProcessReview.IsUnderUserRoot(path, new[] { root, root + '\0' }));
            Assert.IsFalse(CmstpProcessReview.IsUnderUserRoot(path, new[] { root + '\0' }));
        }

        [TestMethod]
        public void RootComparisonRequiresAnAbsolutePathAndDirectoryBoundary()
        {
            string root = Path.Combine(Path.GetTempPath(), "peas-cmstp-review");
            Assert.IsTrue(CmstpProcessReview.IsUnderUserRoot(Path.Combine(root, "example.inf"), new[] { root }));
            Assert.IsFalse(CmstpProcessReview.IsUnderUserRoot(Path.Combine(root + "-other", "example.inf"), new[] { root }));
            Assert.IsFalse(CmstpProcessReview.IsUnderUserRoot("relative.inf", new[] { root }));
            Assert.IsFalse(CmstpProcessReview.IsUnderUserRoot(@"\\server\share\example.inf", new[] { root }));
            Assert.IsFalse(CmstpProcessReview.IsUnderUserRoot("//server/share/example.inf", new[] { root }));
            Assert.IsFalse(CmstpProcessReview.IsUnderUserRoot(root + '\0', new[] { root }));
            Assert.IsFalse(CmstpProcessReview.IsUnderUserRoot(new string('x', 4097), new[] { root }));
            Assert.IsFalse(CmstpProcessReview.IsUnderUserRoot(null, new[] { root }));
            Assert.IsFalse(CmstpProcessReview.IsUnderUserRoot(root, null));
        }

        [TestMethod]
        public void InfArgumentsAreCheckedWithoutReadingFiles()
        {
            string root = Path.Combine(Path.GetPathRoot(Path.GetTempPath()), "peas-cmstp-review");
            foreach (string argument in new[] {
                Path.Combine(root, "example.inf"), "\"" + Path.Combine(root, "example file.INF") + "\""
            })
            {
                var observation = CmstpProcessReview.Inspect(new[] {
                    Process(command: "cmstp.exe /s " + argument)
                }, new[] { root }).Observations[0];
                Assert.AreEqual(1, observation.Reasons.Count);
                Assert.IsTrue(observation.Reasons[0].StartsWith("INF argument"));
                Assert.IsTrue(observation.Signature.StartsWith("Signature not checked"));
            }
            var relative = CmstpProcessReview.Inspect(new[] {
                Process(command: "cmstp.exe relative.inf")
            }, new[] { root }).Observations[0];
            Assert.AreEqual(0, relative.Reasons.Count);
        }

        [TestMethod]
        public void OversizedCommandLinesAreNotInspected()
        {
            var observation = CmstpProcessReview.Inspect(new[] {
                Process(command: "cmstp.exe /s " + new string('x', 16384))
            }, null).Observations[0];
            Assert.IsTrue(observation.ArgumentStatus.Contains("exceeds inspection limit"));
            Assert.AreEqual(0, observation.Reasons.Count);
        }

        [TestMethod]
        public void SnapshotLimitOnlyReportsTruncationWhenRecordsWereOmitted()
        {
            var processes = new List<Dictionary<string, string>>();
            for (int i = 0; i < 4096; i++) processes.Add(Process("worker"));
            Assert.IsFalse(CmstpProcessReview.Inspect(processes, null).Truncated);
            processes.Add(Process());
            var report = CmstpProcessReview.Inspect(processes, null);
            Assert.IsTrue(report.Truncated);
            Assert.AreEqual(0, report.Observations.Count);
        }

        [TestMethod]
        public void ObservationLimitOnlyReportsTruncationWhenRecordsWereOmitted()
        {
            var processes = new List<Dictionary<string, string>>();
            for (int i = 0; i < 8; i++) processes.Add(Process());
            var report = CmstpProcessReview.Inspect(processes, null);
            Assert.AreEqual(8, report.Observations.Count);
            Assert.IsFalse(report.Truncated);
            processes.Add(Process());
            report = CmstpProcessReview.Inspect(processes, null);
            Assert.AreEqual(8, report.Observations.Count);
            Assert.IsTrue(report.Truncated);
        }

        [TestMethod]
        public void MissingOrAmbiguousParentMetadataIsRejected()
        {
            var parent = Process("java");
            parent["ProcessID"] = "1";
            var child = Process();
            child["ParentProcessID"] = "1";
            Assert.IsFalse(CmstpProcessReview.IsPlausibleParent(null, child));
            Assert.IsFalse(CmstpProcessReview.IsPlausibleParent(parent, child));
            parent["CreationDate"] = "20260101000000.000000+000";
            child["CreationDate"] = "2026010100000*.000000+000";
            Assert.IsFalse(CmstpProcessReview.IsPlausibleParent(parent, child));
            child["ProcessID"] = "1";
            Assert.IsFalse(CmstpProcessReview.IsPlausibleParent(parent, child));
        }

        [TestMethod]
        public void ParentCreationTimePreventsPidReuseMisattributionOnWindows()
        {
            if (Path.DirectorySeparatorChar != '\\')
                Assert.Inconclusive("System.Management timestamp conversion requires Windows.");
            var parent = Process("java");
            parent["ProcessID"] = "1";
            parent["CreationDate"] = "20260101000000.000000+000";
            var child = Process();
            child["ParentProcessID"] = "1";
            child["CreationDate"] = "20260101000001.000000+000";
            Assert.IsTrue(CmstpProcessReview.IsPlausibleParent(parent, child));
            var observation = CmstpProcessReview.Inspect(new[] { parent, child }, null).Observations[0];
            Assert.IsTrue(observation.Parent.StartsWith("java(1)"));
            Assert.AreEqual(1, observation.Reasons.Count);
            parent["CreationDate"] = "20260101000002.000000+000";
            Assert.IsFalse(CmstpProcessReview.IsPlausibleParent(parent, child));
        }
    }
}
