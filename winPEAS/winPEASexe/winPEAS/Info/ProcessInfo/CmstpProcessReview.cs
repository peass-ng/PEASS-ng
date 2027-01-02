using System;
using System.Collections.Generic;
using System.IO;
using System.Management;
using System.Text.RegularExpressions;
using winPEAS.Helpers;

namespace winPEAS.Info.ProcessInfo
{
    internal sealed class CmstpProcessObservation
    {
        internal string ProcessId;
        internal string Path;
        internal string CommandLine;
        internal string ArgumentStatus = "";
        internal string Parent = "unknown (missing, inaccessible, or PID reuse could not be excluded)";
        internal string Signature = "Signature not checked: path is not a verified local system path.";
        internal readonly List<string> Reasons = new List<string>();
    }

    internal sealed class CmstpProcessReview
    {
        internal readonly List<CmstpProcessObservation> Observations = new List<CmstpProcessObservation>();
        internal bool Truncated;

        private static readonly HashSet<string> UnusualParents = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "java", "javaw", "powershell", "pwsh", "winword", "excel", "powerpnt", "outlook", "msaccess",
            "chrome", "msedge", "firefox", "iexplore", "brave", "opera", "vivaldi", "wscript", "cscript", "mshta"
        };
        private static readonly Regex InstallSwitch = new Regex(@"(?:^|\s)[/-](?:s|au)(?=\s|$)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(50));
        private static readonly Regex InfArgument = new Regex(
            "(?:\"(?<path>[^\"]+\\.inf)\"|(?<path>[^\\s\"]+\\.inf))(?=\\s|$)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(50));

        private static string Get(Dictionary<string, string> process, string key)
        {
            return process != null && process.TryGetValue(key, out string value) ? value ?? "" : "";
        }

        // Location heuristics only: no ACL assertion, file traversal, or INF reads.
        internal static bool IsUnderUserRoot(string path, IEnumerable<string> roots)
        {
            if (string.IsNullOrWhiteSpace(path) || roots == null || path.Length > 4096) return false;
            try
            {
                path = Environment.ExpandEnvironmentVariables(path);
                if (!Path.IsPathRooted(path) || path.StartsWith(@"\\", StringComparison.Ordinal) ||
                    path.StartsWith("//", StringComparison.Ordinal)) return false;
                // On Windows IsPathRooted also accepts drive-relative and root-relative paths;
                // their interpretation would require the target process's working directory.
                if (Path.DirectorySeparatorChar == '\\' && Path.GetPathRoot(path).Length != 3) return false;
                path = Path.GetFullPath(path);
                foreach (string root in roots)
                {
                    if (string.IsNullOrWhiteSpace(root)) continue;
                    try
                    {
                        if (!Path.IsPathRooted(root)) continue;
                        string prefix = Path.GetFullPath(root).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
                        if (path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return true;
                    }
                    catch (ArgumentException) { /* An invalid root must not hide later valid roots. */ }
                    catch (NotSupportedException) { /* Ignore unsupported path formats. */ }
                    catch (PathTooLongException) { /* Ignore roots that cannot be normalized. */ }
                }
            }
            catch { /* Malformed paths are unknown, not proof of a writable location. */ }
            return false;
        }

        internal static bool IsPlausibleParent(Dictionary<string, string> parent, Dictionary<string, string> child)
        {
            if (parent == null || Get(parent, "ProcessID") == Get(child, "ProcessID") ||
                Get(parent, "ProcessID") != Get(child, "ParentProcessID") ||
                Get(parent, "CreationDate").Contains("*") || Get(child, "CreationDate").Contains("*")) return false;
            try
            {
                DateTime parentTime = ManagementDateTimeConverter.ToDateTime(Get(parent, "CreationDate"));
                DateTime childTime = ManagementDateTimeConverter.ToDateTime(Get(child, "CreationDate"));
                return parentTime.ToUniversalTime() <= childTime.ToUniversalTime();
            }
            catch { return false; }
        }

        internal static CmstpProcessReview Inspect(IEnumerable<Dictionary<string, string>> processes, string[] userRoots)
        {
            var report = new CmstpProcessReview();
            if (processes == null) return report;
            var snapshot = new List<Dictionary<string, string>>();
            var byId = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
            foreach (var process in processes)
            {
                if (snapshot.Count >= 4096) { report.Truncated = true; break; }
                snapshot.Add(process);
                string id = Get(process, "ProcessID");
                if (id.Length > 0) byId[id] = process;
            }

            var signatures = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var process in snapshot)
            {
                string name = Get(process, "Name");
                if (!string.Equals(name, "cmstp", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(name, "cmstp.exe", StringComparison.OrdinalIgnoreCase)) continue;
                if (report.Observations.Count >= 8) { report.Truncated = true; break; }
                var observation = new CmstpProcessObservation {
                    ProcessId = Get(process, "ProcessID"), Path = Get(process, "ExecutablePath"),
                    CommandLine = Get(process, "CommandLine")
                };
                report.Observations.Add(observation);
                if (byId.TryGetValue(Get(process, "ParentProcessID"), out var parent) && IsPlausibleParent(parent, process))
                {
                    string parentName = Get(parent, "Name");
                    observation.Parent = parentName + "(" + Get(parent, "ProcessID") + "): " + Get(parent, "ExecutablePath");
                    if (UnusualParents.Contains(parentName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                        ? parentName.Substring(0, parentName.Length - 4) : parentName))
                        observation.Reasons.Add("Unusual Java, shell, script, Office, or browser parent.");
                    if (IsUnderUserRoot(Get(parent, "ExecutablePath"), userRoots))
                        observation.Reasons.Add("Parent executable is under a profile/temporary location (ACL not verified).");
                }
                if (IsUnderUserRoot(observation.Path, userRoots))
                    observation.Reasons.Add("CMSTP-named executable is under a profile/temporary location; possible masquerading.");
                if (observation.CommandLine.Length <= 16384)
                {
                    try
                    {
                        if (InstallSwitch.IsMatch(observation.CommandLine))
                            observation.ArgumentStatus = "Silent/automatic install switch observed; legitimate installers also use these switches.";
                        foreach (Match match in InfArgument.Matches(observation.CommandLine))
                            if (IsUnderUserRoot(match.Groups["path"].Value, userRoots))
                            {
                                observation.Reasons.Add("INF argument is under a profile/temporary location (ACL and contents not verified).");
                                break;
                            }
                    }
                    catch (RegexMatchTimeoutException) { observation.ArgumentStatus = "Argument inspection timed out; arguments are unknown."; }
                }
                else observation.ArgumentStatus = "Command line exceeds inspection limit; arguments are unknown.";

                // Verify only expected local system images; never follow command-line file paths.
                string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
                bool expectedPath = !string.IsNullOrEmpty(windows) &&
                    (string.Equals(observation.Path, Path.Combine(windows, @"System32\cmstp.exe"), StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(observation.Path, Path.Combine(windows, @"SysWOW64\cmstp.exe"), StringComparison.OrdinalIgnoreCase));
                if (expectedPath && ProcessModuleDirectoryReview.IsFixedUnreparsedDirectory(Path.GetDirectoryName(observation.Path)))
                {
                    if (!signatures.TryGetValue(observation.Path, out string signature))
                    {
                        try
                        {
                            var file = new FileInfo(observation.Path);
                            if ((file.Attributes & FileAttributes.ReparsePoint) == 0 && file.Length <= 16 * 1024 * 1024)
                            {
                                AuthenticodeHelper.Verify(observation.Path, out string status);
                                signature = "Expected system path; cached/offline Authenticode: " + status +
                                    " (catalog-only signing may not be resolved).";
                            }
                            else signature = "Signature not checked: reparse point or image-size limit.";
                        }
                        catch (Exception ex) { signature = "Signature unavailable: " + ex.Message; }
                        signatures[observation.Path] = signature;
                    }
                    observation.Signature = signature;
                }
            }
            return report;
        }
    }
}
