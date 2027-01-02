using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using winPEAS.Helpers;
using winPEAS.Helpers.Search;
using winPEAS.Info.FilesInfo;
using static winPEAS.Helpers.YamlConfig.YamlConfig.SearchParameters;

namespace winPEAS.Checks
{

    internal class FileAnalysis : ISystemCheck
    {
        private const int ListFileLimit = 70;
        // Only these YAML categories opt into path filtering on Windows. Other
        // categories retain their established filename-only behavior.
        private static readonly HashSet<string> ScopedSensitiveFileSearchNames =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "Splunk", "Solar-PuTTY session stores", "Gitea", "Gitea database",
                "Backdrop CMS settings candidates", "LimeSurvey", "PSWM vault candidates",
                "PrestaShop database settings candidates", "ChangeDetection backup candidates",
                "WonderCMS", "Pluck CMS", "Grafana", "Duplicati server state",
                "Openfire local configuration and database", "Minecraft plugin JAR candidates",
                "IIS default webroot backup archive candidates", "TeamCity change patch candidates",
                "Redis Windows service configuration candidates",
                "FileZilla Server legacy configuration candidates",
                "NSClient configuration candidates"
            };

        internal const int MaxTeamCityChangeFiles = 32;
        internal const int MaxTeamCityChangeEntries = 256;

        // Add only top-level change patches from a conventional local data directory.
        // The normal user-profile .BuildServer path is already in RootDirUsers.
        internal static List<CustomFileInfo> ProbeTeamCityChanges(string commonDataPath, out bool isPartial)
        {
            isPartial = false;
            var files = new List<CustomFileInfo>();
            if (string.IsNullOrWhiteSpace(commonDataPath)) return files;
            try
            {
                string basePath = Path.GetFullPath(commonDataPath);
                string root = Path.GetPathRoot(basePath);
                if (!SqlSetupConfigurationIndicator.IsFixedDriveRoot(root) ||
                    new DriveInfo(root).DriveType != DriveType.Fixed ||
                    !IsPlainLocalDirectoryChain(basePath)) return files;

                string changes = basePath;
                foreach (string part in new[] { "JetBrains", "TeamCity", "system", "changes" })
                {
                    changes = Path.Combine(changes, part);
                    if (!IsPlainDirectoryAttributes(File.GetAttributes(changes))) return files;
                }

                var timer = Stopwatch.StartNew();
                int inspected = 0;
                foreach (string path in Directory.EnumerateFileSystemEntries(changes, "*", SearchOption.TopDirectoryOnly))
                {
                    if (timer.ElapsedMilliseconds >= 500 || inspected++ >= MaxTeamCityChangeEntries ||
                        files.Count >= MaxTeamCityChangeFiles)
                    {
                        isPartial = true;
                        break;
                    }
                    if (!Path.GetFileName(path).EndsWith(".changes.diff", StringComparison.OrdinalIgnoreCase))
                        continue;
                    var info = new FileInfo(path);
                    if ((info.Attributes & (FileAttributes.ReparsePoint | FileAttributes.Directory)) != 0)
                        continue;
                    files.Add(new CustomFileInfo(info.Name, info.Extension, info.FullName, info.Length, false));
                }
            }
            catch (DirectoryNotFoundException) { }
            catch (FileNotFoundException) { }
            catch (Exception) { isPartial = true; }
            return files;
        }

        internal static bool IsPlainDirectoryAttributes(FileAttributes attributes)
        {
            return (attributes & FileAttributes.Directory) != 0 &&
                (attributes & FileAttributes.ReparsePoint) == 0;
        }

        private static bool IsPlainLocalDirectoryChain(string path)
        {
            string root = Path.GetPathRoot(path);
            string relative = path.Substring(root.Length).TrimEnd(Path.DirectorySeparatorChar);
            string[] parts = relative.Split(new[] { Path.DirectorySeparatorChar },
                StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length > 12) return false;
            string current = root;
            foreach (string part in parts)
            {
                if (part == "." || part == "..") return false;
                current = Path.Combine(current, part);
                if (!IsPlainDirectoryAttributes(File.GetAttributes(current))) return false;
            }
            return true;
        }

        public string[] MitreAttackIds { get; } = new[] { "T1552.001", "T1083" };

        public void PrintInfo(bool isDebug)
        {
            Beaprint.GreatPrint("File Analysis", "T1552.001,T1083");

            new List<Action>
            {
                PrintYAMLSearchFiles,
                PrintYAMLRegexesSearchFiles
            }.ForEach(action => CheckRunner.Run(action, isDebug));
        }

        private static List<CustomFileInfo> InitializeFileSearch(bool useProgramFiles = true)
        {
            var files = new List<CustomFileInfo>();
            var systemDrive = $"{SearchHelper.SystemDrive}\\";

            List<string> directories = new List<string>()
            {
                @$"{systemDrive}inetpub",
                @$"{systemDrive}usr\etc\snmp",
                // Windows Kubernetes nodes commonly keep kubelet, kube-proxy,
                // CNI, and runtime state below these Unix-like paths.
                @$"{systemDrive}etc",
                @$"{systemDrive}var",
                @$"{systemDrive}run",
                @$"{systemDrive}windows\temp",
                @$"{systemDrive}xampp",
            };

            List<string> wildcardDirectories = new List<string>()
                {
                    "apache*",
                    "tomcat*",
                };

            foreach (var wildcardDirectory in wildcardDirectories)
            {
                directories.AddRange(Directory.GetDirectories(systemDrive, wildcardDirectory, SearchOption.TopDirectoryOnly));
            }

            foreach (var directory in directories)
            {
                files.AddRange(SearchHelper.GetFilesFast(directory, "*", isFoldersIncluded: true));
            }

            files.AddRange(SearchHelper.RootDirUsers);
            // files.AddRange(SearchHelper.RootDirCurrentUser); // not needed, it's contained within RootDirUsers
            files.AddRange(SearchHelper.DocumentsAndSettings);
            files.AddRange(SearchHelper.GroupPolicyHistory);    // TODO maybe not needed here
            if (useProgramFiles)
            {
                files.AddRange(SearchHelper.ProgramFiles);
                files.AddRange(SearchHelper.ProgramFilesX86);
            }

            return files;
        }

        private static bool[] Search(List<CustomFileInfo> files, string fileName, FileSettings fileSettings, ref int resultsCount, string searchName, bool somethingFound)
        {
            if (Checks.IsDebug)
                Beaprint.PrintDebugLine($"Searching for {fileName}");

            bool isRegexSearch = fileName.Contains("*");
            bool isFolder = fileSettings.files != null;
            string pattern = string.Empty;


            if (isRegexSearch)
            {
                pattern = GetRegexpFromString(fileName);
            }

            if (files.Count == 0) return new bool[] { false, somethingFound };

            // These literal search terms do not depend on the inventory entry.
            string exactFileName = !isFolder && pattern == string.Empty ? fileName.ToLower() : null;
            string exactFolder = isFolder && pattern == string.Empty ? $"\\{fileName}\\" : null;

            foreach (var file in files)
            {
                bool isFileFound = false;

                if (isFolder)
                {
                    if (pattern == string.Empty)
                    {
                        isFileFound = file.FullPath.ToLower().Contains(exactFolder);
                    }
                    else
                    {
                        foreach (var fold in file.FullPath.Split('\\').Skip(1))
                        {   
                            try
                            {
                                isFileFound = Regex.IsMatch(fold, pattern, RegexOptions.IgnoreCase, TimeSpan.FromSeconds(20));
                                if (isFileFound) break;
                            }
                            catch (RegexMatchTimeoutException)
                            {
                                if (Checks.IsDebug)
                                {
                                    Beaprint.GrayPrint($"The file in folder regex {pattern} had a timeout in {fold} (ReDoS avoided but regex unchecked in a file)");
                                }
                            }
                        }
                    }
                }
                else
                {
                    if (pattern == String.Empty)
                    {
                        isFileFound = file.Filename.ToLower() == exactFileName;
                    }
                    else
                    {
                        try
                        {
                            isFileFound = Regex.IsMatch(file.Filename, pattern, RegexOptions.IgnoreCase, TimeSpan.FromSeconds(20));
                        }
                        catch (RegexMatchTimeoutException)
                        {
                            if (Checks.IsDebug)
                            {
                                Beaprint.GrayPrint($"The file regex {pattern} had a timeout in {file.Filename} (ReDoS avoided but regex unchecked in a file)");
                            }
                        }
                    }
                }


                if (isFileFound)
                {
                    // Scope only opted-in YAML selectors; other records retain
                    // their established Windows matching behavior.
                    if (!MatchesScopedSensitiveFilePath(searchName, file.FullPath,
                        fileSettings.check_extra_path)) continue;

                    if (!somethingFound)
                    {
                        Beaprint.MainPrint($"Found {searchName} Files", "T1552.001");
                        somethingFound = true;
                    }

                    if (!isFolder)
                    {
                        var isProcessed = ProcessResult(file, fileSettings, ref resultsCount);
                        if (!isProcessed)
                        {
                            return new bool[] { true, somethingFound };
                        }
                    }
                    // there are inner sections
                    else
                    {
                        foreach (var innerFileToSearch in fileSettings.files)
                        {
                            List<CustomFileInfo> one_file_list = new List<CustomFileInfo>() { file };
                            Search(one_file_list, innerFileToSearch.name, innerFileToSearch.value, ref resultsCount, searchName, somethingFound);
                        }
                    }
                }
            }


            return new bool[] { false, somethingFound };
        }

        internal static bool MatchesScopedSensitiveFilePath(string searchName, string path,
            string extraPathPattern)
        {
            if (!ScopedSensitiveFileSearchNames.Contains(searchName ?? string.Empty))
                return true;
            if (string.IsNullOrEmpty(extraPathPattern))
            {
                // Preserve existing Splunk behavior and Grafana's grafana.ini;
                // a new Grafana database without a path pattern fails closed.
                if (string.Equals(searchName, "Splunk", StringComparison.OrdinalIgnoreCase))
                    return true;
                if (!string.Equals(searchName, "Grafana", StringComparison.OrdinalIgnoreCase) ||
                    string.IsNullOrWhiteSpace(path)) return false;
                string portablePath = path.Replace('\\', '/');
                return string.Equals(portablePath, "grafana.ini", StringComparison.OrdinalIgnoreCase) ||
                    portablePath.EndsWith("/grafana.ini", StringComparison.OrdinalIgnoreCase);
            }
            if (string.IsNullOrWhiteSpace(path)) return false;
            try
            {
                return Regex.IsMatch(path.Replace('\\', '/'), extraPathPattern,
                    RegexOptions.IgnoreCase, TimeSpan.FromMilliseconds(100));
            }
            catch (ArgumentException) { return false; }
            catch (RegexMatchTimeoutException) { return false; }
        }

        public static List<string> SearchContent(string text, string regex_str, bool caseinsensitive)
        {
            try
            {
                Regex matchRegex;
                Regex captureRegex;
                CreateSearchRegexes(regex_str, caseinsensitive, out matchRegex, out captureRegex);
                return SearchContent(text, regex_str, matchRegex, captureRegex);
            }
            catch (Exception e)
            {
                Beaprint.GrayPrint($"Error looking for regex {regex_str} inside files: {e}");
                return new List<string>();
            }
        }

        private static void CreateSearchRegexes(string regex, bool caseInsensitive,
            out Regex matchRegex, out Regex captureRegex)
        {
            // Keep the existing two-regex behavior: the initial IsMatch is bounded,
            // while Matches retains its established options and timeout behavior.
            string pattern = NormalizeRegexPattern(regex.Trim());
            RegexOptions options = caseInsensitive ? RegexOptions.IgnoreCase : RegexOptions.None;
            matchRegex = new Regex(pattern, options, TimeSpan.FromSeconds(120));
            captureRegex = new Regex(pattern, options);
        }

        private static string NormalizeRegexPattern(string pattern)
        {
            if (pattern.IndexOf("(?P", StringComparison.Ordinal) < 0)
            {
                return pattern;
            }

            var normalized = new StringBuilder(pattern.Length);
            bool inCharacterClass = false;
            bool characterClassStart = false;
            for (int i = 0; i < pattern.Length; i++)
            {
                char current = pattern[i];
                if (current == '\\' && i + 1 < pattern.Length)
                {
                    normalized.Append(current).Append(pattern[i + 1]);
                    i++;
                    characterClassStart = false;
                    continue;
                }
                if (inCharacterClass)
                {
                    normalized.Append(current);
                    if (current == ']' && !characterClassStart)
                    {
                        inCharacterClass = false;
                    }
                    else if (current != '^' || !characterClassStart)
                    {
                        characterClassStart = false;
                    }
                    continue;
                }
                if (current == '[')
                {
                    inCharacterClass = true;
                    characterClassStart = true;
                    normalized.Append(current);
                    continue;
                }
                if (current == '(' && i + 3 < pattern.Length &&
                    pattern[i + 1] == '?' && pattern[i + 2] == 'P')
                {
                    if (pattern[i + 3] == '<')
                    {
                        normalized.Append("(?<");
                        i += 3;
                        continue;
                    }
                    if (pattern[i + 3] == '=')
                    {
                        int closeIndex = pattern.IndexOf(')', i + 4);
                        if (closeIndex > i + 4)
                        {
                            normalized.Append("\\k<")
                                .Append(pattern, i + 4, closeIndex - i - 4)
                                .Append('>');
                            i = closeIndex;
                            continue;
                        }
                    }
                }
                normalized.Append(current);
            }
            return normalized.ToString();
        }

        internal static List<string> SearchContent(string text, string regex,
            Regex matchRegex, Regex captureRegex)
        {
            List<string> foundMatches = new List<string>();
            try
            {
                try
                {
                    if (!matchRegex.IsMatch(text)) return foundMatches;
                }
                catch (RegexMatchTimeoutException)
                {
                    if (Checks.IsDebug)
                    {
                        Beaprint.GrayPrint($"The regex {regex} had a timeout (ReDoS avoided but regex unchecked in a file)");
                    }
                    return foundMatches;
                }

                int cont = 0;
                foreach (Match match in captureRegex.Matches(text))
                {
                    if (cont > 10) break;

                    if (match.Value.Length < 400 && match.Value.Trim().Length > 2)
                        foundMatches.Add(match.Value);

                    cont++;
                }
            }
            catch (Exception e)
            {
                Beaprint.GrayPrint($"Error looking for regex {regex} inside files: {e}");
            }

            return foundMatches;
        }

        private static void PrintYAMLSearchFiles()
        {
            try
            {
                var files = InitializeFileSearch();
                // SQL setup media is often staged directly below the system drive.
                // Probe only immediate SQL* directories and their immediate children.
                SqlSetupCandidateInventory sqlSetup = SqlSetupConfigurationIndicator.ScanDriveRoot(
                    SearchHelper.SystemDrive + "\\");
                files.InsertRange(0, sqlSetup.Files);
                if (sqlSetup.Partial)
                    Beaprint.GrayPrint("SQL setup file probe was partial (directory or time limit).");
                bool teamCityPartial;
                files.InsertRange(0, ProbeTeamCityChanges(
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                    out teamCityPartial));
                if (teamCityPartial)
                    Beaprint.GrayPrint("TeamCity change patch probe was partial (directory-entry, file, or time limit).");
                //var folders = files.Where(f => f.IsDirectory).ToList();
                var config = Checks.YamlConfig;
                var defaults = config.defaults;
                var searchItems = config.search.Where(i => !(i.value.disable != null && i.value.disable.Contains("winpeas")));

                foreach (var searchItem in searchItems)
                {
                    var searchName = searchItem.name;
                    var value = searchItem.value;
                    var searchConfig = value.config;
                    bool somethingFound = false;

                    CheckRunner.Run(() =>
                    {
                        int resultsCount = 0;
                        bool[] results;
                        bool isSearchFinished = false;

                        foreach (var file in value.files)
                        {
                            var fileName = file.name.ToLower();
                            var fileSettings = file.value;

                            results = Search(files, fileName, fileSettings, ref resultsCount, searchName, somethingFound);

                            isSearchFinished = results[0];
                            somethingFound = results[1];

                            if (isSearchFinished)
                            {
                                break;
                            }
                        }
                    }, Checks.IsDebug);
                }
            }
            catch (Exception)
            {
            }
        }

        private static void PrintYAMLRegexesSearchFiles()
        {
            try
            {
                //List<string> extra_no_extensions = new List<string>() { ".msi", ".exe", ".dll", ".pyc", ".pyi", ".lnk", ".css", ".hyb", ".etl", ".mo", ".xrm-ms", ".idl", ".vsix", ".mui", ".qml", ".tt" };

                List<string> valid_extensions = new List<string>() {
                    // text
                    ".txt", ".text", ".md", ".markdown", ".toml", ".rtf",

                    // config
                    ".cnf", ".conf", ".config", ".json", ".yml", ".yaml", ".xml", ".xaml", 

                    // dev
                    ".py", ".js", ".html", ".c", ".cpp", ".pl", ".rb", ".smali", ".java", ".php", ".bat", ".ps1",

                    // hidden
                    ".id_rsa", ".id_dsa", ".bash_history", ".rsa",
                };

                List<string> invalid_names = new List<string>()
                {
                    "eula.rtf", "changelog.md"
                };

                if (Checks.IsDebug)
                    Beaprint.PrintDebugLine("Looking for secrets inside files via regexes");

                // No dirs, less than 1MB, only interesting extensions and not false positives files.
                var files = InitializeFileSearch(Checks.SearchProgramFiles).Where(f => !f.IsDirectory && valid_extensions.Contains(f.Extension.ToLower()) && !invalid_names.Contains(f.Filename.ToLower()) && f.Size > 0 && f.Size < Checks.MaxRegexFileSize).ToList();
                var config = Checks.RegexesYamlConfig; // Get yaml info
                Dictionary<string, Dictionary<string, Dictionary<string, List<string>>>> foundRegexes = new Dictionary<string, Dictionary<string, Dictionary<string, List<string>>>> { };

                if (Checks.IsDebug)
                {
                    Beaprint.PrintDebugLine($"Searching regexes in {files.Count} files");
                    valid_extensions.ForEach(ext =>
                    {
                        int cont = 0;
                        files.ForEach(f =>
                        {
                            if (f.Extension.ToLower() == ext.ToLower())
                                cont++;
                        });
                        Beaprint.PrintDebugLine($"Found {cont} files with ext {ext}");
                    });

                }

                /*
                 * Useful for debbugging purposes to see the common file extensions found
                Dictionary <string, int> dict_str = new Dictionary<string, int>();
                foreach (var f in files)
                {
                    if (dict_str.ContainsKey(f.Extension))
                        dict_str[f.Extension] += 1;
                    else
                        dict_str[f.Extension] = 1;
                }

                var sortedDict = from entry in dict_str orderby entry.Value descending select entry;

                foreach (KeyValuePair<string, int> kvp in sortedDict)
                {
                    Console.WriteLine(string.Format("Key = {0}, Value = {1}", kvp.Key, kvp.Value));
                }*/

                //double pb = 0;
                //using (var progress = new ProgressBar())
                //{
                //    CheckRunner.Run(() =>
                //    {
                //        int num_threads = 8;
                //        try
                //        {
                //            num_threads = Environment.ProcessorCount;
                //        }
                //        catch (Exception ex) { }

                //        Parallel.ForEach(files, new ParallelOptions { MaxDegreeOfParallelism = num_threads }, f =>
                //        {

                //            foreach (var regex_obj in config.regular_expresions)
                //            {
                //                foreach (var regex in regex_obj.regexes)
                //                {
                //                    if (regex.disable != null && regex.disable.ToLower().Contains("winpeas"))
                //                    {
                //                        continue;
                //                    }

                //                    List<string> results = new List<string> { };

                //                    var timer = new Stopwatch();
                //                    if (Checks.IsDebug)
                //                    {
                //                        timer.Start();
                //                    }


                //                    try
                //                    {
                //                        string text = File.ReadAllText(f.FullPath);

                //                        results = SearchContent(text, regex.regex, (bool)regex.caseinsensitive);
                //                        if (results.Count > 0)
                //                        {
                //                            if (!foundRegexes.ContainsKey(regex_obj.name)) foundRegexes[regex_obj.name] = new Dictionary<string, Dictionary<string, List<string>>> { };
                //                            if (!foundRegexes[regex_obj.name].ContainsKey(regex.name)) foundRegexes[regex_obj.name][regex.name] = new Dictionary<string, List<string>> { };

                //                            foundRegexes[regex_obj.name][regex.name][f.FullPath] = results;
                //                        }
                //                    }
                //                    catch (System.IO.IOException)
                //                    {
                //                        // Cannot read the file
                //                    }

                //                    if (Checks.IsDebug)
                //                    {
                //                        timer.Stop();

                //                        TimeSpan timeTaken = timer.Elapsed;
                //                        if (timeTaken.TotalMilliseconds > 20000)
                //                            Beaprint.PrintDebugLine($"\nThe regex {regex.regex} took {timeTaken.TotalMilliseconds}s in {f.FullPath}");
                //                    }
                //                }
                //            }
                //            pb += (double)100 / files.Count;
                //            progress.Report(pb / 100); //Value must be in [0..1] range
                //        });
                //    }, Checks.IsDebug);
                //}


                double pb = 0;
                using (var progress = new ProgressBar())
                {
                    CheckRunner.Run(() =>
                    {
                        int num_threads = 8;
                        try
                        {
                            num_threads = Environment.ProcessorCount;
                        }
                        catch (Exception) { }

                        Parallel.ForEach(files, new ParallelOptions { MaxDegreeOfParallelism = num_threads }, f =>
                        {
                            foreach (var regex_obj in config.regular_expresions)
                            {
                                foreach (var regex in regex_obj.regexes)
                                {
                                    if (regex.disable != null && regex.disable.ToLower().Contains("winpeas"))
                                    {
                                        continue;
                                    }

                                    Dictionary<string, List<string>> fileResults = new Dictionary<string, List<string>>();

                                    var timer = new Stopwatch();
                                    if (Checks.IsDebug)
                                    {
                                        timer.Start();
                                    }

                                    try
                                    {
                                        Regex matchRegex = null;
                                        Regex captureRegex = null;
                                        try
                                        {
                                            CreateSearchRegexes(regex.regex, (bool)regex.caseinsensitive,
                                                out matchRegex, out captureRegex);
                                        }
                                        catch (Exception)
                                        {
                                            // Preserve the established per-line error handling for malformed patterns.
                                            matchRegex = null;
                                            captureRegex = null;
                                        }

                                        using (StreamReader sr = new StreamReader(f.FullPath))
                                        {
                                            string line;
                                            while ((line = sr.ReadLine()) != null)
                                            {
                                                List<string> results = matchRegex == null
                                                    ? SearchContent(line, regex.regex, (bool)regex.caseinsensitive)
                                                    : SearchContent(line, regex.regex, matchRegex, captureRegex);
                                                if (results.Count > 0)
                                                {
                                                    if (!fileResults.ContainsKey(f.FullPath))
                                                    {
                                                        fileResults[f.FullPath] = new List<string>();
                                                    }
                                                    fileResults[f.FullPath].AddRange(results);
                                                }
                                            }
                                        }

                                        if (fileResults.Count > 0)
                                        {
                                            if (!foundRegexes.ContainsKey(regex_obj.name)) foundRegexes[regex_obj.name] = new Dictionary<string, Dictionary<string, List<string>>> { };
                                            if (!foundRegexes[regex_obj.name].ContainsKey(regex.name)) foundRegexes[regex_obj.name][regex.name] = new Dictionary<string, List<string>> { };

                                            foundRegexes[regex_obj.name][regex.name] = fileResults;
                                        }
                                    }
                                    catch (System.IO.IOException)
                                    {
                                        // Cannot read the file
                                    }

                                    if (Checks.IsDebug)
                                    {
                                        timer.Stop();

                                        TimeSpan timeTaken = timer.Elapsed;
                                        if (timeTaken.TotalMilliseconds > 10000)
                                            Beaprint.PrintDebugLine($"\nThe regex {regex.regex} took {timeTaken.TotalMilliseconds}ms in {f.FullPath}");
                                    }
                                }
                            }
                            pb += (double)100 / files.Count;
                            progress.Report(pb / 100); //Value must be in [0..1] range
                        });
                    }, Checks.IsDebug);
                }


                // Print results
                foreach (KeyValuePair<string, Dictionary<string, Dictionary<string, List<string>>>> item in foundRegexes)
                {
                    foreach (KeyValuePair<string, Dictionary<string, List<string>>> item2 in item.Value)
                    {
                        string masterCategory = item.Key;
                        string regexCategory = item2.Key;
                        int limit = 70;

                        string msg = $"Found {masterCategory}-{regexCategory} Regexes";
                        if (item2.Value.Count > limit)
                            msg += $" (limited to {limit})";

                        Beaprint.MainPrint(msg, "T1552.001");

                        int cont = 0;
                        foreach (KeyValuePair<string, List<string>> item3 in item2.Value)
                        {
                            if (cont > limit)
                                break;

                            foreach (string regexMatch in item3.Value)
                            {
                                string filePath = item3.Key;
                                Beaprint.PrintNoNL($"{filePath}: ");
                                Beaprint.BadPrint(regexMatch);
                            }

                            cont++;
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Beaprint.GrayPrint($"Error looking for regexes inside files: {e}");
            }
        }

        private static string GetRegexpFromString(string str)
        {
            // we need to update the regexp to work here
            // . -> \.
            // * -> .*
            // add $ at the end to avoid false positives

            var pattern = str.Replace(".", @"\.")
                             .Replace("*", @".*");

            pattern = $"{pattern}$";

            return pattern;
        }

        private static bool ProcessResult(
            CustomFileInfo fileInfo,
            Helpers.YamlConfig.YamlConfig.SearchParameters.FileSettings fileSettings,
            ref int resultsCount)
        {
            // print depending on the options here
            resultsCount++;

            if (resultsCount > ListFileLimit) return false;

            // If contains undesireable string, stop processing
            if (fileSettings.remove_path != null && fileSettings.remove_path.Length > 0)
            {
                foreach (var rem_path in fileSettings.remove_path.Split('|'))
                {
                    if (fileInfo.FullPath.ToLower().Contains(rem_path.ToLower()))
                        return false;
                }
            }

            if (fileSettings.type == "f")
            {
                var colors = new Dictionary<string, string>
                {
                    { fileInfo.Filename, Beaprint.ansi_color_bad }
                };
                Beaprint.AnsiPrint($"File: {fileInfo.FullPath}", colors);

                if (SqlSetupConfigurationIndicator.IsSetupConfigName(fileInfo.Filename))
                {
                    if (resultsCount <= SqlSetupConfigurationIndicator.MaxConfigReads)
                    {
                        SqlSetupMarkerAssessment assessment = SqlSetupConfigurationIndicator.Inspect(
                            fileInfo.FullPath, fileInfo.Size);
                        if (assessment.Markers.Count > 0)
                            Beaprint.BadPrint("    Possible populated SQL setup credential fields: " +
                                string.Join(", ", assessment.Markers) + " (values redacted; validity unknown)");
                        else if (!assessment.Partial)
                            Beaprint.GrayPrint("    No populated SQL setup credential fields found in bounded sample.");
                        if (assessment.Partial)
                            Beaprint.GrayPrint("    SQL setup file inspection partial: " + assessment.Reason);
                    }
                    else
                        Beaprint.GrayPrint("    SQL setup file marker inspection capped; path only.");
                    return true;
                }

                if (!(bool)fileSettings.just_list_file)
                {
                    GrepResult(fileInfo, fileSettings);
                }
            }
            else if (fileSettings.type == "d")
            {
                var colors = new Dictionary<string, string>
                {
                    { fileInfo.Filename, Beaprint.ansi_color_bad }
                };
                Beaprint.AnsiPrint($"Folder: {fileInfo.FullPath}", colors);

                // just list the directory
                if ((bool)fileSettings.just_list_file)
                {
                    string[] files = Directory.GetFiles(fileInfo.FullPath, "*", SearchOption.TopDirectoryOnly);

                    foreach (var file in files)
                    {
                        Beaprint.BadPrint($"    {file}");
                    }
                }
                else
                {
                    // should not happen
                }
            }

            return true;
        }

        private static void GrepResult(CustomFileInfo fileInfo, FileSettings fileSettings)
        {
            var fileContent = File.ReadLines(fileInfo.FullPath);
            var colors = new Dictionary<string, string>();

            if ((bool)fileSettings.only_bad_lines)
            {
                colors.Add(fileSettings.bad_regex, Beaprint.ansi_color_bad);
                fileContent = fileContent.Where(l => Regex.IsMatch(l, fileSettings.bad_regex, RegexOptions.IgnoreCase));
            }
            else
            {
                string lineGrep = null;

                if ((bool)fileSettings.remove_empty_lines)
                {
                    fileContent = fileContent.Where(l => !string.IsNullOrWhiteSpace(l));
                }

                if (!string.IsNullOrWhiteSpace(fileSettings.remove_regex))
                {
                    var pattern = GetRegexpFromString(fileSettings.remove_regex);
                    fileContent = fileContent.Where(l => !Regex.IsMatch(l, pattern, RegexOptions.IgnoreCase));
                }

                if (!string.IsNullOrWhiteSpace(fileSettings.good_regex))
                {
                    colors.Add(fileSettings.good_regex, Beaprint.ansi_color_good);
                }
                if (!string.IsNullOrWhiteSpace(fileSettings.bad_regex))
                {
                    colors.Add(fileSettings.bad_regex, Beaprint.ansi_color_bad);
                }
                if (!string.IsNullOrWhiteSpace(fileSettings.line_grep))
                {
                    lineGrep = SanitizeLineGrep(fileSettings.line_grep);
                }

                fileContent = fileContent.Where(line => (!string.IsNullOrWhiteSpace(fileSettings.good_regex) && Regex.IsMatch(line, fileSettings.good_regex, RegexOptions.IgnoreCase)) ||
                                                       (!string.IsNullOrWhiteSpace(fileSettings.bad_regex) && Regex.IsMatch(line, fileSettings.bad_regex, RegexOptions.IgnoreCase)) ||
                                                       (!string.IsNullOrWhiteSpace(lineGrep) && Regex.IsMatch(line, lineGrep, RegexOptions.IgnoreCase)));
            }

            var content = string.Join(Environment.NewLine, fileContent);

            Beaprint.AnsiPrint(content, colors);

            if (content.Length > 0)
                Console.WriteLine();
        }

        private static string SanitizeLineGrep(string lineGrep)
        {
            // sanitize the string, e.g.
            // '-i -a -o "description.*" | sort | uniq'
            // - remove everything except from "description.*"

            Regex regex;
            if (lineGrep.Contains("-i"))
            {
                regex = new Regex("\"([^\"]+)\"", RegexOptions.IgnoreCase);
            }
            else
            {
                regex = new Regex("\"([^\"]+)\"");
            }

            Match match = regex.Match(lineGrep);

            if (match.Success)
            {
                var group = match.Groups[1];
                return group.Value;
            }

            return null;
        }
    }
}
