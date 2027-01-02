using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using winPEAS.Helpers;
using winPEAS.Info.ProcessInfo;

namespace winPEAS.Checks
{
    internal class ProcessInfo : ISystemCheck
    {
        public string[] MitreAttackIds { get; } = new[] { "T1057", "T1134.001", "T1548.002", "T1218.003" };

        public void PrintInfo(bool isDebug)
        {
            Beaprint.GreatPrint("Processes Information", "T1057,T1134.001,T1548.002,T1218.003");

            new List<Action>
            {
                PrintInterestingProcesses,
                PrintProcessTokenExposure,
                PrintVulnLeakedHandlers,
            }.ForEach(action => CheckRunner.Run(action, isDebug));
        }

        void PrintInterestingProcesses()
        {
            try
            {
                List<Dictionary<string, string>> processesInfo = ProcessesInfo.GetProcInfo();
                PrintCmstpReview(processesInfo);
                Beaprint.MainPrint("Interesting Processes -non Microsoft-", "T1057");
                Beaprint.LinkPrint("https://book.hacktricks.wiki/en/windows-hardening/windows-local-privilege-escalation/index.html#running-processes", "Check if any interesting processes for memory dump or if you could overwrite some binary running");

                foreach (Dictionary<string, string> procInfo in processesInfo)
                {
                    Dictionary<string, string> colorsP = new Dictionary<string, string>()
                        {
                            { " " + Checks.CurrentUserName, Beaprint.ansi_current_user },
                            { "Permissions:.*", Beaprint.ansi_color_bad },
                            { "Possible DLL Hijacking.*", Beaprint.ansi_color_bad },
                        };

                    // we need to find first occurrence of the procinfo name
                    string processNameSanitized = procInfo["Name"].Trim().ToLower();

                    if (DefensiveProcesses.AVVendorsByProcess.ContainsKey(processNameSanitized))
                    {
                        if (DefensiveProcesses.AVVendorsByProcess[processNameSanitized].Count > 0)
                        {
                            procInfo["Product"] = string.Join(", ", DefensiveProcesses.AVVendorsByProcess[processNameSanitized]);
                        }
                        colorsP[procInfo["Product"]] = Beaprint.ansi_color_good;
                    }
                    else if (InterestingProcesses.Definitions.ContainsKey(procInfo["Name"]))
                    {
                        if (!string.IsNullOrEmpty(InterestingProcesses.Definitions[procInfo["Name"]]))
                        {
                            procInfo["Product"] = InterestingProcesses.Definitions[procInfo["Name"]];
                        }
                        colorsP[procInfo["Product"]] = Beaprint.ansi_color_bad;
                    }

                    List<string> fileRights = PermissionsHelper.GetPermissionsFile(procInfo["ExecutablePath"], Checks.CurrentUserSiDs);
                    List<string> dirRights = new List<string>();
                    if (procInfo["ExecutablePath"] != null && procInfo["ExecutablePath"] != "")
                        dirRights = PermissionsHelper.GetPermissionsFolder(Path.GetDirectoryName(procInfo["ExecutablePath"]), Checks.CurrentUserSiDs);

                    colorsP[procInfo["ExecutablePath"].Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)").Replace("]", "\\]").Replace("[", "\\[").Replace("?", "\\?").Replace("+", "\\+") + "[^\"^']"] = (fileRights.Count > 0 || dirRights.Count > 0) ? Beaprint.ansi_color_bad : Beaprint.ansi_color_good;

                    string formString = "    {0}({1})[{2}]";
                    if (procInfo["Product"] != null && procInfo["Product"].Length > 1)
                        formString += ": {3}";
                    if (procInfo["Owner"].Length > 1)
                        formString += " -- POwn: {4}";
                    if (procInfo["isDotNet"].Length > 1)
                        formString += " -- {5}";
                    if (fileRights.Count > 0)
                        formString += "\n    Permissions: {6}";
                    if (dirRights.Count > 0)
                        formString += "\n    Possible DLL Hijacking folder: {7} ({8})";
                    if (procInfo["CommandLine"].Length > 1)
                        formString += "\n    " + Beaprint.ansi_color_gray + "Command Line: {9}";


                    Beaprint.AnsiPrint(string.Format(formString, procInfo["Name"], procInfo["ProcessID"], procInfo["ExecutablePath"], procInfo["Product"], procInfo["Owner"], procInfo["isDotNet"], string.Join(", ", fileRights), dirRights.Count > 0 ? Path.GetDirectoryName(procInfo["ExecutablePath"]) : "", string.Join(", ", dirRights), procInfo["CommandLine"]), colorsP);
                    Beaprint.PrintLineSeparator();
                }

                var moduleDirectoryReview = ProcessModuleDirectoryReview.FindLeads(
                    processesInfo, Checks.CurrentUserName,
                    path => PermissionsHelper.GetPermissionsFolder(path, Checks.CurrentUserSiDs,
                        PermissionType.WRITEABLE_OR_EQUIVALENT));
                foreach (var lead in moduleDirectoryReview.Leads)
                    Beaprint.BadPrint("    Writable module-directory review lead: " + lead.ProcessName +
                        " (owner " + lead.Owner + ") -> " + lead.Directory + " (" + lead.Permissions +
                        "; confirm effective ACL, process privilege, and an actual DLL load from this path)");
                if (moduleDirectoryReview.Truncated)
                    Beaprint.GrayPrint("    Module-directory review truncated at its process, path, or finding limit; additional paths are unknown.");
            }
            catch (Exception ex)
            {
                Beaprint.GrayPrint(ex.Message);
            }
        }

        void PrintCmstpReview(List<Dictionary<string, string>> processes)
        {
            try
            {
                Beaprint.MainPrint("CMSTP execution review", "T1548.002,T1218.003");
                Beaprint.LinkPrint("https://www.bitdefender.com/en-us/blog/labs/fake-xeno-roblox-discord-executor",
                    "Java-to-CMSTP elevation attempt (exact mechanism not published)");
                string[] roots = {
                    Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonDocuments),
                    Path.GetTempPath()
                };
                CmstpProcessReview report = CmstpProcessReview.Inspect(processes, roots);
                foreach (CmstpProcessObservation observation in report.Observations)
                {
                    string heading = "    cmstp(" + observation.ProcessId + "): " + observation.Path;
                    if (observation.Reasons.Count > 0)
                        Beaprint.BadPrint(heading + " - potential CMSTP abuse; review required");
                    else
                        Beaprint.NoColorPrint(heading + " - observed, not a vulnerability verdict");
                    string command = observation.CommandLine.Length > 16384
                        ? observation.CommandLine.Substring(0, 16384) + " [truncated]" : observation.CommandLine;
                    Beaprint.NoColorPrint("      Command line: " + command);
                    Beaprint.NoColorPrint("      Parent: " + observation.Parent);
                    if (!string.IsNullOrEmpty(observation.ArgumentStatus))
                        Beaprint.GrayPrint("      " + observation.ArgumentStatus);
                    foreach (string reason in observation.Reasons)
                        Beaprint.GrayPrint("      Review: " + reason);
                    Beaprint.GrayPrint("      " + observation.Signature);
                }
                if (report.Observations.Count > 0)
                {
                    Beaprint.GrayPrint("    Current winPEAS token (not the CMSTP token): " +
                        winPEAS.Info.UserInfo.Token.CurrentProcessToken.Read().Summary);
                    Beaprint.InfoPrint("    Review leads only: benign installers can use CMSTP. A filtered administrator token and UAC policy affect elevation; neither these observations nor a valid signature prove a bypass.");
                }
                else
                    Beaprint.GrayPrint("    No CMSTP process observed in the available snapshot (not a clean bill of health).");
                Beaprint.GrayPrint("    Live snapshot only: inaccessible/exited processes and parents may be missing; no event-log, INF-content, child-integrity or exploit validation is performed.");
                if (report.Truncated)
                    Beaprint.GrayPrint("    CMSTP review truncated at the 4096-process or 8-observation limit; remaining activity is unknown.");
            }
            catch (Exception ex)
            {
                Beaprint.PrintException("CMSTP review unavailable: " + ex.Message);
            }
        }

        void PrintProcessTokenExposure()
        {
            try
            {
                Beaprint.MainPrint("Privileged and service process token exposure", "T1134.001");
                Beaprint.LinkPrint("https://book.hacktricks.wiki/en/windows-hardening/windows-local-privilege-escalation/index.html#token-manipulation", "Review token impersonation and duplication prerequisites");
                Beaprint.InfoPrint("Read-only access probes only: granted token rights are conditional leads, not proof that impersonation or CreateProcessAsUser will succeed.");

                ProcessTokenExposureReport report = ProcessTokenExposure.Inspect();
                int displayed = 0;
                int omitted = 0;
                const int maxDisplayed = 128;
                foreach (ProcessTokenExposureInfo process in report.Processes)
                {
                    if (!process.ShouldDisplay) continue;
                    if (displayed >= maxDisplayed)
                    {
                        ++omitted;
                        continue;
                    }
                    ++displayed;

                    string services = process.Services.Count == 0 ? "none" : string.Join(", ",
                        process.Services.Take(8).Select(service => service.Name + " [" + service.Account + "]")) +
                        (process.Services.Count > 8 ? ", ..." : "");
                    string heading = string.Format("    {0}({1}) - {2}", process.ProcessName,
                        process.ProcessId, process.AccountKind);
                    if (process.IsConditionalTokenAbuseCandidate)
                        Beaprint.BadPrint(heading + " - conditional token-duplication candidate");
                    else
                        Beaprint.NoColorPrint(heading);
                    Beaprint.NoColorPrint("      Path: " + process.ExecutablePath);
                    Beaprint.NoColorPrint("      Services: " + services);
                    Beaprint.NoColorPrint("      Token: " + process.TokenUser + " [" + process.TokenSid +
                        "]; logon session: " + process.LogonSession + "; integrity: " + process.Integrity);
                    Beaprint.GrayPrint("      Open access: " + process.AccessSummary);
                    if (process.IsConditionalTokenAbuseCandidate)
                        Beaprint.GrayPrint("      A different higher-value token was openable with TOKEN_DUPLICATE. Token type, enabled privileges, process protection and the intended impersonation/process-creation path still require validation.");
                    Beaprint.PrintLineSeparator();
                }

                int candidates = report.Processes.Count(process => process.IsConditionalTokenAbuseCandidate);
                int queryable = report.Processes.Count(process => process.TokenQueryAccess);
                Beaprint.GrayPrint(string.Format(
                    "    Inspected {0} processes: {1} queryable tokens, {2} conditional duplication candidate(s), {3} process-query denials, {4} token-query denials.",
                    report.Enumerated, queryable, candidates, report.ProcessQueryDenied, report.TokenQueryDenied));
                if (displayed == 0)
                    Beaprint.GrayPrint("    No queryable privileged or service process tokens were observed.");
                if (omitted > 0)
                    Beaprint.GrayPrint("    " + omitted + " additional privileged/service token record(s) omitted from output.");
                if (report.ServiceInventoryUnavailable)
                    Beaprint.GrayPrint("    Running-service associations were unavailable; account classification and output may be incomplete.");
                if (report.ProcessLimitReached || report.TimeLimitReached)
                    Beaprint.GrayPrint("    Process-token inspection was partial (1024-process cap; 2.5-second inspection budget); remaining processes are unknown.");
            }
            catch (Exception ex)
            {
                Beaprint.PrintException(ex.Message);
            }
        }

        void PrintVulnLeakedHandlers()
        {
            try
            {
                Beaprint.MainPrint("Vulnerable Leaked Handlers", "T1134.001");
                Beaprint.LinkPrint("https://book.hacktricks.wiki/en/windows-hardening/windows-local-privilege-escalation/index.html#leaked-handlers");

                List<Dictionary<string, string>> vulnHandlers = new List<Dictionary<string, string>>(); 

                Beaprint.InfoPrint("Getting Leaked Handlers, it might take some time...");
                using (var progress = new ProgressBar())
                {
                    vulnHandlers = ProcessesInfo.GetVulnHandlers(progress);
                }
                Dictionary<string, string> colors = new Dictionary<string, string>();
                colors[Checks.CurrentUserName] = Beaprint.ansi_color_bad;
                colors[HandlesHelper.elevatedProcess] = Beaprint.ansi_color_bad;

                foreach (Dictionary<string, string> handler in vulnHandlers)
                {
                    colors[handler["Reason"]] = Beaprint.ansi_color_bad;
                }
                Beaprint.DictPrint(vulnHandlers, colors, true);
            }
            catch (Exception ex)
            {
                Beaprint.PrintException(ex.Message);
            }
        }
    }
}
