using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using winPEAS.Helpers;
using winPEAS.Helpers.Registry;
using winPEAS.Helpers.Search;
using winPEAS.Info.ApplicationInfo;
using winPEAS.Info.FilesInfo;
using winPEAS.Info.FilesInfo.Certificates;
using winPEAS.Info.FilesInfo.McAfee;
using winPEAS.Info.FilesInfo.Office;
using winPEAS.Info.FilesInfo.WSL;
using winPEAS.Info.UserInfo;
using winPEAS.InterestingFiles;
using winPEAS.KnownFileCreds;
using winPEAS.KnownFileCreds.Slack;
using winPEAS.KnownFileCreds.SuperPutty;
using winPEAS.Native;

namespace winPEAS.Checks
{
    internal class FilesInfo : ISystemCheck
    {
        static readonly string _patternsFileCredsColor = @"\.accdb\b|\.mdb\b|\.pfx\b|RDCMan.settings|.rdg|_history|httpd.conf|.htpasswd|.gitconfig|.git-credentials|Dockerfile|docker-compose.yml|access_tokens.db|accessTokens.json|azureProfile.json|appcmd.exe|scclient.exe|unattend.txt|access.log|error.log|credential|password|.gpg|.pgp|config.php|elasticsearch|kibana.|.p12|\.der|.csr|.crt|.cer|.pem|known_hosts|id_rsa|id_dsa|.ovpn|tomcat-users.xml|web.config|.kdbx|.key|KeePass.config|ntds.dir|Ntds.dit|sam|system|SAM|SYSTEM|security|software|SECURITY|SOFTWARE|FreeSSHDservice.ini|sysprep.inf|sysprep.xml|unattend.xml|unattended.xml|vnc|groups.xml|services.xml|scheduledtasks.xml|printers.xml|drives.xml|datasources.xml|php.ini|https.conf|https-xampp.conf|my.ini|my.cnf|access.log|error.log|server.xml|setupinfo|pagefile.sys|NetSetup.log|iis6.log|AppEvent.Evt|SecEvent.Evt|default.sav|security.sav|software.sav|system.sav|ntuser.dat|index.dat|bash.exe|wsl.exe";
        //    static readonly string _patternsFileCreds = @"RDCMan.settings;*.rdg;*_history*;httpd.conf;.htpasswd;.gitconfig;.git-credentials;Dockerfile;docker-compose.yml;access_tokens.db;accessTokens.json;azureProfile.json;appcmd.exe;scclient.exe;*.gpg$;*.pgp$;*config*.php;elasticsearch.y*ml;kibana.y*ml;*.p12$;*.cer$;known_hosts;*id_rsa*;*id_dsa*;*.ovpn;tomcat-users.xml;web.config;*.kdbx;KeePass.config;Ntds.dit;SAM;SYSTEM;security;software;FreeSSHDservice.ini;sysprep.inf;sysprep.xml;*vnc*.ini;*vnc*.c*nf*;*vnc*.txt;*vnc*.xml;php.ini;https.conf;https-xampp.conf;my.ini;my.cnf;access.log;error.log;server.xml;ConsoleHost_history.txt;pagefile.sys;NetSetup.log;iis6.log;AppEvent.Evt;SecEvent.Evt;default.sav;security.sav;software.sav;system.sav;ntuser.dat;index.dat;bash.exe;wsl.exe;unattend.txt;*.der$;*.csr$;unattend.xml;unattended.xml;groups.xml;services.xml;scheduledtasks.xml;printers.xml;drives.xml;datasources.xml;setupinfo;setupinfo.bak";

        private static readonly IList<string> patternsFileCreds = new List<string>()
        {
            "*.cer$",
            "*.csr$",
            "*.der$",
            "*.ftpconfig",
            "*.gpg$",
            "*.kdbx",
            "*.ovpn",
            "*.p12$",
            "*.pfx$",
            "*.pgp$",
            "*.rdg",
            "*_history*",
            "*config*.php",
            "*id_dsa*",
            "*id_rsa*",
            "*vnc*.c*nf*",
            "*vnc*.ini",
            "*vnc*.txt",
            "*vnc*.xml",
            ".git-credentials",
            ".gitconfig",
            ".htpasswd",
            "AppEvent.Evt",
            "ConsoleHost_history.txt",
            "Dockerfile",
            "FreeSSHDservice.ini",
            "KeePass.config",
            "NetSetup.log",
            "Ntds.dit",
            "RDCMan.settings",
            "SAM",
            "SYSTEM",
            "SecEvent.Evt",
            "access.log",
            "accessTokens.json",
            "access_tokens.db",
            "appcmd.exe",
            "azureProfile.json",
            "bash.exe",
            "datasources.xml",
            "default.sav",
            "docker-compose.yml",
            "drives.xml",
            "elasticsearch.y*ml",
            "error.log",
            "ffftp.ini",
            "filezilla.xml",
            "groups.xml",
            "httpd.conf",
            "https-xampp.conf",
            "https.conf",
            "iis6.log",
            "index.dat",
            "kibana.y*ml",
            "known_hosts",
            "my.cnf",
            "my.ini",
            "ntuser.dat",
            "pagefile.sys",
            "php.ini",
            "printers.xml",
            "recentservers.xml",
            "scclient.exe",
            "scheduledtasks.xml",
            "security",
            "security.sav",
            "server.xml",
            "services.xml",
            "setupinfo",
            "setupinfo.bak",
            "sitemanager.xml",
            "sites.ini",
            "software",
            "software.sav",
            "sysprep.inf",
            "sysprep.xml",
            "system.sav",
            "tomcat-users.xml",
            "unattend.txt",
            "unattend.xml",
            "unattended.xml",
            "wcx_ftp.ini",
            "web.*.config",
            "winscp.ini",
            "ws_ftp.ini",
            "wsl.exe",
        };


        public string[] MitreAttackIds { get; } = new[] { "T1083", "T1552.001", "T1552.002", "T1552.004", "T1552.006", "T1003.002", "T1003.004", "T1564.001", "T1574", "T1059.004", "T1114.001", "T1218", "T1649" };

        public void PrintInfo(bool isDebug)
        {
            Beaprint.GreatPrint("Interesting files and registry", "T1083,T1552.001,T1552.002,T1552.004,T1552.006,T1003.002,T1003.004,T1564.001,T1574,T1059.004,T1114.001,T1218,T1649");

            new List<Action>
            {
                Putty.PrintInfo,
                SuperPutty.PrintInfo,
                PrintOffice365EndpointsSyncedByOneDrive,
                PrintCloudCreds,
                PrintAIStoragePermissions,
                PrintUnattendFiles,
                PrintSAMBackups,
                PrintNtdsZipBackups,
                PrintIisServedRoots,
                PrintApacheSystemWebRoot,
                PrintMcAffeSitelistFiles,
                PrintCachedGPPPassword,
                PrintPossCredsRegs,
                HMailServerExposure.PrintInfo,
                PrintUserCredsFiles,
                PrintPsReadLineCredentialHistory,
                PrintMRemoteNgConnectionFiles,
                PrintVelociraptorServerConfig,
                PrintOracleSQLDeveloperConfigFiles,
                Slack.PrintInfo,
                PrintLOLBAS,
                PrintOutlookDownloads,
                PrintMachineAndUserCertificateFiles,
                PrintUsersInterestingFiles,
                PrintUsersDocsKeys,
                PrintOfficeMostRecentFiles,
                PrintRecentFiles,
                PrintRecycleBin,
                PrintHiddenFilesAndFolders,
                PrintOtherUsersInterestingFiles,
                PrintExecutablesWithWritePermissions,
                PrintWSLDistributions
            }.ForEach(action => CheckRunner.Run(action, isDebug));
        }

        void PrintAIStoragePermissions()
        {
            Beaprint.MainPrint("Current-user AI storage directory permissions", "T1083");
            Beaprint.InfoPrint("Stored data may include private conversations and configuration. Broad allow ACEs require review; deny ACEs and effective access are not evaluated.");
            bool found = false;
            foreach (var root in AIStorageAudit.GetCurrentUserRoots())
            {
                try
                {
                    if (!Directory.Exists(root.Value))
                        continue;
                    if (AIStorageAudit.HasReparsePoint(root.Value))
                    {
                        Beaprint.InfoPrint(root.Key + ": skipped reparse point in directory path");
                        continue;
                    }
                    found = true;
                    Beaprint.InfoPrint(string.Format("{0}: {1}", root.Key, root.Value));
                    var rules = AIStorageAudit.GetBroadAccessRules(Directory.GetAccessControl(root.Value));
                    foreach (string rule in rules)
                        Beaprint.BadPrint("  Review broad directory access: " + rule);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException
                    || ex is System.Security.SecurityException)
                {
                    Beaprint.InfoPrint(root.Key + ": directory permissions unavailable");
                }
            }
            if (!found)
                Beaprint.NotFoundPrint();
        }

        void PrintCloudCreds()
        {
            try
            {
                Beaprint.MainPrint("Cloud Credentials", "T1552.001");
                Beaprint.LinkPrint("https://book.hacktricks.wiki/en/windows-hardening/windows-local-privilege-escalation/index.html#files-and-registry-credentials");
                List<Dictionary<string, string>> could_creds = KnownFileCredsInfo.ListCloudCreds();
                if (could_creds.Count != 0)
                {
                    foreach (Dictionary<string, string> cc in could_creds)
                    {
                        string formString = "    {0} ({1})\n    Accessed:{2} -- Size:{3}";
                        Beaprint.BadPrint(string.Format(formString, cc["file"], cc["Description"], cc["Accessed"], cc["Size"]));
                        Console.WriteLine("");
                    }
                }
                else
                    Beaprint.NotFoundPrint();
            }
            catch (Exception ex)
            {
                Beaprint.PrintException(ex.Message);
            }
        }

        void PrintUnattendFiles()
        {
            try
            {
                Beaprint.MainPrint("Unattend Files", "T1552.001");
                //Beaprint.LinkPrint("");
                List<string> unattended_files = Unattended.GetUnattendedInstallFiles();
                foreach (string path in unattended_files)
                {
                    List<string> pwds = Unattended.ExtractUnattendedPwd(path);
                    Beaprint.BadPrint("    " + path);
                    Console.WriteLine(string.Join("\n", pwds));
                }
            }
            catch (Exception ex)
            {
                Beaprint.PrintException(ex.Message);
            }
        }

        void PrintSAMBackups()
        {
            try
            {
                Beaprint.MainPrint("Exposed SAM, SECURITY and SYSTEM registry hives", "T1003.002,T1003.004");
                Beaprint.LinkPrint("https://msrc.microsoft.com/update-guide/vulnerability/CVE-2021-36934",
                    "CVE-2021-36934 (HiveNightmare): unsafe hive ACLs plus a readable VSS copy can expose credentials and enable SYSTEM escalation");

                RegistryHiveExposureReport report = RegistryHiveExposure.GetReport(
                    InterestingFiles.InterestingFiles.GetRegistryHiveBackups());

                const int maxFindingsToPrint = 20;
                foreach (RegistryHiveExposureFinding finding in report.Findings.Take(maxFindingsToPrint))
                {
                    if (finding.Kind == RegistryHiveExposureKind.UnsafeLiveAcl)
                    {
                        Beaprint.BadPrint($"    Unsafe live hive ACL: {finding.Path}");
                        Beaprint.BadPrint($"      Read access granted to enabled SID: {finding.Trustee}");
                        Beaprint.GrayPrint("      Existing or future shadow copies may make this locked hive readable.");
                    }
                    else
                    {
                        string source = finding.Kind == RegistryHiveExposureKind.ReadableShadowCopy
                            ? "VSS shadow copy"
                            : "backup";
                        Beaprint.BadPrint($"    Readable {finding.HiveName} {source}: {finding.Path}");
                        if (!string.IsNullOrEmpty(finding.Trustee))
                        {
                            Beaprint.BadPrint($"      File-data read access granted to unprivileged SID: {finding.Trustee}");
                            Beaprint.GrayPrint("      The ACL was inspected; no hive contents were read.");
                        }
                        else
                        {
                            Beaprint.GrayPrint("      Access was verified by opening a read-only handle; no hive contents were read.");
                        }
                    }
                }

                if (report.Findings.Count == 0)
                {
                    Beaprint.GoodPrint("    No unsafe live hive ACLs or readable registry hive copies were found.");
                }
                else if (report.Findings.Count > maxFindingsToPrint)
                {
                    Beaprint.GrayPrint($"    Showing {maxFindingsToPrint}/{report.Findings.Count} registry hive exposures.");
                }

                if (report.ShadowCopyEnumerationSucceeded)
                {
                    string limitSuffix = report.ShadowCopyLimitReached ? " (scan limit reached)" : "";
                    Beaprint.GrayPrint($"    VSS shadow copies checked: {report.ShadowCopiesChecked}{limitSuffix}");
                }
                else if (report.ShadowDeviceProbeUsed)
                {
                    Beaprint.GrayPrint($"    VSS WMI enumeration unavailable; probed {report.ShadowCopiesChecked} bounded device IDs.");
                }
                else
                {
                    Beaprint.GrayPrint("    VSS shadow copies could not be enumerated in the current context.");
                }
            }
            catch (Exception ex)
            {
                Beaprint.PrintException(ex.Message);
            }
        }

        void PrintNtdsZipBackups()
        {
            Beaprint.MainPrint("ZIP-wrapped NTDS backup exposure indicators", "T1003.003");
            ZipNtdsBackupReport report = ZipNtdsBackupIndicator.Scan();
            foreach (ZipNtdsBackupFinding finding in report.Findings)
            {
                Beaprint.BadPrint($"    Backup exposure indicator: {finding.Path}");
                Beaprint.GrayPrint($"      ZIP members: {finding.NtdsMember}, {finding.SystemMember}");
                Beaprint.GrayPrint("      Readable archive metadata only; this does not establish usable credentials or exploitability.");
            }
            foreach (string path in report.UnknownPaths)
            {
                Beaprint.GrayPrint($"    Inspection unknown (inaccessible, corrupt, encrypted, truncated, or over limit): {path}");
            }
            if (report.LimitReached)
            {
                Beaprint.GrayPrint("    Inspection incomplete: archive count or time limit reached; at least one candidate may be skipped.");
            }
            if (report.Findings.Count == 0 && report.UnknownPaths.Count == 0 && !report.LimitReached)
            {
                Beaprint.GoodPrint("    No matching ZIP backup metadata found in the inspected locations.");
            }
        }

        void PrintApacheSystemWebRoot()
        {
            ApacheSystemWebRootReport report = ApacheSystemWebRoot.Scan();
            if (report == null) return;
            Beaprint.MainPrint((report.Layout ?? "Apache") + " Apache served-root permissions", "T1505.003");
            Beaprint.NoColorPrint("    Service: " + (report.ServiceName ?? "unresolved"));
            if (report.Root != null)
            {
                Beaprint.NoColorPrint("    DocumentRoot: " + report.Root.Path);
                if (report.Root.CreateFileAcl == IisCreateFileAcl.ManualReview &&
                    !string.IsNullOrEmpty(report.Root.Trustee))
                    Beaprint.GrayPrint("    Create-file Allow indicated for current token SID " +
                        report.Root.Trustee + "; effective access requires manual review.");
                else if (report.Root.CreateFileAcl == IisCreateFileAcl.Denied)
                    Beaprint.GrayPrint("    Create-file denied by matching ACL entry.");
                else if (report.Root.CreateFileAcl == IisCreateFileAcl.NoMatch)
                    Beaprint.GrayPrint("    No matching create-file Allow in inspected ACL.");
                else
                    Beaprint.GrayPrint("    Create-file ACL: " + report.Root.Reason);
            }
            Beaprint.GrayPrint("    " + report.Note);
            Beaprint.GrayPrint("    A writable served root becomes a host escalation route only when the service executes attacker-controlled server-side content with a privileged token.");
        }

        void PrintIisServedRoots()
        {
            IisServedRootReport report = IisServedRootPermissions.Scan();
            if (report.Roots.Count == 0 && !report.ConfigReadable && report.Note == null) return; // IIS absent.
            Beaprint.MainPrint("IIS served-root create-file permissions", "T1505.003");
            Beaprint.LinkPrint("https://book.hacktricks.wiki/en/network-services-pentesting/pentesting-web/iis-internet-information-services");
            foreach (IisServedRoot root in report.Roots)
            {
                Beaprint.NoColorPrint($"    {root.Path}");
                if (!root.Configured)
                {
                    Beaprint.GrayPrint("      Default inetpub candidate only; no active site mapping evidence. Manual review.");
                    continue;
                }
                Beaprint.GrayPrint($"      Site: {root.Site}; application: {root.Application}; pool: {root.Pool ?? "unspecified"} (auto-start {(root.AutoStartConfigured ? "enabled" : "disabled")}; runtime state unverified)");
                Beaprint.GrayPrint("      " + IisServedRootPermissions.DescribePoolIdentity(root.PoolIdentity));
                if (root.CreateFileAcl == IisCreateFileAcl.ManualReview)
                {
                    Beaprint.GrayPrint($"      Effective current-token create-file: manual review. {root.Reason}");
                    if (!string.IsNullOrEmpty(root.Trustee))
                        Beaprint.GrayPrint($"      Matching enabled-token SID Allow: {root.Trustee}");
                }
                else if (root.CreateFileAcl == IisCreateFileAcl.Denied)
                    Beaprint.GrayPrint("      Create-file denied by matching ACL entry.");
                else
                    Beaprint.GrayPrint("      No matching create-file Allow in inspected ACL.");
                Beaprint.GrayPrint(root.AspxHandlerConfigured
                    ? "      ASPX handler configured in applicationHost.config; per-path overrides and execution unverified."
                    : "      Served content; server-side execution unverified.");
            }
            if (!string.IsNullOrEmpty(report.Note)) Beaprint.GrayPrint("    " + report.Note);
            if (report.LimitReached) Beaprint.GrayPrint("    IIS inspection incomplete: path, configuration, or time limit reached.");
            if (report.Roots.Count == 0 && report.ConfigReadable && !report.LimitReached)
                Beaprint.GoodPrint("    No eligible local physical roots in the inspected IIS configuration.");
            if (report.AdcsWebEnrollment.Count > 0)
            {
                Beaprint.InfoPrint("  Local AD CS Web Enrollment posture (ESC8 configuration leads)");
                Beaprint.LinkPrint("https://book.hacktricks.wiki/en/windows-hardening/active-directory-methodology/ad-certificates/domain-escalation.html#ntlm-relay-to-ad-cs-http-endpoints--esc8");
                foreach (IisAdcsWebEnrollmentFinding finding in report.AdcsWebEnrollment)
                {
                    string summary = $"    {finding.Site}{finding.Path}: HTTP {(finding.HttpBinding ? "yes" : "no")}; HTTPS {(finding.HttpsBinding ? "yes" : "no")}; Windows auth {Show(finding.WindowsAuthentication)}; NTLM-capable provider {Show(finding.NtlmProvider)}; EPA {finding.EpaTokenChecking}; Require SSL {Show(finding.RequireSsl)}.";
                    Beaprint.NoColorPrint(summary);
                    if (finding.Candidate)
                        Beaprint.BadPrint("      ESC8 configuration candidate. Endpoint reachability, web.config overrides, coercion, template enrollment, and runtime state are unverified.");
                    else
                        Beaprint.GrayPrint("      Local configuration does not establish an ESC8 candidate; inspect effective endpoint settings and runtime state.");
                    if (finding.FileLevelOverride)
                        Beaprint.GrayPrint("      File-level IIS location override exists; effective certificate request endpoint behavior is unknown.");
                }
            }
        }

        private static string Show(bool? value) => value.HasValue ? (value.Value ? "yes" : "no") : "unknown";

        private static void PrintMcAffeSitelistFiles()
        {
            try
            {
                Beaprint.MainPrint("Looking for McAfee Sitelist.xml Files", "T1552.001");
                var sitelistFilesInfos = McAfee.GetMcAfeeSitelistInfos();

                foreach (var sitelistFilesInfo in sitelistFilesInfos)
                {
                    Beaprint.NoColorPrint($"   Path:                    {sitelistFilesInfo.Path}");

                    if (!string.IsNullOrEmpty(sitelistFilesInfo.ParseException))
                    {
                        Beaprint.NoColorPrint($"   Parse Exception:           {sitelistFilesInfo.ParseException}");
                    }

                    foreach (var site in sitelistFilesInfo.Sites)
                    {
                        Beaprint.NoColorPrint($"    Share Name            :       {site.ShareName}");
                        PrintColored($"    User Name             :       {site.UserName}", !string.IsNullOrWhiteSpace(site.UserName));
                        PrintColored($"    Server                :       {site.Server}", !string.IsNullOrWhiteSpace(site.Server));
                        PrintColored($"    Encrypted Password    :       {site.EncPassword}", !string.IsNullOrWhiteSpace(site.EncPassword));
                        PrintColored($"    Decrypted Password    :       {site.DecPassword}", !string.IsNullOrWhiteSpace(site.DecPassword));
                        Beaprint.NoColorPrint($"    Domain Name           :       {site.DomainName}\n" +
                                                     $"    Name                  :       {site.Name}\n" +
                                                     $"    Type                  :       {site.Type}\n" +
                                                     $"    Relative Path         :       {site.RelativePath}\n");
                    }

                    Beaprint.PrintLineSeparator();
                }
            }
            catch (Exception ex)
            {
                Beaprint.PrintException(ex.Message);
            }
        }

        private static void PrintColored(string str, bool isBad)
        {
            if (isBad)
            {
                Beaprint.BadPrint(str);
            }
            else
            {
                Beaprint.NoColorPrint(str);
            }
        }

        void PrintWSLDistributions()
        {
            Beaprint.MainPrint("Looking for Linux shells/distributions - wsl.exe, bash.exe", "T1059.004");
            List<string> linuxShells = InterestingFiles.InterestingFiles.GetLinuxShells();
            string hive = "HKCU";
            string basePath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Lxss";
            const string linpeas = "linpeas.sh";

            if (linuxShells.Any())
            {
                foreach (string path in linuxShells)
                {
                    Beaprint.BadPrint("    " + path);
                }

                Beaprint.BadPrint("");

                try
                {
                    var wslKeys = RegistryHelper.GetRegSubkeys(hive, basePath);

                    if (wslKeys.Any())
                    {
                        const string distribution = "Distribution";
                        const string rootDirectory = "Root directory";
                        const string runWith = "Run command";
                        const string wslUser = "WSL user";
                        const string root = "root";


                        var colors = new Dictionary<string, string>();
                        new List<string> { linpeas, distribution, rootDirectory, runWith, wslUser, root }
                         .ForEach(str => colors.Add(str, Beaprint.ansi_color_bad));

                        Beaprint.BadPrint("    Found installed WSL distribution(s) - listed below");
                        Beaprint.AnsiPrint($"    Run {linpeas} in your WSL distribution(s) home folder(s).\n", colors);

                        foreach (var wslKey in wslKeys)
                        {
                            try
                            {
                                string distributionSubKey = $"{basePath}\\{wslKey}";
                                string distributionRootDirectory = $"{RegistryHelper.GetRegValue(hive, distributionSubKey, "BasePath")}\\rootfs";
                                string distributionName = RegistryHelper.GetRegValue(hive, distributionSubKey, "DistributionName");
                                string user = WSLHelper.TryGetRootUser(distributionName, wslKey);

                                Beaprint.AnsiPrint($"    {distribution}:      \"{distributionName}\"\n" +
                                                   $"    {wslUser}:          \"{user}\"\n" +
                                                   $"    {rootDirectory}:    \"{distributionRootDirectory}\"\n" +
                                                   $"    {runWith}:       wsl.exe --distribution \"{distributionName}\"",
                                                    colors);
                                Beaprint.PrintLineSeparator();
                            }
                            catch (Exception ex) { }
                        }

                        // try to run linpeas.sh in the default distribution
                        Beaprint.ColorPrint($"  Running {linpeas} in the default distribution\n" +
                                            $"  Using linpeas.sh URL: {Checks.LinpeasUrl}", Beaprint.LBLUE);

                        if (Checks.IsLinpeas)
                        {
                            try
                            {
                                WSLHelper.RunLinpeas(Checks.LinpeasUrl);
                            }
                            catch (Exception ex)
                            {
                                Beaprint.PrintException($"    Unable to run linpeas.sh: {ex.Message}");
                            }
                        }
                        else
                        {
                            Beaprint.ColorPrint("   [!] Check skipped, if you want to run it, please specify '-linpeas=[url]' argument", Beaprint.YELLOW);
                        }
                    }
                    else
                    {
                        Beaprint.GoodPrint("    WSL - no installed Linux distributions found.");
                    }
                }
                catch (Exception) { }
            }
        }

        void PrintCachedGPPPassword()
        {
            try
            {
                Beaprint.MainPrint("Cached GPP Passwords", "T1552.006");
                Dictionary<string, Dictionary<string, string>> gpp_passwords = GPP.GetCachedGPPPassword();

                Dictionary<string, string> gppColors = new Dictionary<string, string>()
                    {
                        { "cpassword.*", Beaprint.ansi_color_bad },
                    };

                foreach (KeyValuePair<string, Dictionary<string, string>> entry in gpp_passwords)
                {
                    Beaprint.BadPrint("    Found " + entry.Key);
                    Beaprint.DictPrint(entry.Value, gppColors, true);
                }

            }
            catch (Exception ex)
            {
                Beaprint.PrintException(ex.Message);
            }
        }

        void PrintPossCredsRegs()
        {
            try
            {
                string[] passRegHkcu = new string[] { @"Software\ORL\WinVNC3\Password", @"Software\TightVNC\Server", @"Software\SimonTatham\PuTTY\Sessions" };
                string[] passRegHklm = new string[] { @"SYSTEM\CurrentControlSet\Services\SNMP" };

                Beaprint.MainPrint("Looking for possible regs with creds", "T1552.002");
                Beaprint.LinkPrint("https://book.hacktricks.wiki/en/windows-hardening/windows-local-privilege-escalation/index.html#inside-the-registry");

                string winVnc4 = RegistryHelper.GetRegValue("HKLM", @"SOFTWARE\RealVNC\WinVNC4", "password");
                if (!string.IsNullOrEmpty(winVnc4.Trim()))
                {
                    Beaprint.BadPrint(winVnc4);
                }

                foreach (string regHkcu in passRegHkcu)
                {
                    Beaprint.DictPrint(RegistryHelper.GetRegValues("HKCU", regHkcu), false);
                }

                foreach (string regHklm in passRegHklm)
                {
                    Beaprint.DictPrint(RegistryHelper.GetRegValues("HKLM", regHklm), false);
                }
            }
            catch (Exception ex)
            {
                Beaprint.PrintException(ex.Message);
            }

            PrintWinScpSavedPasswords();
        }

        // WinSCP's installed default is per-user registry storage. HKCU\Software
        // (outside Classes) is shared between WOW64 views, so do not double-count it.
        internal const string WinScpRegistryPath = @"Software\Martin Prikryl\WinSCP 2";
        internal const int WinScpSessionLimit = 64;
        internal static readonly string[] WinScpPasswordValueNames =
        {
            "Password", "ProxyPasswordEnc", "TunnelPassword"
        };

        internal static bool? AssessWinScpMasterPassword(int result, uint type, uint size, byte[] data)
        {
            if (result == 2) return false; // ERROR_FILE_NOT_FOUND: vendor default is disabled.
            if (result != 0 || type != 4 || size != 4 || data == null || data.Length != 4)
                return null; // Only a successfully read REG_DWORD establishes the setting.
            return BitConverter.ToUInt32(data, 0) != 0;
        }

        internal static bool IsWinScpPasswordArtifact(int result, uint type, uint size, bool? masterPassword)
        {
            // REG_SZ with more than a UTF-16 terminator. Contents/validity are not tested.
            return masterPassword == false && result == 0 && type == 1 && size > 2 && size % 2 == 0;
        }

        private static void PrintWinScpSavedPasswords()
        {
            int artifacts = 0;
            bool partial = false;
            bool limited = false;
            try
            {
                using (RegistryKey root = RegistryHelper.GetReg("HKCU", WinScpRegistryPath))
                {
                    if (root == null) return;
                    bool? masterPassword = false;
                    using (RegistryKey security = root.OpenSubKey(@"Configuration\Security", false))
                    {
                        if (security != null)
                        {
                            byte[] flag = new byte[4];
                            uint size = 4;
                            uint type;
                            int result = Advapi32.RegQueryValueExW(security.Handle, "UseMasterPassword",
                                IntPtr.Zero, out type, flag, ref size);
                            masterPassword = AssessWinScpMasterPassword(result, type, size, flag);
                        }
                    }
                    if (masterPassword == true) return;
                    if (!masterPassword.HasValue)
                    {
                        Beaprint.GrayPrint("    WinSCP master-password setting is unreadable or malformed; saved-password exposure is unknown.");
                        return;
                    }

                    using (RegistryKey sessions = root.OpenSubKey("Sessions", false))
                    {
                        if (sessions == null) return;
                        for (uint index = 0; index < WinScpSessionLimit; index++)
                        {
                            var name = new StringBuilder(256); // Maximum registry key component + terminator.
                            uint length = (uint)name.Capacity;
                            int result = Advapi32.RegEnumKeyExW(sessions.Handle, index, name, ref length,
                                IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
                            if (result == 259) break; // ERROR_NO_MORE_ITEMS
                            if (result != 0)
                            {
                                partial = true;
                                continue;
                            }
                            if (index == WinScpSessionLimit - 1) limited = true;
                            try
                            {
                                using (RegistryKey session = sessions.OpenSubKey(name.ToString(), false))
                                {
                                    if (session == null) continue;
                                    foreach (string valueName in WinScpPasswordValueNames)
                                    {
                                        uint size = 0;
                                        uint type;
                                        // NULL lpData: query only type/size, never retrieve password bytes.
                                        result = Advapi32.RegQueryValueExW(session.Handle, valueName,
                                            IntPtr.Zero, out type, null, ref size);
                                        if (IsWinScpPasswordArtifact(result, type, size, masterPassword)) artifacts++;
                                        if (result != 0 && result != 2) partial = true;
                                    }
                                }
                            }
                            catch (Exception) { partial = true; }
                        }
                    }
                }
            }
            catch (Exception) { partial = true; }

            if (artifacts > 0)
            {
                Beaprint.BadPrint($"    WinSCP: {artifacts} saved-password artifact(s) in HKCU\\{WinScpRegistryPath}\\Sessions; master password is disabled or absent.");
                Beaprint.LinkPrint("https://winscp.net/eng/docs/security_credentials#storing_password",
                    "Remove unneeded saved passwords or configure a strong WinSCP master password.");
                Beaprint.GrayPrint("    Only Password, ProxyPasswordEnc and TunnelPassword value type/size metadata was inspected; no password data was read. Format, validity and OS-account reuse are unverified.");
            }
            if (partial || limited)
                Beaprint.GrayPrint("    WinSCP registry scan was incomplete (access/read failure or 64-session limit); remaining saved-password exposure is unknown.");
        }

        void PrintUserCredsFiles()
        {
            try
            {
                string pattern_color = "[cC][rR][eE][dD][eE][nN][tT][iI][aA][lL]|[pP][aA][sS][sS][wW][oO][rR][dD]";
                var validExtensions = new HashSet<string>
                {
                    ".cnf",
                    ".conf",
                    ".doc",
                    ".docx",
                    ".json",
                    ".xlsx",
                    ".xml",
                    ".yaml",
                    ".yml",
                    ".txt",
                };

                var colorF = new Dictionary<string, string>()
                {
                    { pattern_color, Beaprint.ansi_color_bad },
                };

                Beaprint.MainPrint("Looking for possible password files in users homes", "T1552.001");
                Beaprint.LinkPrint("https://book.hacktricks.wiki/en/windows-hardening/windows-local-privilege-escalation/index.html#files-and-registry-credentials");
                var fileInfos = SearchHelper.SearchUserCredsFiles();

                foreach (var fileInfo in fileInfos)
                {
                    if (!fileInfo.Filename.Contains("."))
                    {
                        Beaprint.AnsiPrint("    " + fileInfo.FullPath, colorF);
                    }
                    else
                    {
                        string extLower = fileInfo.Extension.ToLower();

                        if (validExtensions.Contains(extLower))
                        {
                            Beaprint.AnsiPrint("    " + fileInfo.FullPath, colorF);
                        }
                    }
                }

                string drive = Environment.GetEnvironmentVariable("SystemDrive");
                string driveRoot = string.IsNullOrEmpty(drive) ? null : drive.TrimEnd('\\') + "\\";
                var profileCandidates = SearchHelper.RootDirUsers
                    .Where(file => !file.IsDirectory && string.Equals(file.Filename, "profiles.xml", StringComparison.OrdinalIgnoreCase))
                    .Select(file => file.FullPath);
                RemoteDesktopPlusProfileReport profiles = RemoteDesktopPlusProfiles.Scan(driveRoot, profileCandidates);
                foreach (string path in profiles.Paths)
                {
                    string safePath = new string(path.Select(c => char.IsControl(c) ? '?' : c).ToArray());
                    Beaprint.BadPrint("    Remote Desktop Plus-like profile export: " + safePath +
                        " | stored-password marker present; recovery unverified");
                }
                if (profiles.Partial || profiles.LimitReached)
                    Beaprint.GrayPrint("    Remote-session profile visibility partial: inaccessible path, file size, or scan limit.");
            }
            catch (Exception ex)
            {
                Beaprint.PrintException(ex.Message);
            }
        }

        private const int MaxHistoryFiles = 16;
        private const int MaxHistoryBytes = 512 * 1024;
        private const int MaxHistoryFindings = 8;
        private const int MaxHistoryLines = 10000;

        internal static string ClassifyPsReadLineCommand(string line)
        {
            if (string.IsNullOrWhiteSpace(line) || line.Length > 4096 ||
                line.TrimStart().StartsWith("#", StringComparison.Ordinal)) return null;
            bool cmdkey = line.IndexOf("cmdkey", StringComparison.OrdinalIgnoreCase) >= 0;
            bool netUser = line.IndexOf("net", StringComparison.OrdinalIgnoreCase) >= 0 &&
                line.IndexOf("user", StringComparison.OrdinalIgnoreCase) >= 0;
            bool schtasks = line.IndexOf("schtasks", StringComparison.OrdinalIgnoreCase) >= 0;
            if (!cmdkey && !netUser && !schtasks) return null;

            const RegexOptions options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
            TimeSpan timeout = TimeSpan.FromMilliseconds(50);
            if (cmdkey && Regex.IsMatch(line, @"\bcmdkey(?:\.exe)?\b[^\r\n]*\s/pass:(?:""(?![$%])[^""]+""|[^\s""'/$%]+)", options, timeout))
                return "cmdkey /pass:<value>";
            if (netUser && Regex.IsMatch(line, @"\bnet(?:\.exe)?\s+user\s+(?:""[^""]+""|\S+)\s+(?![/*$%])(?:""(?![$%])[^""]+""|[^\s""']+)", options, timeout))
                return "net user <account> <password>";
            if (schtasks && Regex.IsMatch(line, @"\bschtasks(?:\.exe)?\b[^\r\n]*\s/rp\s+(?![/*$%])(?:""(?![$%])[^""]+""|[^\s""']+)", options, timeout))
                return "schtasks /rp <password>";
            return null;
        }

        private static void PrintPsReadLineCredentialHistory()
        {
            Beaprint.MainPrint("PSReadLine history with plaintext credential arguments", "T1552.003");
            Beaprint.LinkPrint("https://learn.microsoft.com/en-us/powershell/module/psreadline/about/about_psreadline",
                "History may retain credential-bearing commands; no command text or password is printed.");

            const string historySuffix = @"\AppData\Roaming\Microsoft\Windows\PowerShell\PSReadLine\ConsoleHost_history.txt";
            var histories = (SearchHelper.RootDirUsers ?? new List<CustomFileInfo>())
                .Where(file => !file.IsDirectory && file.FullPath != null &&
                    file.FullPath.EndsWith(historySuffix, StringComparison.OrdinalIgnoreCase))
                .Select(file => file.FullPath)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
                .Take(MaxHistoryFiles + 1).ToList();

            bool isPartial = SearchHelper.RootDirUsers == null || histories.Count > MaxHistoryFiles;
            int findings = 0;
            foreach (string path in histories.Take(MaxHistoryFiles))
            {
                if (findings >= MaxHistoryFindings) { isPartial = true; break; }
                try
                {
                    if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                    { isPartial = true; continue; }
                    using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                        FileShare.ReadWrite | FileShare.Delete, 4096, FileOptions.SequentialScan))
                    {
                        if (stream.Length > MaxHistoryBytes) isPartial = true;
                        var bytes = new byte[(int)Math.Min(stream.Length, MaxHistoryBytes)];
                        int read = 0;
                        while (read < bytes.Length)
                        {
                            int count = stream.Read(bytes, read, bytes.Length - read);
                            if (count == 0) break;
                            read += count;
                        }
                        Encoding encoding = read >= 2 && bytes[0] == 0xff && bytes[1] == 0xfe
                            ? Encoding.Unicode : Encoding.UTF8;
                        using (var reader = new StringReader(encoding.GetString(bytes, 0, read)))
                        {
                            int lineNumber = 0;
                            string line;
                            while ((line = reader.ReadLine()) != null)
                            {
                                if (++lineNumber > MaxHistoryLines) { isPartial = true; break; }
                                string kind = ClassifyPsReadLineCommand(line);
                                if (kind == null) continue;
                                string safePath = new string(path.Take(220)
                                    .Select(c => char.IsControl(c) ? '?' : c).ToArray());
                                Beaprint.BadPrint("    Credential argument in " + safePath +
                                    " (line " + lineNumber + ", " + kind + "; value redacted)");
                                if (++findings >= MaxHistoryFindings) { isPartial = true; break; }
                            }
                        }
                    }
                }
                catch (Exception)
                {
                    isPartial = true; // Missing or unreadable history is unknown, not clean.
                }
            }
            if (findings == 0) Beaprint.GrayPrint("    No credential-bearing commands found in readable, bounded ConsoleHost histories.");
            if (isPartial) Beaprint.GrayPrint("    History review was partial (file count, size, access, line, or finding limit).");
            Beaprint.GrayPrint("    A command in history does not prove that the credential still works or belongs to a privileged account.");
        }

        private static void PrintMRemoteNgConnectionFiles()
        {
            Beaprint.MainPrint("Readable mRemoteNG connection XML", "T1552.001");
            MRemoteNgConnectionReport report = MRemoteNgConnectionFiles.ScanCurrentUser();
            foreach (MRemoteNgConnectionFinding finding in report.Findings)
            {
                string safePath = new string(finding.Path.Select(c => char.IsControl(c) ? '?' : c).ToArray());
                string count = finding.EncryptedNodeCount.HasValue
                    ? finding.EncryptedNodeCount.Value.ToString()
                    : "unavailable (full-file encryption)";
                Beaprint.BadPrint("    " + safePath + " | encrypted nodes: " + count);
            }
            if (report.Findings.Count == 0) Beaprint.NotFoundPrint();
            if (report.LimitReached || report.Partial)
                Beaprint.GrayPrint("    Partial visibility: a directory, candidate, or best-effort time limit was reached, or a path could not be inspected.");
            Beaprint.GrayPrint("    Encrypted entries are a credential lead; recovery depends on the configuration and master password.");
            Beaprint.GrayPrint("    Only accessible local profile paths were checked; malformed files and hidden stores may be missed.");
        }

        private static void PrintVelociraptorServerConfig()
        {
            Beaprint.MainPrint("Readable forensic server configuration", "T1552.001");
            ServerConfigReport report = VelociraptorServerConfig.Collect();
            foreach (ServerConfigFinding finding in report.Findings)
            {
                string safePath = new string(finding.Path.Select(c => char.IsControl(c) ? '?' : c).ToArray());
                switch (finding.State)
                {
                    case ServerConfigState.ReadableWithCaKey:
                        Beaprint.BadPrint("    " + safePath + " | readable; CA private-key marker present");
                        break;
                    case ServerConfigState.ReadableWithoutCaKey:
                        Beaprint.GrayPrint("    " + safePath + " | readable; CA private-key marker absent");
                        break;
                    default:
                        Beaprint.GrayPrint("    " + safePath + " | " + finding.State + "; contents unknown");
                        break;
                }
            }
            if (report.Findings.Count == 0) Beaprint.NotFoundPrint();
            if (report.Partial) Beaprint.GrayPrint("    Partial visibility: a path, file-size, or best-effort time limit prevented inspection.");
            Beaprint.GrayPrint("    Metadata/marker only; no key material is printed. API access also requires a suitable server identity and role.");
            Beaprint.GrayPrint("    Up to six direct local installation paths were checked; custom paths and offline CA keys may be missed.");
        }

        void PrintRecycleBin()
        {
            try
            {
                //string pattern_bin = _patternsFileCreds + ";*password*;*credential*";
                string pattern_bin = string.Join(";", patternsFileCreds) + ";*password*;*credential*";

                Dictionary<string, string> colorF = new Dictionary<string, string>()
                {
                    { _patternsFileCredsColor + "|.*password.*|.*credential.*", Beaprint.ansi_color_bad },
                };

                Beaprint.MainPrint("Looking inside the Recycle Bin for creds files", "T1552.001");
                Beaprint.LinkPrint("https://book.hacktricks.wiki/en/windows-hardening/windows-local-privilege-escalation/index.html#files-and-registry-credentials");
                List<Dictionary<string, string>> recy_files = InterestingFiles.InterestingFiles.GetRecycleBin();

                foreach (Dictionary<string, string> rec_file in recy_files)
                {
                    foreach (string pattern in pattern_bin.Split(';'))
                    {
                        if (Regex.Match(rec_file["Name"], pattern.Replace("*", ".*"), RegexOptions.IgnoreCase).Success)
                        {
                            Beaprint.DictPrint(rec_file, colorF, true);
                            Console.WriteLine();
                        }
                    }
                }

                if (recy_files.Count <= 0)
                {
                    Beaprint.NotFoundPrint();
                }

                Beaprint.MainPrint("Deleted archive candidates in accessible Recycle Bins", "T1552.001");
                RecycleBinArchiveResult archives = RecycleBinArchiveIndicator.Scan();
                foreach (RecycleBinArchiveCandidate archive in archives.Candidates)
                {
                    int ageDays = Math.Max(0, (int)(DateTime.UtcNow - archive.DeletedUtc).TotalDays);
                    Beaprint.GrayPrint("  " + archive.OriginalName +
                        " | deleted " + ageDays + " days ago" +
                        " | $R: " + archive.RecycledPath +
                        " | size: " + (archive.Size.HasValue ? archive.Size.Value.ToString() + " bytes" : "unknown") +
                        " | access: " + archive.Accessibility +
                        (archive.LikelyBackup ? " | backup/config name" : ""));
                }
                if (archives.Candidates.Count == 0) Beaprint.NotFoundPrint();
                Beaprint.GrayPrint("  Metadata only; archive contents and credentials were not inspected.");
                Beaprint.GrayPrint("  Scan limits: 16 volumes, 128 SID folders, 4096 entries, 1024 $I records, 20 candidates, 4096 bytes per $I; 3-second best-effort budget.");
                if (archives.Partial || archives.MalformedRecords > 0)
                    Beaprint.GrayPrint("  Partial visibility: limits, access errors, skipped reparse points, or malformed $I metadata (" +
                        archives.MalformedRecords + " malformed); additional candidates may be unseen.");
                Beaprint.GrayPrint("  Visibility depends on the current identity and Recycle Bin ACLs; no finding does not prove absence.");
            }
            catch (Exception ex)
            {
                Beaprint.PrintException(ex.Message);
            }
        }

        void PrintUsersInterestingFiles()
        {
            try
            {
                var colorF = new Dictionary<string, string>
                {
                    { _patternsFileCredsColor, Beaprint.ansi_color_bad },
                };

                Beaprint.MainPrint("Searching known files that can contain creds in home", "T1552.001");
                Beaprint.LinkPrint("https://book.hacktricks.wiki/en/windows-hardening/windows-local-privilege-escalation/index.html#files-and-registry-credentials");

                var files = SearchHelper.SearchUsersInterestingFiles();

                Beaprint.AnsiPrint("    " + string.Join("\n    ", files), colorF);

                var artifacts = SearchHelper.SearchMessengerAndRecoveryArtifacts();
                if (artifacts.Count > 0)
                {
                    Beaprint.InfoPrint("    Messaging and recovery file candidates from cached user inventory:");
                    foreach (string artifact in artifacts)
                        Beaprint.GrayPrint("      " + artifact);
                    Beaprint.GrayPrint("    File names are review leads; accessibility, archive contents, and recovery keys were not checked.");
                }
            }
            catch (Exception ex)
            {
                Beaprint.PrintException(ex.Message);
            }
        }

        void PrintUsersDocsKeys()
        {
            try
            {
                Beaprint.MainPrint("Looking for documents --limit 100--", "T1083");
                List<string> docFiles = InterestingFiles.InterestingFiles.ListUsersDocs();
                Beaprint.ListPrint(MyUtils.GetLimitedRange(docFiles, 100));
            }
            catch (Exception ex)
            {
                Beaprint.PrintException(ex.Message);
            }
        }

        void PrintRecentFiles()
        {
            try
            {
                Beaprint.MainPrint("Recent files --limit 70--", "T1083");
                List<Dictionary<string, string>> recFiles = KnownFileCredsInfo.GetRecentFiles();

                Dictionary<string, string> colorF = new Dictionary<string, string>()
                {
                    { _patternsFileCredsColor, Beaprint.ansi_color_bad },
                };

                if (recFiles.Count != 0)
                {
                    foreach (Dictionary<string, string> recF in MyUtils.GetLimitedRange(recFiles, 70))
                    {
                        Beaprint.AnsiPrint("    " + recF["Target"] + "(" + recF["Accessed"] + ")", colorF);
                    }
                }
                else
                {
                    Beaprint.NotFoundPrint();
                }
            }
            catch (Exception ex)
            {
                Beaprint.PrintException(ex.Message);
            }
        }

        void PrintOtherUsersInterestingFiles()
        {
            try
            {
                Beaprint.MainPrint("Searching interesting files in other users home directories (can be slow)\n", "T1552.001");

                // check if admin already, if yes, print a message, if not, try to enumerate all files
                if (MyUtils.IsHighIntegrity())
                {
                    Beaprint.BadPrint("     You are already Administrator, check users home folders manually.");
                }
                else
                // get all files and check them
                {
                    var users = User.GetOtherUsersFolders();

                    foreach (var user in users)
                    {
                        Beaprint.GoodPrint($"     Checking folder: {user}\n");

                        var files = SearchHelper.GetFilesFast(user, isFoldersIncluded: true);

                        foreach (var file in files)
                        {
                            try
                            {
                                FileAttributes attr = File.GetAttributes(file.FullPath);
                                if ((attr & FileAttributes.Directory) == FileAttributes.Directory)
                                {
                                    List<string> dirRights = PermissionsHelper.GetPermissionsFolder(file.FullPath, Checks.CurrentUserSiDs, PermissionType.WRITEABLE_OR_EQUIVALENT);

                                    if (dirRights.Count > 0)
                                    {
                                        Beaprint.BadPrint($"     Folder Permissions \"{file.FullPath}\": " + string.Join(",", dirRights));
                                    }
                                }
                                else
                                {
                                    List<string> fileRights = PermissionsHelper.GetPermissionsFile(file.FullPath, Checks.CurrentUserSiDs, PermissionType.WRITEABLE_OR_EQUIVALENT);

                                    if (fileRights.Count > 0)
                                    {
                                        Beaprint.BadPrint($"     File Permissions \"{file.FullPath}\": " + string.Join(",", fileRights));
                                    }
                                }
                            }
                            catch (Exception)
                            {
                            }
                        }

                        Beaprint.PrintLineSeparator();
                    }
                }
            }
            catch (Exception ex)
            {
                Beaprint.PrintException(ex.Message);
            }
        }

        void PrintHiddenFilesAndFolders()
        {
            HashSet<string> excludedFilenames = new HashSet<string>()
                {
                    "cache.bin",
                    "container.dat",
                    "desktop.ini",
                    "iconcache.db",
                    "ntuser.ini",
                    "ntuser.dat",
                    "ntuser.dat.log1",
                    "ntuser.dat.log2",
                    "pof.dat.log1",
                    "pof.dat.log2",
                    "privateregistry.bin.log1",
                    "privateregistry.bin.log2",
                    "settings.dat.log1",
                    "settings.dat.log2",
                    "thumbs.db",
                    "user.dat.log1",
                    "user.dat.log2",
                    "userclasses.dat",
                    "userclasses.dat.log1",
                    "userclasses.dat.log2",
                    "usrclass.dat",
                    "usrclass.dat.log1",
                    "usrclass.dat.log2",
                };

            HashSet<string> excludedExtensions = new HashSet<string>()
                {
                    ".blf",
                    ".igpi",
                    ".regtrans-ms",
                    ".search-ms",
                    ".suo",
                };

            HashSet<string> excludedKnownFolders = new HashSet<string>()
                {
                    "accountpictures",
                    "appdata",
                    "application data",
                    "cookies",
                    "desktop",
                    "documents",
                    "intelgraphicsprofiles",
                    "libraries",
                    "local settings",
                    "my documents",
                    "nethood",
                    "printhood",
                    "recent",
                    "sendto",
                    "start menu",
                    "templates",
                };

            var systemDrive = Environment.GetEnvironmentVariable("SystemDrive");

            Beaprint.MainPrint($"Searching hidden files or folders in {systemDrive}\\Users home (can be slow)\n", "T1564.001");

            foreach (var file in SearchHelper.RootDirUsers)
            {
                try
                {
                    if (File.GetAttributes(file.FullPath).HasFlag(FileAttributes.Hidden))
                    {
                        if (file.Extension != null && excludedExtensions.Contains(file.Extension.ToLower()))
                        {
                            continue;
                        }

                        if (file.Filename != null && excludedFilenames.Contains(file.Filename.ToLower()))
                        {
                            continue;
                        }

                        // skip well known folders
                        if (excludedKnownFolders.Contains(Path.GetFileName(file.FullPath).ToLower()))
                        {
                            continue;
                        }

                        if (file.FullPath.ToLower().Contains("microsoft"))
                        {
                            continue;
                        }

                        Beaprint.BadPrint($"     {file.FullPath}");
                    }
                }
                catch (PathTooLongException) { }
                catch (Exception)
                {
                    // & other exceptions
                }
            }
        }

        private void PrintExecutablesWithWritePermissions()
        {
            Beaprint.MainPrint("Executable file write-ACL candidates (can be slow)", "T1574");

            var systemDrive = $"{Environment.GetEnvironmentVariable("SystemDrive")}\\";

            var programFilesRoot = Path.Combine(systemDrive, "Program Files");
            var programFilesX86Root = Path.Combine(systemDrive, "Program Files (x86)");
            var excludedDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                Path.Combine(systemDrive, "eSupport"),
                Path.Combine(systemDrive, "PerfLogs"),
                Path.Combine(systemDrive, "ProgramData"),
                programFilesX86Root,
                programFilesRoot,
                Path.Combine(systemDrive, "Windows"),
                Path.Combine(systemDrive, "Windows.old"),
            };

            var currentUserDir = @$"{systemDrive}users\{Environment.GetEnvironmentVariable("USERNAME")}";

            var files = SearchHelper.GetFilesFast(systemDrive, "*", excludedDirs);
            // The startup inventory already traversed both standard install trees.
            files.AddRange(SearchHelper.ProgramFiles);
            files.AddRange(SearchHelper.ProgramFilesX86);
            foreach (string installLocation in InstalledApps.GetInstallLocations())
            {
                if (!excludedDirs.Contains(installLocation) &&
                    !IsCoveredByExecutableInventory(installLocation, systemDrive, excludedDirs,
                        programFilesRoot, programFilesX86Root))
                {
                    files.AddRange(SearchHelper.GetFilesFast(installLocation));
                }
            }

            var findings = FindWritableExecutables(files,
                path => PermissionsHelper.GetPermissionsFile(path, Checks.CurrentUserSiDs,
                    PermissionType.WRITEABLE_OR_EQUIVALENT));
            if (findings.Count > 0)
                Beaprint.GrayPrint("    Confirm effective write access and that a more privileged service, task, installer, or user executes the file before treating it as privilege escalation.");
            foreach (var finding in findings)
            {
                string log = $"     File Permissions \"{finding.Key}\": " + string.Join(",", finding.Value);
                if (IsPathWithin(finding.Key, currentUserDir))
                {
                    Beaprint.NoColorPrint(log);
                }
                else
                {
                    Beaprint.BadPrint(log);
                }
            }
        }

        internal static List<KeyValuePair<string, List<string>>> FindWritableExecutables(
            IEnumerable<CustomFileInfo> files, Func<string, List<string>> getPermissions)
        {
            var findings = new List<KeyValuePair<string, List<string>>>();
            var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var allowedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                ".bat", ".exe", ".ps1", ".cmd"
            };
            foreach (var file in files)
            {
                if (file == null || file.IsDirectory || string.IsNullOrEmpty(file.FullPath) ||
                    !allowedExtensions.Contains(file.Extension) || !seenPaths.Add(file.FullPath)) continue;
                try
                {
                    var rights = getPermissions(file.FullPath);
                    if (rights != null && rights.Any(right => right != null && right.Contains("[Allow:")))
                        findings.Add(new KeyValuePair<string, List<string>>(file.FullPath, rights));
                }
                catch (Exception) { /* Inaccessible files should not stop the scan. */ }
            }
            return findings;
        }

        internal static bool IsCoveredByExecutableInventory(string path, string systemDrive,
            IEnumerable<string> excludedDirs, string programFilesRoot, string programFilesX86Root)
        {
            if (IsPathWithin(path, programFilesRoot) || IsPathWithin(path, programFilesX86Root)) return true;
            return IsPathWithin(path, systemDrive) && !excludedDirs.Any(root => IsPathWithin(path, root));
        }

        private static bool IsPathWithin(string path, string root)
        {
            if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(root)) return false;
            string normalizedPath = path.TrimEnd('\\', '/');
            string normalizedRoot = root.TrimEnd('\\', '/');
            return normalizedPath.Equals(normalizedRoot, StringComparison.OrdinalIgnoreCase) ||
                normalizedPath.StartsWith(normalizedRoot + @"\", StringComparison.OrdinalIgnoreCase);
        }

        private static void PrintOracleSQLDeveloperConfigFiles()
        {
            Beaprint.MainPrint($"Searching for Oracle SQL Developer config files\n", "T1552.001");

            var userFolders = User.GetUsersFolders();

            foreach (var userFolder in userFolders)
            {
                try
                {
                    var path = $"{userFolder}\\AppData\\Roaming\\SQL Developer\\";
                    var pattern = "connections*.xml";

                    if (Directory.Exists(path))
                    {
                        var files = Directory.EnumerateFiles(path, pattern, SearchOption.TopDirectoryOnly);

                        foreach (var file in files)
                        {
                            if (File.Exists(file))
                            {
                                Beaprint.BadPrint($"     {file}");
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                }
            }
        }

        private static void PrintMachineAndUserCertificateFiles()
        {
            Beaprint.MainPrint($"Enumerating machine and user certificate files\n", "T1649,T1552.004");

            try
            {
                var certificateInfos = Certificates.GetCertificateInfos();

                foreach (var certificateInfo in certificateInfos)
                {

                    Beaprint.NoColorPrint($"  Issuer             : {certificateInfo.Issuer}\n" +
                                                $"  Subject            : {certificateInfo.Subject}\n" +
                                                $"  ValidDate          : {certificateInfo.ValidDate}\n" +
                                                $"  ExpiryDate         : {certificateInfo.ExpiryDate}\n" +
                                                $"  HasPrivateKey      : {certificateInfo.HasPrivateKey}\n" +
                                                $"  StoreLocation      : {certificateInfo.StoreLocation}\n" +
                                                $"  KeyExportable      : {certificateInfo.KeyExportable}\n" +
                                                $"  Thumbprint         : {certificateInfo.Thumbprint}\n");

                    if (!string.IsNullOrEmpty(certificateInfo.Template))
                    {
                        Beaprint.NoColorPrint($"  Template           : {certificateInfo.Template}");
                    }

                    if (certificateInfo.EnhancedKeyUsages?.Count > 0)
                    {
                        Beaprint.ColorPrint("  Enhanced Key Usages", Beaprint.LBLUE);

                        foreach (var keyUsages in certificateInfo.EnhancedKeyUsages)
                        {
                            var info = keyUsages == "Client Authentication" ? "     [*] Certificate is used for client authentication!" : string.Empty;

                            Beaprint.NoColorPrint($"       {keyUsages}{info}");
                        }
                    }
                    Beaprint.PrintLineSeparator();
                }
            }
            catch (Exception ex)
            {
            }
        }

        private static void PrintOutlookDownloads()
        {
            Beaprint.MainPrint("Enumerating Outlook download files\n", "T1114.001");

            try
            {
                var userDirs = User.GetUsersFolders();

                foreach (var userDir in userDirs)
                {
                    try
                    {
                        var userOutlookBasePath = $"{userDir}\\AppData\\Local\\Microsoft\\Windows\\INetCache\\Content.Outlook\\";

                        if (Directory.Exists(userOutlookBasePath))
                        {
                            var files = SearchHelper.GetFilesFast(userOutlookBasePath, "*");

                            foreach (var file in files)
                            {
                                Beaprint.BadPrint($"   {file.FullPath}");
                            }
                        }
                    }
                    catch (Exception e)
                    {
                    }
                }
            }
            catch (Exception ex)
            {
            }
        }

        private static void PrintOfficeMostRecentFiles()
        {
            int limit = 50;

            Beaprint.MainPrint($"Office Most Recent Files -- limit {limit}\n", "T1083");

            try
            {
                var infos = Office.GetOfficeRecentFileInfos(limit);

                Beaprint.ColorPrint($"  {"Last Access Date",-25}  {"User",-45}  {"Application",-20}  {"Document"}", Beaprint.LBLUE);

                foreach (var info in infos)
                {
                    Beaprint.NoColorPrint($"  {info.LastAccessDate.ToString("yyyy-MM-dd HH:mm"),-25}  {info.User,-45}  {info.Application,-20}  {info.Target}");
                }
            }
            catch (Exception ex)
            {
            }
        }

        private static void PrintOffice365EndpointsSyncedByOneDrive()
        {
            void PrintItem(KeyValuePair<string, string> mpSub)
            {
                string formattedDateString = string.Empty;

                if (mpSub.Key == "LastModifiedTime")
                {
                    DateTime.TryParse(mpSub.Value, out var parsedDate);
                    string formattedDate = parsedDate.ToString("ddd dd MMM yyyy HH:mm:ss");
                    formattedDateString = $"({formattedDate})";
                }

                Beaprint.NoColorPrint($"          {mpSub.Key,-40} {mpSub.Value,-50} {formattedDateString}");
            }

            Beaprint.MainPrint("Enumerating Office 365 endpoints synced by OneDrive.\n", "T1083");

            try
            {
                var infos = Office.GetCloudSyncProviderInfos();

                foreach (var info in infos)
                {
                    Beaprint.NoColorPrint($"    SID: {info.Sid}");

                    var odspInfo = info.OneDriveSyncProviderInfo;

                    foreach (var item in odspInfo.OneDriveList)
                    {
                        if (item.Value.Count > 0)
                        {

                            string accName = item.Key;
                            Beaprint.NoColorPrint($"      Name:  {accName}");

                            foreach (var subItem in item.Value)
                            {
                                Beaprint.NoColorPrint($"        {subItem.Key,-40}   {subItem.Value}");
                            }

                            // mount points
                            foreach (string mp in odspInfo.AccountToMountpointDict[accName])
                            {
                                Beaprint.NoColorPrint("");

                                if (odspInfo.MpList.ContainsKey(mp))
                                {
                                    foreach (var mpSub in odspInfo.MpList[mp])
                                    {
                                        PrintItem(mpSub);
                                    }
                                }
                            }
                        }
                    }

                    // iterate Orphaned accounts
                    var allScopeIds = new List<string>(odspInfo.MpList.Keys);
                    var orphanedScopeIds = new HashSet<string>();

                    foreach (var scopeId in allScopeIds.Where(scopeId => !odspInfo.UsedScopeIDs.Contains(scopeId)))
                    {
                        orphanedScopeIds.Add(scopeId);
                    }

                    if (orphanedScopeIds.Count > 0)
                    {
                        Beaprint.ColorPrint("\n    Orphaned items", Beaprint.LBLUE);

                        foreach (string scopeId in orphanedScopeIds)
                        {
                            foreach (var mpSub in odspInfo.MpList[scopeId])
                            {
                                PrintItem(mpSub);
                            }
                            Beaprint.NoColorPrint("");
                        }
                    }

                    Beaprint.PrintLineSeparator();
                }
            }
            catch (Exception ex)
            {
            }
        }

        private static void PrintLOLBAS()
        {
            try
            {
                Beaprint.MainPrint("Looking for LOL Binaries and Scripts (can be slow)", "T1218");
                Beaprint.LinkPrint("https://lolbas-project.github.io/");

                if (!Checks.IsLolbas)
                {
                    Beaprint.ColorPrint("   [!] Check skipped, if you want to run it, please specify '-lolbas' argument", Beaprint.YELLOW);

                    return;
                }

                var systemDrive = $"{Environment.GetEnvironmentVariable("SystemDrive")}\\";

                string rootUsersSearchPath = $"{systemDrive}\\users";
                string documentsAndSettings = $"{systemDrive}\\documents and settings";

                var excludedDirs = new HashSet<string>()
                {
                    @"c:\esupport",
                    @"c:\perflogs",
                    @"c:\programdata",
                    @"c:\program files (x86)",
                    @"c:\program files",
                    //@"c:\windows",
                    //@"c:\windows.old",
                    rootUsersSearchPath,
                    documentsAndSettings
                };

                var files = SearchHelper.GetFilesFast(systemDrive, "*", excludedDirs);

                files.AddRange(SearchHelper.RootDirUsers);
                files.AddRange(SearchHelper.DocumentsAndSettings);
                files.AddRange(SearchHelper.ProgramFiles);
                files.AddRange(SearchHelper.ProgramFilesX86);

                foreach (var file in files)
                {
                    if (LOLBAS.FileWithExtension.Contains(file.Filename.ToLower()))
                    {
                        Beaprint.BadPrint($"    {file.FullPath}");
                    }
                }
            }
            catch (Exception ex)
            {
            }
        }
    }
}
