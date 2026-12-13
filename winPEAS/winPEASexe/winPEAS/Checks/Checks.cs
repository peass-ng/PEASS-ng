using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Management;
using System.Net;
using System.Security.Principal;
using winPEAS.Helpers;
using winPEAS.Helpers.AppLocker;
using winPEAS.Helpers.Registry;
using winPEAS.Helpers.Search;
using winPEAS.Helpers.YamlConfig;
using winPEAS.Info.UserInfo;

namespace winPEAS.Checks
{
    public static class Checks
    {
        public static bool IsDomainEnumeration = false;
        public static bool IsNoColor = false;
        public static bool DontCheckHostname = false;
        public static bool Banner = true;
        public static bool IsDebug = false;
        public static bool IsLinpeas = false;
        public static bool IsLolbas = false;
        public static bool IsNetworkScan = false;
        public static bool CheckOnlineVulnPackages = false;
        public static bool SearchProgramFiles = false;

        public static IEnumerable<int> PortScannerPorts = null;
        public static string NetworkScanOptions = string.Empty;

        // Create Dynamic blacklists
        public static readonly string CurrentUserName = Environment.UserName;
        public static string CurrentUserDomainName = Environment.UserDomainName;
        public static string CurrentAdDomainName = "";
        public static bool IsPartOfDomain = false;
        public static bool IsCurrentUserLocal = true;
        public static ManagementObjectCollection Win32Users = null;
        public static Dictionary<string, string> CurrentUserSiDs = new Dictionary<string, string>();
        static string _paintActiveUsers = "";
        public static string PaintActiveUsersNoAdministrator = "";
        public static string PaintDisabledUsers = "";
        public static string PaintDisabledUsersNoAdministrator = "";
        public static bool IsLongPath = false;
        public static bool WarningIsLongPath = false;
        public static int MaxRegexFileSize = 1000000;
        //static string paint_lockoutUsers = "";
        public static string PaintAdminUsers = "";
        public static YamlConfig YamlConfig;
        public static YamlRegexConfig RegexesYamlConfig;

        private static List<SystemCheck> _systemChecks;
        private static readonly HashSet<string> _systemCheckSelectedKeysHashSet = new HashSet<string>();

        /// <summary>MITRE ATT&amp;CK technique IDs to filter checks (empty = run all).</summary>
        public static readonly HashSet<string> MitreFilter = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // github url for Linpeas.sh
        public static string LinpeasUrl = "https://github.com/carlospolop/PEASS-ng/releases/latest/download/linpeas.sh";

        public const string DefaultLogFile = "out.txt";


        class SystemCheck
        {
            public string Key { get; }
            public ISystemCheck Check { get; }

            public SystemCheck(string key, ISystemCheck check)
            {
                this.Key = key;
                this.Check = check;
            }
        }

        internal static void Run(string[] args)
        {
            //Check parameters
            bool isAllChecks = true;
            bool isFileSearchEnabled = false;
            bool wait = false;
            FileStream fileStream = null;
            StreamWriter fileWriter = null;
            TextWriter oldOut = Console.Out;

            _systemChecks = new List<SystemCheck>
            {
                new SystemCheck("systeminfo", new SystemInfo()),
                new SystemCheck("eventsinfo", new EventsInfo()),
                new SystemCheck("userinfo", new UserInfo()),
                new SystemCheck("processinfo", new ProcessInfo()),
                new SystemCheck("servicesinfo", new ServicesInfo()),
                new SystemCheck("soapclientinfo", new SoapClientInfo()),
                new SystemCheck("applicationsinfo", new ApplicationsInfo()),
                new SystemCheck("networkinfo", new NetworkInfo()),
                new SystemCheck("networkscan", new NetworkScanCheck()),
                new SystemCheck("activedirectoryinfo", new ActiveDirectoryInfo()),
                new SystemCheck("cloudinfo", new CloudInfo()),
                new SystemCheck("windowscreds", new WindowsCreds()),
                new SystemCheck("registryinfo", new RegistryInfo()),
                new SystemCheck("browserinfo", new BrowserInfo()),
                new SystemCheck("filesinfo", new FilesInfo()),
                new SystemCheck("fileanalysis", new FileAnalysis()),
            };

            var systemCheckAllKeys = new HashSet<string>(_systemChecks.Select(i => i.Key));
            var print_fileanalysis_warn = true;

            // Include argument parsing so early returns also restore output and close the log.
            try
            {
            for (int argIdx = 0; argIdx < args.Length; argIdx++)
            {
                // Normalise space-separated flags like "-network 10.0.0.0/24" → "-network=10.0.0.0/24"
                // and "-ports 80,443" → "-ports=80,443" so the rest of the parser only has one case.
                string arg = args[argIdx];
                if ((arg.Equals("-network", StringComparison.OrdinalIgnoreCase) ||
                     arg.Equals("-ports",   StringComparison.OrdinalIgnoreCase)) &&
                    !arg.Contains('=') &&
                    argIdx + 1 < args.Length)
                {
                    arg = arg + "=" + args[++argIdx];
                }
                if (string.Equals(arg, "--help", StringComparison.CurrentCultureIgnoreCase) ||
                    string.Equals(arg, "help", StringComparison.CurrentCultureIgnoreCase) ||
                    string.Equals(arg, "/h", StringComparison.CurrentCultureIgnoreCase) ||
                    string.Equals(arg, "-h", StringComparison.CurrentCultureIgnoreCase))
                {
                    Beaprint.PrintUsage();
                    return;
                }

                if (string.Equals(arg, "fileanalysis", StringComparison.CurrentCultureIgnoreCase))
                {
                    print_fileanalysis_warn = false;
                    isFileSearchEnabled = true;
                }

                if (string.Equals(arg, "filesinfo", StringComparison.CurrentCultureIgnoreCase))
                {
                    isFileSearchEnabled = true;
                }

                if (string.Equals(arg, "all", StringComparison.CurrentCultureIgnoreCase))
                {
                    print_fileanalysis_warn = false;
                    CheckOnlineVulnPackages = true;
                }

                if (string.Equals(arg, "log", StringComparison.OrdinalIgnoreCase) ||
                    arg.StartsWith("log=", StringComparison.OrdinalIgnoreCase))
                {
                    // get logfile argument if present
                    string logFile = DefaultLogFile;
                    if (arg.StartsWith("log=", StringComparison.OrdinalIgnoreCase))
                    {
                        logFile = arg.Substring("log=".Length);

                        if (string.IsNullOrWhiteSpace(logFile))
                        {
                            Beaprint.PrintException("Please specify a valid log file.");
                            return;
                        }
                    }

                    try
                    {
                        fileStream = new FileStream(logFile, FileMode.Create, FileAccess.Write);
                        fileWriter = new StreamWriter(fileStream);
                    }
                    catch (Exception ex)
                    {
                        Beaprint.PrintException($"Cannot open \"{logFile}\" for writing:\n {ex.Message}");
                        return;
                    }

                    Beaprint.ColorPrint($"\"log\" argument present, redirecting output to file \"{logFile}\"", Beaprint.ansi_color_good);
                    Console.SetOut(fileWriter);
                }

                if (string.Equals(arg, "notcolor", StringComparison.CurrentCultureIgnoreCase))
                {
                    IsNoColor = true;
                }

                if (string.Equals(arg, "dont-check-hostname", StringComparison.CurrentCultureIgnoreCase))
                {
                    DontCheckHostname = true;
                }

                if (string.Equals(arg, "-vulnpackages", StringComparison.CurrentCultureIgnoreCase) ||
                    string.Equals(arg, "vulnpackages", StringComparison.CurrentCultureIgnoreCase))
                {
                    CheckOnlineVulnPackages = true;
                }

                if (string.Equals(arg, "quiet", StringComparison.CurrentCultureIgnoreCase))
                {
                    Banner = false;
                }

                if (string.Equals(arg, "wait", StringComparison.CurrentCultureIgnoreCase))
                {
                    wait = true;
                }

                if (string.Equals(arg, "debug", StringComparison.CurrentCultureIgnoreCase))
                {
                    IsDebug = true;
                }

                if (string.Equals(arg, "domain", StringComparison.CurrentCultureIgnoreCase))
                {
                    IsDomainEnumeration = true;
                }

                if (string.Equals(arg, "searchpf", StringComparison.CurrentCultureIgnoreCase))
                {
                    SearchProgramFiles = true;
                }

                if (arg.StartsWith("max-regex-file-size=", StringComparison.CurrentCultureIgnoreCase))
                {
                    var parts = arg.Split('=');
                    if (parts.Length == 2 && int.TryParse(parts[1], out int maxRegexFileSize) && maxRegexFileSize > 0)
                    {
                        MaxRegexFileSize = maxRegexFileSize;
                    }
                    else
                    {
                        Beaprint.PrintException("Please specify a positive integer for max-regex-file-size.");
                        return;
                    }
                }

                if (string.Equals(arg, "-lolbas", StringComparison.CurrentCultureIgnoreCase))
                {
                    IsLolbas = true;
                }

                if (arg.StartsWith("mitre=", StringComparison.OrdinalIgnoreCase))
                {
                    var mitreList = arg.Substring("mitre=".Length);
                    foreach (var t in mitreList.Split(','))
                    {
                        var trimmed = t.Trim();
                        if (!string.IsNullOrEmpty(trimmed))
                            MitreFilter.Add(trimmed);
                    }
                }

                if (arg.StartsWith("-linpeas", StringComparison.CurrentCultureIgnoreCase))
                {
                    IsLinpeas = true;

                    var parts = arg.Split('=');
                    if (parts.Length >= 2 && !string.IsNullOrEmpty(parts[1]))
                    {
                        LinpeasUrl = parts[1];

                        var isReachable = MyUtils.IsUrlReachable(LinpeasUrl);

                        if (!isReachable)
                        {
                            Beaprint.ColorPrint($" [!] the provided linpeas.sh url: '{LinpeasUrl}' is invalid / unreachable / returned empty response.", Beaprint.YELLOW);

                            return;
                        }
                    }
                }

                if (arg.StartsWith("-network", StringComparison.CurrentCultureIgnoreCase))
                {
                    /*
                       -network="auto"                          -    find interfaces/hosts automatically
                       -network="10.10.10.10,10.10.10.20"       -    scan only selected ip address(es)
                       -network="10.10.10.10/24"                -    scan host based on ip address/netmask
                     */
                    if (!IsNetworkTypeValid(arg))
                    {
                        Beaprint.ColorPrint($" [!] the \"-network\" argument is invalid. For help, run winpeass.exe --help", Beaprint.YELLOW);

                        return;
                    }

                    var parts = arg.Split('=');
                    string networkType = parts[1];

                    IsNetworkScan = true;
                    NetworkScanOptions = networkType;
                }

                if (arg.StartsWith("-ports", StringComparison.CurrentCultureIgnoreCase))
                {
                    // e.g. -ports="80,443,8080"
                    var parts = arg.Split('=');
                    if (!IsNetworkScan || parts.Length != 2 || string.IsNullOrEmpty(parts[1]))
                    {
                        Beaprint.ColorPrint($" [!] the \"-network\" argument is not present or valid, add it if you want to define network scan ports. For help, run winpeass.exe --help", Beaprint.YELLOW);

                        return;
                    }

                    var portString = parts[1].Trim('"', '\'');
                    var parsedPorts = new List<int>();
                    bool validPorts = true;
                    foreach (var value in portString.Split(','))
                    {
                        if (!int.TryParse(value, out int port) || port < 1 || port > 65535)
                        {
                            validPorts = false;
                            break;
                        }

                        parsedPorts.Add(port);
                    }

                    if (!validPorts)
                    {
                        Beaprint.ColorPrint($" [!] the \"-ports\" argument is not present or valid, add it if you want to define network scan ports. For help, run winpeass.exe --help", Beaprint.YELLOW);

                        return;
                    }

                    PortScannerPorts = parsedPorts;
                }

                string argToLower = arg.ToLower();
                if (systemCheckAllKeys.Contains(argToLower))
                {
                    _systemCheckSelectedKeysHashSet.Add(argToLower);
                    isAllChecks = false;
                }
            }

            if (print_fileanalysis_warn){
                _systemChecks.RemoveAt(_systemChecks.Count - 1);
                Beaprint.ColorPrint(" [!] If you want to run the file analysis checks (search sensitive information in files), you need to specify the 'fileanalysis' or 'all' argument. Note that this search might take several minutes. For help, run winpeass.exe --help", Beaprint.YELLOW);
            }

            // When -network is passed alongside a subset of checks, inject the dedicated
            // 'networkscan' check so only the scan runs, not all NetworkInfo sub-checks.
            if (IsNetworkScan && !isAllChecks)
            {
                _systemCheckSelectedKeysHashSet.Add("networkscan");
            }

            if (CheckOnlineVulnPackages && !isAllChecks)
            {
                _systemCheckSelectedKeysHashSet.Add("applicationsinfo");
            }

            if (isAllChecks)
            {
                isFileSearchEnabled = true;
            }

                CheckRunner.Run(() =>
                {
                    //Start execution
                    if (IsNoColor)
                    {
                        Beaprint.DeleteColors();
                    }
                    else
                    {
                        CheckRegANSI();
                    }

                    CheckLongPath();

                    Beaprint.PrintInit();

                    CheckRunner.Run(() => CreateDynamicLists(isFileSearchEnabled), IsDebug);

                    Info.NetworkInfo.HackTricksHostChecker.Start(
                        includeHostname: !DontCheckHostname,
                        includePackages: CheckOnlineVulnPackages);

                    RunChecks(isAllChecks, wait);

                    SearchHelper.CleanLists();

                    Beaprint.PrintMarketingBanner();
                }, IsDebug, "Total time");

                if (IsDebug)
                {
                    MemoryHelper.DisplayMemoryStats();
                }
            }
            finally
            {
                Console.SetOut(oldOut);

                fileWriter?.Close();
                fileStream?.Close();
            }
        }

        private static bool IsNetworkTypeValid(string arg)
        {
            var parts = arg.Split('=');
            string networkType = string.Empty;  

            if (parts.Length == 2 && !string.IsNullOrEmpty(parts[1]))
            {
                networkType = parts[1];

                // auto
                if (string.Equals(networkType, "auto", StringComparison.InvariantCultureIgnoreCase))
                {
                    return true;
                }

                // netmask  e.g. 10.10.10.10/24
                else if (networkType.Contains("/"))
                {
                    var rangeParts = networkType.Split('/');

                    if (rangeParts.Length == 2 && IPAddress.TryParse(rangeParts[0], out _) && int.TryParse(rangeParts[1], out int res) && res <= 32 && res >= 0)
                    {
                        return true;
                    }
                }
                // list of ip addresses
                else if (networkType.Contains(","))
                {
                    var ips = networkType.Split(',');

                    try
                    {
                        var validIpsCount = ips.ToList().ConvertAll<IPAddress>(IPAddress.Parse).Count();
                    }
                    catch (Exception)
                    {
                        return false;
                    }

                    return true;
                }
                // single ip
                else if (IPAddress.TryParse(networkType, out _))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool PassesMitreFilter(ISystemCheck check)
        {
            if (MitreFilter.Count == 0) return true;
            // No MITRE metadata declared → pass through (don't silently exclude untagged checks).
            if (check.MitreAttackIds == null || check.MitreAttackIds.Length == 0) return true;
            foreach (var id in check.MitreAttackIds)
            {
                if (MitreFilter.Contains(id)) return true;
                // Also match on just the base technique (e.g. filter "T1552" matches "T1552.001")
                var dot = id.IndexOf('.');
                if (dot > 0 && MitreFilter.Contains(id.Substring(0, dot))) return true;
            }
            return false;
        }

        private static void RunChecks(bool isAllChecks, bool wait)
        {
            // Pre-compute how many checks will actually execute so we can prompt between
            // each one and skip the prompt after the very last executed check.
            int totalToRun = _systemChecks.Count(sc =>
                (_systemCheckSelectedKeysHashSet.Contains(sc.Key) || isAllChecks) &&
                PassesMitreFilter(sc.Check));

            int runCount = 0;
            for (int i = 0; i < _systemChecks.Count; i++)
            {
                var systemCheck = _systemChecks[i];

                bool selectedByKey = _systemCheckSelectedKeysHashSet.Contains(systemCheck.Key) || isAllChecks;
                bool selectedByMitre = PassesMitreFilter(systemCheck.Check);

                if (selectedByKey && selectedByMitre)
                {
                    systemCheck.Check.PrintInfo(IsDebug);
                    runCount++;

                    if (wait && runCount < totalToRun)
                    {
                        WaitInput();
                    }
                }
            }
        }

        private static void CreateDynamicLists(bool isFileSearchEnabled)
        {
            Beaprint.GrayPrint("   Creating Dynamic lists, this could take a while, please wait...");

            try
            {
                Beaprint.GrayPrint("   - Loading sensitive_files yaml definitions file...");
                YamlConfig = YamlConfigHelper.GetWindowsSearchConfig();
            }
            catch (Exception ex)
            {
                Beaprint.GrayPrint("Error while getting sensitive_files yaml info: " + ex);
            }

            try
            {
                Beaprint.GrayPrint("   - Loading regexes yaml definitions file...");
                RegexesYamlConfig = YamlConfigHelper.GetRegexesSearchConfig();
            }
            catch (Exception ex)
            {
                Beaprint.GrayPrint("Error while getting regexes yaml info: " + ex);
            }

            try
            {
                Beaprint.GrayPrint("   - Checking if domain...");
                CurrentAdDomainName = DomainHelper.IsDomainJoined();
                IsPartOfDomain = !string.IsNullOrEmpty(CurrentAdDomainName);
                IsCurrentUserLocal = CurrentAdDomainName != CurrentUserDomainName;
            }
            catch (Exception ex)
            {
                Beaprint.GrayPrint("Error while getting AD info: " + ex);
            }

            try
            {
                Beaprint.GrayPrint("   - Getting Win32_UserAccount info...");

                // by default only enumerate local users
                SelectQuery query = new SelectQuery("Win32_UserAccount", "LocalAccount=true");
                if (IsDomainEnumeration)
                {
                    // include also domain users
                    query = new SelectQuery("Win32_UserAccount");
                }

                using (var searcher = new ManagementObjectSearcher(query))
                {
                    Win32Users = searcher.Get();
                }
            }
            catch (Exception ex)
            {
                Beaprint.GrayPrint("Error while getting Win32_UserAccount info: " + ex);
            }

            try
            {
                Beaprint.GrayPrint("   - Creating current user groups list...");
                WindowsIdentity identity = WindowsIdentity.GetCurrent();
                CurrentUserSiDs[identity.User.ToString()] = Environment.UserName;
                IdentityReferenceCollection currentSIDs = identity.Groups;
                foreach (IdentityReference group in identity.Groups)
                {
                    string gName = "";
                    try
                    {
                        gName = UserInfoHelper.SID2GroupName(group.ToString());
                    }
                    catch (Exception ex)
                    {
                        Beaprint.GrayPrint("Error obtaining current SIDs: " + ex);
                    }
                    CurrentUserSiDs[group.ToString()] = gName;
                }

            }
            catch (Exception ex)
            {
                Beaprint.GrayPrint("Error while creating current user groups list: " + ex);
            }

            try
            {
                var domainString = IsDomainEnumeration ? "(local + domain)" : "(local only)";
                Beaprint.GrayPrint($"   - Creating active users list {domainString}...");
                _paintActiveUsers = string.Join("|", User.GetMachineUsers(true, false, false, false, false));
                PaintActiveUsersNoAdministrator = _paintActiveUsers.Replace("|Administrator", "").Replace("Administrator|", "").Replace("Administrator", "");
            }
            catch (Exception ex)
            {
                Beaprint.GrayPrint("Error while creating active users list: " + ex);
            }

            try
            {
                Beaprint.GrayPrint("   - Creating disabled users list...");
                PaintDisabledUsers = string.Join("|", User.GetMachineUsers(false, true, false, false, false));
                PaintDisabledUsersNoAdministrator = PaintDisabledUsers.Replace("|Administrator", "").Replace("Administrator|", "").Replace("Administrator", "");
            }
            catch (Exception ex)
            {
                Beaprint.GrayPrint("Error while creating disabled users list: " + ex);
            }

            //paint_lockoutUsers = string.Join("|", UserInfo.GetMachineUsers(false, false, true, false, false));

            try
            {
                Beaprint.GrayPrint("   - Admin users list...");
                PaintAdminUsers = string.Join("|", User.GetMachineUsers(false, false, false, true, false));
            }
            catch (Exception ex)
            {
                Beaprint.GrayPrint("Error while creating admin users groups list: " + ex);
            }

            //create AppLocker lists
            try
            {
                Beaprint.GrayPrint("   - Creating AppLocker bypass list...");
                AppLockerHelper.CreateLists();
            }
            catch (Exception ex)
            {
                Beaprint.GrayPrint("Error while creating AppLocker bypass list: " + ex);
            }

            //create the file lists
            // only if we are running all checks or systeminfo / fileanalysis
            Beaprint.GrayPrint("   - Creating files/directories list for search...");
            if (isFileSearchEnabled)
            {
                try
                {
                    SearchHelper.CreateSearchDirectoriesList();
                }
                catch (Exception ex)
                {
                    Beaprint.GrayPrint("Error while creating directory list: " + ex);
                }
            }
            else
            {
                Beaprint.GrayPrint("        [skipped, file search is disabled]");
            }
        }

        private static void CheckRegANSI()
        {
            try
            {
                if (RegistryHelper.GetRegValue("HKCU", "CONSOLE", "VirtualTerminalLevel") != "1")
                    Console.WriteLine(@"ANSI color bit for Windows is not set. If you are executing this from a Windows terminal inside the host you should run 'REG ADD HKCU\Console /v VirtualTerminalLevel /t REG_DWORD /d 1' and then start a new CMD");
            }
            catch (Exception ex)
            {
                Beaprint.GrayPrint("Error while checking ansi color registry: " + ex);
            }
        }

        private static void CheckLongPath()
        {
            try
            {
                if (RegistryHelper.GetRegValue("HKLM", @"SYSTEM\CurrentControlSet\Control\FileSystem", "LongPathsEnabled") != "1")
                {
                    Console.WriteLine(@"Long paths are disabled, so the maximum length of a path supported is 260 chars (this may cause false negatives when looking for files). If you are admin, you can enable it with 'REG ADD HKLM\SYSTEM\CurrentControlSet\Control\FileSystem /v LongPathsEnabled /t REG_DWORD /d 1' and then start a new CMD");
                    IsLongPath = false;
                }
                else
                    IsLongPath = true;
            }
            catch (Exception ex)
            {
                Beaprint.GrayPrint("Error while checking LongPathsEnabled registry: " + ex);
            }
        }

        private static void WaitInput()
        {
            Console.Write("\n -- Press a key to continue... ");
            Console.ReadLine();
        }
    }
}
