using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace CleanerWindows
{
    public static class ResidualScanner
    {
        private static readonly HashSet<string> BlacklistedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "windows",
            "microsoft",
            "system",
            "program files",
            "appdata",
            "local",
            "roaming",
            "common files",
            "temp"
        };

        private static readonly string[] BasicRegSearchRoots = new string[]
        {
            @"HKCU:\Software",
            @"HKLM:\Software",
            @"HKLM:\Software\WOW6432Node"
        };

        private static readonly string[] UninstallRoots = new string[]
        {
            @"HKLM:\Software\Microsoft\Windows\CurrentVersion\Uninstall",
            @"HKLM:\Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall",
            @"HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall"
        };

        private static readonly string[] MsiRoots = new string[]
        {
            @"HKLM:\Software\Classes\Installer\Products",
            @"HKLM:\Software\Classes\Installer\Features",
            @"HKLM:\Software\Microsoft\Windows\CurrentVersion\Installer\UserData\S-1-5-18\Products"
        };

        private static readonly string[] DeepSubkeyRoots = new string[]
        {
            @"HKCU:\Software",
            @"HKLM:\Software",
            @"HKLM:\Software\WOW6432Node",
            @"HKLM:\Software\Microsoft\Windows\CurrentVersion\App Paths",
            @"HKCU:\Software\Microsoft\Windows\CurrentVersion\App Paths",
            @"HKLM:\Software\Classes\Applications",
            @"HKCU:\Software\Classes\Applications",
            @"HKLM:\SYSTEM\CurrentControlSet\Services\EventLog\Application",
            @"HKLM:\SYSTEM\CurrentControlSet\Services\EventLog\System"
        };

        private static readonly string[] ValueRoots = new string[]
        {
            @"HKLM:\Software\Microsoft\Windows\CurrentVersion\Run",
            @"HKLM:\Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run",
            @"HKCU:\Software\Microsoft\Windows\CurrentVersion\Run",
            @"HKLM:\Software\Microsoft\Windows\CurrentVersion\RunOnce",
            @"HKCU:\Software\Microsoft\Windows\CurrentVersion\RunOnce",
            @"HKLM:\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run",
            @"HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run",
            @"HKLM:\Software\Microsoft\Windows\CurrentVersion\SharedDLLs",
            @"HKCU:\Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Compatibility Assistant\Store",
            @"HKCU:\Software\Classes\Local Settings\Software\Microsoft\Windows\Shell\MuiCache",
            @"HKLM:\SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy\FirewallRules"
        };

        private static readonly Regex GuidRegex = new Regex(
            @"(\{[0-9A-Fa-f]{8}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{12}\})",
            RegexOptions.Compiled
        );

        public static List<string> GetVendorServices(VendorKind vendor)
        {
            List<string> results = new List<string>();
            string pattern = GetServicePattern(vendor);
            if (string.IsNullOrEmpty(pattern))
            {
                return results;
            }

            HashSet<string> classFilters = SafetyGuards.GetClassFilterNames();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            try
            {
                using (RegistryKey svcRoot = AppScanner.OpenRegistryKey(@"HKLM:\SYSTEM\CurrentControlSet\Services"))
                {
                    if (svcRoot == null)
                    {
                        return results;
                    }

                    string[] subNames = svcRoot.GetSubKeyNames();
                    foreach (string svcName in subNames)
                    {
                        if (!Regex.IsMatch(svcName, pattern, RegexOptions.IgnoreCase))
                        {
                            continue;
                        }

                        // Never remove a driver still referenced by device class UpperFilters/LowerFilters.
                        if (classFilters.Contains(svcName))
                        {
                            continue;
                        }

                        // Keep Network Agent service isolated from Kaspersky Endpoint Security cleanup.
                        if (vendor == VendorKind.Kaspersky &&
                            string.Equals(svcName, "klnagent", StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        if (ShouldSkipKasperskyKernelDriver(svcRoot, vendor, svcName))
                        {
                            continue;
                        }

                        if (seen.Add(svcName))
                        {
                            results.Add(svcName);
                        }
                    }
                }
            }
            catch
            {
                // Return collected services safely if Services key is inaccessible.
            }

            return results;
        }

        public static ResidualReport FindResiduals(AppEntry app)
        {
            ResidualReport report = new ResidualReport();
            if (app == null)
            {
                return report;
            }

            string appName = app.DisplayName ?? string.Empty;
            string publisher = app.Publisher ?? string.Empty;
            string installLoc = app.InstallLocation ?? string.Empty;
            VendorKind vendor = app.Vendor != VendorKind.None
                ? app.Vendor
                : AppScanner.GetAppVendorKind(appName, publisher);

            List<string> nameKeywords = BuildNameKeywords(appName);

            ScanFolders(report.Folders, installLoc, publisher, vendor, nameKeywords);

            if (vendor != VendorKind.None)
            {
                foreach (string svc in GetVendorServices(vendor))
                {
                    report.Services.Add(svc);
                }
            }

            ScanShortcuts(report.Shortcuts, nameKeywords);

            HashSet<string> seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            ScanBasicRegistryLeftovers(report.RegistryKeys, seenKeys, publisher, vendor, nameKeywords);
            ScanDeepRegistryResiduals(app, vendor, nameKeywords, report.RegistryKeys, seenKeys, report.RegistryValues);

            return report;
        }

        private static string GetServicePattern(VendorKind vendor)
        {
            switch (vendor)
            {
                case VendorKind.Fortinet:
                    return @"^(FA_Scheduler|FCT_SecSvr|Forti|ftvnic|fortisniff)";
                case VendorKind.KasperskyAgent:
                    return @"^klnagent$";
                case VendorKind.Kaspersky:
                    return @"^(AVP|avpsus|ksnproxy|kl)";
                default:
                    return null;
            }
        }

        private static bool ShouldSkipKasperskyKernelDriver(RegistryKey svcRoot, VendorKind vendor, string svcName)
        {
            if (vendor != VendorKind.Kaspersky ||
                !Regex.IsMatch(svcName, @"^kl", RegexOptions.IgnoreCase))
            {
                return false;
            }

            try
            {
                using (RegistryKey props = svcRoot.OpenSubKey(svcName, false))
                {
                    if (props == null)
                    {
                        return true;
                    }

                    string img = AppScanner.GetRegistryString(props, "ImagePath");
                    if (!Regex.IsMatch(img, @"Kaspersky|KES|KLIF|klbackup|klflt|klhk|klim6|klpd|klpnp|klupd|kltap|klkbd|klmou|kldisk", RegexOptions.IgnoreCase))
                    {
                        return true;
                    }

                    long svcType = AppScanner.GetRegistryInt64(props, "Type");
                    if (svcType == 1 || svcType == 2)
                    {
                        string winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
                        string resolved = Regex.Replace(img, @"^""([^""]+)"".*$", "$1");
                        resolved = Regex.Replace(resolved, @"^\\SystemRoot\\", winDir + "\\", RegexOptions.IgnoreCase);
                        resolved = Regex.Replace(resolved, @"^system32\\", winDir + "\\System32\\", RegexOptions.IgnoreCase).Trim();
                        if (!string.IsNullOrEmpty(resolved) && SafeFileExists(resolved))
                        {
                            return true;
                        }
                    }
                }
            }
            catch
            {
                return true;
            }

            return false;
        }

        private static List<string> BuildNameKeywords(string appName)
        {
            string cleanName = Regex.Replace(appName, @"\(.*\)|\[.*\]|v?\d+(\.\d+)+", string.Empty).Trim();
            string[] candidates = new string[] { cleanName, appName };
            List<string> keywords = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (string candidate in candidates)
            {
                if (string.IsNullOrEmpty(candidate) || candidate.Length < 3)
                {
                    continue;
                }
                if (BlacklistedNames.Contains(candidate))
                {
                    continue;
                }
                if (seen.Add(candidate))
                {
                    keywords.Add(candidate);
                }
            }

            return keywords;
        }

        private static void ScanFolders(
            List<string> foundFolders,
            string installLoc,
            string publisher,
            VendorKind vendor,
            List<string> nameKeywords)
        {
            HashSet<string> seenFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<string> targetDirs = GetExistingTargetDirs();

            if (!string.IsNullOrWhiteSpace(installLoc))
            {
                AddUniqueFolder(foundFolders, seenFolders, installLoc);
            }

            foreach (string baseDir in targetDirs)
            {
                foreach (string kw in nameKeywords)
                {
                    AddUniqueFolder(foundFolders, seenFolders, AppScanner.SafeCombine(baseDir, kw));
                    if (!string.IsNullOrEmpty(publisher) && publisher.Length >= 3)
                    {
                        string pubDir = AppScanner.SafeCombine(baseDir, publisher);
                        AddUniqueFolder(foundFolders, seenFolders, AppScanner.SafeCombine(pubDir, kw));
                    }
                }
            }

            ScanVendorFolders(foundFolders, seenFolders, targetDirs, vendor);
        }

        private static List<string> GetExistingTargetDirs()
        {
            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string[] rawDirs = new string[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                AppScanner.GetProgramFiles64(),
                AppScanner.GetProgramFilesX86(),
                AppScanner.SafeCombine(userProfile, ".config"),
                userProfile
            };

            List<string> result = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string dir in rawDirs)
            {
                if (string.IsNullOrEmpty(dir))
                {
                    continue;
                }
                try
                {
                    if (Directory.Exists(dir) && seen.Add(dir))
                    {
                        result.Add(dir);
                    }
                }
                catch
                {
                    // Skip inaccessible directories.
                }
            }
            return result;
        }

        private static void ScanVendorFolders(
            List<string> foundFolders,
            HashSet<string> seenFolders,
            List<string> targetDirs,
            VendorKind vendor)
        {
            if (vendor == VendorKind.Fortinet)
            {
                foreach (string baseDir in targetDirs)
                {
                    AddUniqueFolder(foundFolders, seenFolders, AppScanner.SafeCombine(baseDir, "Fortinet"));
                    AddUniqueFolder(foundFolders, seenFolders, AppScanner.SafeCombine(baseDir, "FortiClient"));
                }
            }
            else if (vendor == VendorKind.KasperskyAgent)
            {
                foreach (string baseDir in targetDirs)
                {
                    string klRoot = AppScanner.SafeCombine(baseDir, "Kaspersky Lab");
                    AddUniqueFolder(foundFolders, seenFolders, AppScanner.SafeCombine(klRoot, "NetworkAgent"));
                }
            }
            else if (vendor == VendorKind.Kaspersky)
            {
                foreach (string baseDir in targetDirs)
                {
                    string klRoot = AppScanner.SafeCombine(baseDir, "Kaspersky Lab");
                    AddKasperskyNonAgentFolders(foundFolders, seenFolders, klRoot);
                    AddUniqueFolder(foundFolders, seenFolders, AppScanner.SafeCombine(baseDir, "Kaspersky Lab Setup Files"));
                }
            }
        }

        private static void AddKasperskyNonAgentFolders(
            List<string> foundFolders,
            HashSet<string> seenFolders,
            string klRoot)
        {
            if (string.IsNullOrEmpty(klRoot))
            {
                return;
            }
            try
            {
                if (!Directory.Exists(klRoot))
                {
                    return;
                }

                string[] subDirs = Directory.GetDirectories(klRoot);
                bool hasAgent = false;
                foreach (string sd in subDirs)
                {
                    if (string.Equals(Path.GetFileName(sd), "NetworkAgent", StringComparison.OrdinalIgnoreCase))
                    {
                        hasAgent = true;
                        break;
                    }
                }

                if (!hasAgent)
                {
                    AddUniqueFolder(foundFolders, seenFolders, klRoot);
                }
                else
                {
                    foreach (string sd in subDirs)
                    {
                        if (!string.Equals(Path.GetFileName(sd), "NetworkAgent", StringComparison.OrdinalIgnoreCase))
                        {
                            AddUniqueFolder(foundFolders, seenFolders, sd);
                        }
                    }
                }
            }
            catch
            {
                // Skip inaccessible Kaspersky Lab directories.
            }
        }

        private static void AddUniqueFolder(List<string> foundFolders, HashSet<string> seenFolders, string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }

            if (!SafetyGuards.IsSafeFolderPath(path))
            {
                return;
            }

            try
            {
                string canonical = Path.GetFullPath(path.Trim().Replace('/', '\\')).TrimEnd('\\');
                if (Directory.Exists(canonical) && seenFolders.Add(canonical))
                {
                    foundFolders.Add(canonical);
                }
            }
            catch
            {
                // Ignore invalid or inaccessible paths.
            }
        }

        private static void ScanShortcuts(List<string> foundShortcuts, List<string> nameKeywords)
        {
            if (nameKeywords.Count == 0)
            {
                return;
            }

            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            string[] rawShortcutDirs = new string[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory),
                AppScanner.SafeCombine(appData, @"Microsoft\Windows\Start Menu\Programs"),
                AppScanner.SafeCombine(programData, @"Microsoft\Windows\Start Menu\Programs")
            };

            HashSet<string> seenDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> seenShortcuts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (string sDir in rawShortcutDirs)
            {
                if (string.IsNullOrEmpty(sDir) || !seenDirs.Add(sDir))
                {
                    continue;
                }
                WalkShortcutsDirectory(sDir, nameKeywords, foundShortcuts, seenShortcuts);
            }
        }

        private static void WalkShortcutsDirectory(
            string dir,
            List<string> nameKeywords,
            List<string> foundShortcuts,
            HashSet<string> seenShortcuts)
        {
            try
            {
                if (!Directory.Exists(dir))
                {
                    return;
                }

                foreach (string file in Directory.GetFiles(dir, "*.lnk"))
                {
                    string fileName = Path.GetFileName(file);
                    foreach (string kw in nameKeywords)
                    {
                        if (fileName.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            if (seenShortcuts.Add(file))
                            {
                                foundShortcuts.Add(file);
                            }
                            break;
                        }
                    }
                }

                foreach (string subDir in Directory.GetDirectories(dir))
                {
                    WalkShortcutsDirectory(subDir, nameKeywords, foundShortcuts, seenShortcuts);
                }
            }
            catch
            {
                // Skip inaccessible shortcut folders safely.
            }
        }

        private static void ScanBasicRegistryLeftovers(
            List<string> foundRegKeys,
            HashSet<string> seenKeys,
            string publisher,
            VendorKind vendor,
            List<string> nameKeywords)
        {
            bool agentServiceExists = AppScanner.RegistryKeyExists(@"HKLM:\SYSTEM\CurrentControlSet\Services\klnagent");

            foreach (string rRoot in BasicRegSearchRoots)
            {
                if (!AppScanner.RegistryKeyExists(rRoot))
                {
                    continue;
                }

                foreach (string kw in nameKeywords)
                {
                    AddSafeRegKey(rRoot + "\\" + kw, foundRegKeys, seenKeys);
                    if (!string.IsNullOrEmpty(publisher) && publisher.Length >= 3)
                    {
                        AddSafeRegKey(rRoot + "\\" + publisher + "\\" + kw, foundRegKeys, seenKeys);
                    }
                }

                if (vendor == VendorKind.Fortinet)
                {
                    AddSafeRegKey(rRoot + @"\Fortinet", foundRegKeys, seenKeys);
                    AddSafeRegKey(rRoot + @"\FortiClient", foundRegKeys, seenKeys);
                }
                else if (vendor == VendorKind.KasperskyAgent)
                {
                    AddSafeRegKey(rRoot + @"\KasperskyLab\Components\34\1103", foundRegKeys, seenKeys);
                }
                else if (vendor == VendorKind.Kaspersky)
                {
                    AddKasperskyRegKeys(rRoot + @"\KasperskyLab", agentServiceExists, foundRegKeys, seenKeys);
                }
            }
        }

        private static void AddKasperskyRegKeys(
            string klRegPath,
            bool agentServiceExists,
            List<string> foundRegKeys,
            HashSet<string> seenKeys)
        {
            if (!agentServiceExists)
            {
                AddSafeRegKey(klRegPath, foundRegKeys, seenKeys);
                return;
            }

            try
            {
                using (RegistryKey klKey = AppScanner.OpenRegistryKey(klRegPath))
                {
                    if (klKey == null)
                    {
                        return;
                    }
                    foreach (string subName in klKey.GetSubKeyNames())
                    {
                        if (!string.Equals(subName, "Components", StringComparison.OrdinalIgnoreCase))
                        {
                            AddSafeRegKey(klRegPath + "\\" + subName, foundRegKeys, seenKeys);
                        }
                    }
                }
            }
            catch
            {
                // Skip inaccessible KasperskyLab registry subkeys.
            }
        }

        private static void ScanDeepRegistryResiduals(
            AppEntry app,
            VendorKind vendor,
            List<string> nameKeywords,
            List<string> foundRegKeys,
            HashSet<string> seenKeys,
            List<RegistryValueItem> foundValues)
        {
            string matchRegex = BuildMatchRegex(vendor, nameKeywords);
            HashSet<string> packedGuids = CollectInitialPackedGuids(app);

            ScanUninstallResiduals(app, vendor, packedGuids, foundRegKeys, seenKeys);
            ScanMsiResiduals(packedGuids, matchRegex, foundRegKeys, seenKeys);

            if (!string.IsNullOrEmpty(matchRegex))
            {
                ScanSubkeyRoots(vendor, matchRegex, foundRegKeys, seenKeys);
            }

            string valueMatchRegex = BuildValueMatchRegex(matchRegex, app.InstallLocation);
            if (!string.IsNullOrEmpty(valueMatchRegex))
            {
                ScanRegistryValueRoots(valueMatchRegex, foundValues);
            }
        }

        private static string BuildMatchRegex(VendorKind vendor, List<string> nameKeywords)
        {
            switch (vendor)
            {
                case VendorKind.Fortinet:
                    return @"FortiClient|Fortinet|FA_Scheduler|FCT_SecSvr";
                case VendorKind.KasperskyAgent:
                    return @"Network\s*Agent|klnagent";
                case VendorKind.Kaspersky:
                    return @"Kaspersky\s*Endpoint|KasperskyLab|avp\.exe|avpsus|ksnproxy|\bKES\b";
                default:
                    List<string> escaped = new List<string>();
                    foreach (string kw in nameKeywords)
                    {
                        if (kw.Length >= 5)
                        {
                            escaped.Add(Regex.Escape(kw));
                        }
                    }
                    return escaped.Count > 0 ? string.Join("|", escaped.ToArray()) : null;
            }
        }

        private static string BuildValueMatchRegex(string matchRegex, string installLoc)
        {
            string locClean = !string.IsNullOrWhiteSpace(installLoc)
                ? installLoc.Trim().TrimEnd('\\', '/')
                : string.Empty;
            string locRegex = locClean.Length >= 6 ? Regex.Escape(locClean) : null;

            if (!string.IsNullOrEmpty(matchRegex) && !string.IsNullOrEmpty(locRegex))
            {
                return matchRegex + "|" + locRegex;
            }
            return !string.IsNullOrEmpty(matchRegex) ? matchRegex : locRegex;
        }

        private static HashSet<string> CollectInitialPackedGuids(AppEntry app)
        {
            HashSet<string> packedGuids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string[] sources = new string[]
            {
                app.UninstallString,
                app.QuietUninstallString,
                app.RegistryPath
            };

            foreach (string src in sources)
            {
                AddPackedGuidFromText(src, packedGuids);
            }
            return packedGuids;
        }

        private static void AddPackedGuidFromText(string text, HashSet<string> packedGuids)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }
            Match match = GuidRegex.Match(text);
            if (match.Success)
            {
                string packed = SafetyGuards.ConvertGuidToPacked(match.Groups[1].Value);
                if (!string.IsNullOrEmpty(packed))
                {
                    packedGuids.Add(packed);
                }
            }
        }

        private static void ScanUninstallResiduals(
            AppEntry app,
            VendorKind vendor,
            HashSet<string> packedGuids,
            List<string> foundRegKeys,
            HashSet<string> seenKeys)
        {
            foreach (string uRoot in UninstallRoots)
            {
                try
                {
                    using (RegistryKey rootKey = AppScanner.OpenRegistryKey(uRoot))
                    {
                        if (rootKey == null)
                        {
                            continue;
                        }

                        foreach (string subName in rootKey.GetSubKeyNames())
                        {
                            try
                            {
                                using (RegistryKey subKey = rootKey.OpenSubKey(subName, false))
                                {
                                    if (subKey == null)
                                    {
                                        continue;
                                    }

                                    string dName = AppScanner.NormalizeAppText(AppScanner.GetRegistryString(subKey, "DisplayName"));
                                    if (IsUninstallResidualMatch(app, vendor, subName, dName))
                                    {
                                        AddSafeRegKey(uRoot + "\\" + subName, foundRegKeys, seenKeys);
                                        AddPackedGuidFromText(subName, packedGuids);
                                    }
                                }
                            }
                            catch
                            {
                                // Skip inaccessible uninstall entries.
                            }
                        }
                    }
                }
                catch
                {
                    // Skip inaccessible uninstall roots.
                }
            }
        }

        private static bool IsUninstallResidualMatch(AppEntry app, VendorKind vendor, string subName, string dName)
        {
            if (!string.IsNullOrEmpty(app.DisplayName) && !app.IsOrphan &&
                string.Equals(dName, app.DisplayName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            if (vendor == VendorKind.Fortinet &&
                (Regex.IsMatch(dName, @"FortiClient|Fortinet", RegexOptions.IgnoreCase) ||
                 Regex.IsMatch(subName, @"Forti", RegexOptions.IgnoreCase)))
            {
                return true;
            }
            if (vendor == VendorKind.KasperskyAgent &&
                (Regex.IsMatch(dName, @"Network\s*Agent", RegexOptions.IgnoreCase) ||
                 Regex.IsMatch(subName, @"BCF4CF24-88AB-45E1-A6E6-40C8278A70C5", RegexOptions.IgnoreCase)))
            {
                return true;
            }
            if (vendor == VendorKind.Kaspersky &&
                (Regex.IsMatch(dName, @"Kaspersky.*Endpoint", RegexOptions.IgnoreCase) ||
                 Regex.IsMatch(subName, @"C3CCF7FB-0F9D-453C-B061-6A388FEAF6A|00000001-0F9D-453C-B061-6A388FEAF6A5", RegexOptions.IgnoreCase)))
            {
                return true;
            }
            return false;
        }

        private static void ScanMsiResiduals(
            HashSet<string> packedGuids,
            string matchRegex,
            List<string> foundRegKeys,
            HashSet<string> seenKeys)
        {
            foreach (string mRoot in MsiRoots)
            {
                try
                {
                    using (RegistryKey rootKey = AppScanner.OpenRegistryKey(mRoot))
                    {
                        if (rootKey == null)
                        {
                            continue;
                        }

                        foreach (string subName in rootKey.GetSubKeyNames())
                        {
                            bool isMsiMatch = packedGuids.Contains(subName);
                            if (!isMsiMatch && !string.IsNullOrEmpty(matchRegex))
                            {
                                isMsiMatch = MatchesMsiProductText(rootKey, subName, matchRegex);
                            }

                            if (isMsiMatch)
                            {
                                AddSafeRegKey(mRoot + "\\" + subName, foundRegKeys, seenKeys);
                            }
                        }
                    }
                }
                catch
                {
                    // Skip inaccessible MSI roots.
                }
            }
        }

        private static bool MatchesMsiProductText(RegistryKey mRootKey, string subName, string matchRegex)
        {
            try
            {
                using (RegistryKey subKey = mRootKey.OpenSubKey(subName, false))
                {
                    if (subKey == null)
                    {
                        return false;
                    }

                    string productName = AppScanner.GetRegistryString(subKey, "ProductName");
                    string installDisplayName = string.Empty;
                    using (RegistryKey installProps = subKey.OpenSubKey("InstallProperties", false))
                    {
                        if (installProps != null)
                        {
                            installDisplayName = AppScanner.GetRegistryString(installProps, "DisplayName");
                        }
                    }

                    string mText = productName + " " + installDisplayName;
                    return Regex.IsMatch(mText, matchRegex, RegexOptions.IgnoreCase);
                }
            }
            catch
            {
                return false;
            }
        }

        private static void ScanSubkeyRoots(
            VendorKind vendor,
            string matchRegex,
            List<string> foundRegKeys,
            HashSet<string> seenKeys)
        {
            foreach (string sRoot in DeepSubkeyRoots)
            {
                try
                {
                    using (RegistryKey rootKey = AppScanner.OpenRegistryKey(sRoot))
                    {
                        if (rootKey == null)
                        {
                            continue;
                        }

                        foreach (string subName in rootKey.GetSubKeyNames())
                        {
                            if (vendor == VendorKind.Kaspersky &&
                                string.Equals(subName, "KasperskyLab", StringComparison.OrdinalIgnoreCase))
                            {
                                continue;
                            }

                            if (Regex.IsMatch(subName, matchRegex, RegexOptions.IgnoreCase))
                            {
                                AddSafeRegKey(sRoot + "\\" + subName, foundRegKeys, seenKeys);
                            }
                        }
                    }
                }
                catch
                {
                    // Skip inaccessible subkey roots.
                }
            }
        }

        private static void ScanRegistryValueRoots(string valueMatchRegex, List<RegistryValueItem> foundValues)
        {
            HashSet<string> seenValues = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (string vRoot in ValueRoots)
            {
                try
                {
                    using (RegistryKey item = AppScanner.OpenRegistryKey(vRoot))
                    {
                        if (item == null)
                        {
                            continue;
                        }

                        foreach (string valName in item.GetValueNames())
                        {
                            if (string.IsNullOrEmpty(valName))
                            {
                                continue;
                            }

                            string valStr = ReadUnexpandedValueString(item, valName);
                            if (Regex.IsMatch(valName, valueMatchRegex, RegexOptions.IgnoreCase) ||
                                (!string.IsNullOrEmpty(valStr) && Regex.IsMatch(valStr, valueMatchRegex, RegexOptions.IgnoreCase)))
                            {
                                string sig = vRoot + "|" + valName;
                                if (seenValues.Add(sig))
                                {
                                    foundValues.Add(new RegistryValueItem(vRoot, valName));
                                }
                            }
                        }
                    }
                }
                catch
                {
                    // Skip inaccessible value roots.
                }
            }
        }

        private static string ReadUnexpandedValueString(RegistryKey key, string valName)
        {
            try
            {
                object rawVal = key.GetValue(valName, string.Empty, RegistryValueOptions.DoNotExpandEnvironmentNames);
                if (rawVal == null || rawVal is byte[])
                {
                    return string.Empty;
                }
                string[] multi = rawVal as string[];
                if (multi != null)
                {
                    return string.Join(" ", multi);
                }
                return Convert.ToString(rawVal);
            }
            catch
            {
                return string.Empty;
            }
        }

        private static void AddSafeRegKey(string keyPath, List<string> foundRegKeys, HashSet<string> seenKeys)
        {
            if (!SafetyGuards.IsSafeRegistryKey(keyPath))
            {
                return;
            }
            if (!AppScanner.RegistryKeyExists(keyPath))
            {
                return;
            }

            string cleanPath = SafetyGuards.NormalizeRegistryPath(keyPath);
            if (seenKeys.Add(cleanPath))
            {
                foundRegKeys.Add(cleanPath);
            }
        }

        private static bool SafeFileExists(string path)
        {
            try
            {
                return File.Exists(path);
            }
            catch
            {
                return false;
            }
        }
    }
}
