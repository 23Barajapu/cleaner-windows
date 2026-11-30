using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Win32;
using CleanerWindows;

namespace CleanerWindows.Tests
{
    public static class TestRunner
    {
        private static int _passed = 0;
        private static int _failed = 0;

        public static void AssertTrue(bool condition, string message)
        {
            if (condition)
            {
                _passed++;
                Console.WriteLine("  [PASS] " + message);
            }
            else
            {
                _failed++;
                Console.Error.WriteLine("  [FAIL] " + message);
            }
        }

        public static void AssertEqual<T>(T expected, T actual, string message)
        {
            if (EqualityComparer<T>.Default.Equals(expected, actual))
            {
                _passed++;
                Console.WriteLine("  [PASS] " + message);
            }
            else
            {
                _failed++;
                Console.Error.WriteLine("  [FAIL] " + message + " (expected: <" + expected + ">, actual: <" + actual + ">)");
            }
        }

        private static void TestSafetyGuards()
        {
            Console.WriteLine("Running SafetyGuards tests...");

            AssertEqual(false, SafetyGuards.IsSafeFolderPath("C:\\"), "IsSafeFolderPath blocks drive root C:\\");
            AssertEqual(false, SafetyGuards.IsSafeFolderPath("C:"), "IsSafeFolderPath blocks drive-relative C:");
            AssertEqual(false, SafetyGuards.IsSafeFolderPath("C:subdir"), "IsSafeFolderPath blocks drive-relative C:subdir");
            AssertEqual(false, SafetyGuards.IsSafeFolderPath("\\relative"), "IsSafeFolderPath blocks root-relative \\relative");
            AssertEqual(false, SafetyGuards.IsSafeFolderPath("C:\\Windows"), "IsSafeFolderPath blocks C:\\Windows");
            AssertEqual(false, SafetyGuards.IsSafeFolderPath("C:\\Program Files"), "IsSafeFolderPath blocks C:\\Program Files");
            AssertEqual(false, SafetyGuards.IsSafeFolderPath("C:\\Windows\\System32\\drivers"), "IsSafeFolderPath blocks C:\\Windows\\System32\\drivers");

            string tempDummy = Path.Combine(Path.GetTempPath(), "CleanerDummyTest");
            Directory.CreateDirectory(tempDummy);
            try
            {
                AssertEqual(true, SafetyGuards.IsSafeFolderPath(tempDummy), "IsSafeFolderPath allows created temp subdir");
            }
            finally
            {
                if (Directory.Exists(tempDummy))
                {
                    Directory.Delete(tempDummy, true);
                }
            }

            AssertEqual(false, SafetyGuards.IsSafeRegistryKey("HKLM:\\Software"), "IsSafeRegistryKey blocks HKLM:\\Software");
            AssertEqual(false, SafetyGuards.IsSafeRegistryKey("HKCU:\\Software"), "IsSafeRegistryKey blocks HKCU:\\Software");
            AssertEqual(false, SafetyGuards.IsSafeRegistryKey("HKLM:\\Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall"), "IsSafeRegistryKey blocks Uninstall leaf");
            AssertEqual(false, SafetyGuards.IsSafeRegistryKey("HKLM:\\SYSTEM\\CurrentControlSet\\Services"), "IsSafeRegistryKey blocks Services leaf");

            AssertEqual(true, SafetyGuards.IsSafeRegistryKey("HKLM:\\Software\\Fortinet"), "IsSafeRegistryKey allows HKLM:\\Software\\Fortinet");
            AssertEqual(true, SafetyGuards.IsSafeRegistryKey("HKCU:\\Software\\MyApp [v1]"), "IsSafeRegistryKey allows HKCU:\\Software\\MyApp [v1]");

            RegistryHive hive;
            string subKey;
            bool parsed = SafetyGuards.TryParseRegistryPath("HKEY_LOCAL_MACHINE\\SOFTWARE\\Test[1]", out hive, out subKey);
            AssertEqual(true, parsed, "TryParseRegistryPath parses HKEY_LOCAL_MACHINE path with brackets");
            AssertEqual(RegistryHive.LocalMachine, hive, "TryParseRegistryPath returns RegistryHive.LocalMachine");
            AssertEqual("SOFTWARE\\Test[1]", subKey, "TryParseRegistryPath extracts subKey with brackets");

            AssertEqual(
                "42FC4FCBBA881E546A6E048C72A8075C",
                SafetyGuards.ConvertGuidToPacked("{BCF4CF24-88AB-45E1-A6E6-40C8278A70C5}"),
                "ConvertGuidToPacked converts Fortinet GUID"
            );
            AssertEqual(
                "BF7FCC3CD9F0C3540B16A683F8AE6F5A",
                SafetyGuards.ConvertGuidToPacked("{C3CCF7FB-0F9D-453C-B061-6A388FEAF6A5}"),
                "ConvertGuidToPacked converts Kaspersky GUID"
            );

            HashSet<string> filters = SafetyGuards.GetClassFilterNames();
            AssertTrue(filters != null, "GetClassFilterNames returns non-null HashSet<string>");

            AssertEqual(
                "HKLM:\\SOFTWARE\\Test[1]",
                SafetyGuards.NormalizeRegistryPath("Microsoft.PowerShell.Core\\Registry::HKEY_LOCAL_MACHINE\\SOFTWARE\\Test[1]\\"),
                "NormalizeRegistryPath normalizes PowerShell registry path"
            );

            ResidualReport report = new ResidualReport();
            AssertTrue(report.Folders != null && report.RegistryValues != null, "ResidualReport initializes lists");
            CleanupResult cleanup = new CleanupResult();
            AssertTrue(cleanup.Succeeded != null && cleanup.Failures != null, "CleanupResult initializes lists");
        }

        private static bool ContainsStringIgnoreCase(List<string> items, string target)
        {
            foreach (string item in items)
            {
                if (string.Equals(item, target, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool AnyContainsIgnoreCase(List<string> items, string substring)
        {
            foreach (string item in items)
            {
                if (item != null && item.IndexOf(substring, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
            return false;
        }

        private static void AssertResidualsSafe(ResidualReport report, string label)
        {
            bool allKeysSafe = true;
            foreach (string regKey in report.RegistryKeys)
            {
                if (!SafetyGuards.IsSafeRegistryKey(regKey))
                {
                    allKeysSafe = false;
                    AssertTrue(false, label + " unsafe registry key: " + regKey);
                }
            }
            if (allKeysSafe)
            {
                AssertTrue(true, label + " all RegistryKeys pass IsSafeRegistryKey (" + report.RegistryKeys.Count + " keys)");
            }

            bool allFoldersSafe = true;
            foreach (string folder in report.Folders)
            {
                string trimmed = folder.TrimEnd('\\');
                if (string.Equals(trimmed, "C:\\Windows", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(trimmed, "C:\\Program Files", StringComparison.OrdinalIgnoreCase) ||
                    !SafetyGuards.IsSafeFolderPath(folder))
                {
                    allFoldersSafe = false;
                    AssertTrue(false, label + " unsafe folder path: " + folder);
                }
            }
            if (allFoldersSafe)
            {
                AssertTrue(true, label + " Folders never contain C:\\Windows or C:\\Program Files (" + report.Folders.Count + " folders)");
            }
        }

        private static void TestAppScanner()
        {
            Console.WriteLine("Running AppScanner tests...");

            AssertEqual(
                "Kaspersky Endpoint Security",
                AppScanner.NormalizeAppText("Kaspersky\u00A0Endpoint\u00A0Security"),
                "NormalizeAppText replaces NBSP with regular space"
            );
            AssertEqual(
                "",
                AppScanner.NormalizeAppText("   \u00A0  "),
                "NormalizeAppText returns empty string for whitespace-only input"
            );

            AssertEqual(
                VendorKind.Fortinet,
                AppScanner.GetAppVendorKind("FortiClient VPN", "Fortinet Inc."),
                "GetAppVendorKind detects Fortinet"
            );
            AssertEqual(
                VendorKind.KasperskyAgent,
                AppScanner.GetAppVendorKind("Kaspersky Security Center Network Agent", "Kaspersky"),
                "GetAppVendorKind detects KasperskyAgent"
            );
            AssertEqual(
                VendorKind.Kaspersky,
                AppScanner.GetAppVendorKind("Kaspersky Endpoint Security for Windows", "AO Kaspersky Lab"),
                "GetAppVendorKind detects Kaspersky"
            );
            AssertEqual(
                VendorKind.None,
                AppScanner.GetAppVendorKind("7-Zip", "Igor Pavlov"),
                "GetAppVendorKind returns None for non-vendor app"
            );

            List<AppEntry> apps = AppScanner.GetInstalledApps();
            AssertTrue(apps != null && apps.Count > 0, "GetInstalledApps returns Count > 0");

            HashSet<string> dedupCheck = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            bool hasDuplicate = false;
            bool hasEmptyName = false;
            foreach (AppEntry app in apps)
            {
                if (string.IsNullOrWhiteSpace(app.DisplayName))
                {
                    hasEmptyName = true;
                    break;
                }
                string key = app.DisplayName + "|" + (app.DisplayVersion ?? string.Empty);
                if (!dedupCheck.Add(key))
                {
                    hasDuplicate = true;
                    break;
                }
            }
            AssertEqual(false, hasEmptyName, "GetInstalledApps has no empty DisplayName");
            AssertEqual(false, hasDuplicate, "GetInstalledApps has no duplicate DisplayName|DisplayVersion pairs");
        }

        private static void TestResidualScanner()
        {
            Console.WriteLine("Running ResidualScanner tests...");

            List<string> noSvc = ResidualScanner.GetVendorServices(VendorKind.None);
            AssertEqual(0, noSvc.Count, "GetVendorServices(None) returns empty list");

            AppEntry agentApp = new AppEntry
            {
                DisplayName = "Kaspersky Security Center Network Agent",
                Publisher = "Kaspersky",
                Vendor = VendorKind.KasperskyAgent
            };
            ResidualReport agentReport = ResidualScanner.FindResiduals(agentApp);
            AssertEqual(false, ContainsStringIgnoreCase(agentReport.Services, "AVP.KES.12.12"), "KasperskyAgent services exclude AVP.KES.12.12");
            AssertEqual(false, AnyContainsIgnoreCase(agentReport.Folders, "KES."), "KasperskyAgent folders exclude KES.");
            AssertEqual(false, AnyContainsIgnoreCase(agentReport.RegistryKeys, "BF7FCC3CD9F0C3540B16A683F8AE6F5A"), "KasperskyAgent registry excludes BF7FCC3CD9F0C3540B16A683F8AE6F5A");

            AppEntry kesApp = new AppEntry
            {
                DisplayName = "Kaspersky Endpoint Security for Windows",
                Publisher = "AO Kaspersky Lab",
                Vendor = VendorKind.Kaspersky
            };
            ResidualReport kesReport = ResidualScanner.FindResiduals(kesApp);
            AssertEqual(false, AnyContainsIgnoreCase(kesReport.RegistryKeys, "42FC4FCBBA881E546A6E048C72A8075C"), "Kaspersky registry excludes 42FC4FCBBA881E546A6E048C72A8075C");
            AssertEqual(false, ContainsStringIgnoreCase(kesReport.Services, "klnagent"), "Kaspersky services exclude klnagent");

            HashSet<string> classFilters = SafetyGuards.GetClassFilterNames();
            bool anyClassFilterService = false;
            foreach (string svc in kesReport.Services)
            {
                if (classFilters.Contains(svc))
                {
                    anyClassFilterService = true;
                    break;
                }
            }
            AssertEqual(false, anyClassFilterService, "Kaspersky services exclude all Control\\Class filter drivers");

            AppEntry fortinetApp = new AppEntry
            {
                DisplayName = "FortiClient VPN",
                Publisher = "Fortinet Inc.",
                Vendor = VendorKind.Fortinet
            };
            ResidualReport fortinetReport = ResidualScanner.FindResiduals(fortinetApp);

            AppEntry fakeWinApp = new AppEntry
            {
                DisplayName = "Microsoft Windows System",
                Publisher = "Microsoft Corporation",
                InstallLocation = "C:\\Windows",
                Vendor = VendorKind.None
            };
            ResidualReport fakeWinReport = ResidualScanner.FindResiduals(fakeWinApp);

            AssertResidualsSafe(fortinetReport, "Fortinet");
            AssertResidualsSafe(agentReport, "KasperskyAgent");
            AssertResidualsSafe(kesReport, "Kaspersky");
            AssertResidualsSafe(fakeWinReport, "Microsoft Windows System");

            string relBase = Path.Combine(Path.GetTempPath(), "CleanerCanonicalTest");
            string relSub = Path.Combine(relBase, "SubDir");
            Directory.CreateDirectory(relSub);
            try
            {
                AppEntry relApp = new AppEntry
                {
                    DisplayName = "CleanerCanonicalTest",
                    Publisher = "CleanerTest",
                    InstallLocation = Path.Combine(relSub, "..\\"),
                    Vendor = VendorKind.None
                };
                ResidualReport relReport = ResidualScanner.FindResiduals(relApp);
                string expectedCanonical = Path.GetFullPath(relBase).TrimEnd('\\');
                AssertEqual(true, ContainsStringIgnoreCase(relReport.Folders, expectedCanonical), "AddUniqueFolder canonicalizes relative .. segments");
                AssertEqual(false, AnyContainsIgnoreCase(relReport.Folders, ".."), "AddUniqueFolder stored folder has no .. segments");
            }
            finally
            {
                if (Directory.Exists(relBase))
                {
                    Directory.Delete(relBase, true);
                }
            }
        }

        private static void TestUninstallRunner()
        {
            Console.WriteLine("Running UninstallRunner tests...");

            AssertEqual(
                "MsiExec.exe /X{BCF4CF24-88AB-45E1-A6E6-40C8278A70C5} /l*v \"C:\\Temp\\a.log\"",
                UninstallRunner.ResolveUninstallCommand("MsiExec.exe /I{BCF4CF24-88AB-45E1-A6E6-40C8278A70C5} /l*v \"C:\\Temp\\a.log\""),
                "ResolveUninstallCommand rewrites msiexec /I to /X preserving args"
            );
            AssertEqual(
                "msiexec /X{C3CCF7FB-0F9D-453C-B061-6A388FEAF6A5}",
                UninstallRunner.ResolveUninstallCommand("msiexec /i {C3CCF7FB-0F9D-453C-B061-6A388FEAF6A5}"),
                "ResolveUninstallCommand rewrites lowercase msiexec /i with space"
            );
            AssertEqual(
                "",
                UninstallRunner.ResolveUninstallCommand("   "),
                "ResolveUninstallCommand returns empty for whitespace"
            );
            AssertEqual(
                "\"C:\\Program Files\\Vendor\\uninst.exe\" /S",
                UninstallRunner.ResolveUninstallCommand("\"C:\\Program Files\\Vendor\\uninst.exe\" /S"),
                "ResolveUninstallCommand leaves non-msiexec command unchanged"
            );

            string exe;
            string cmdArgs;
            bool splitQuoted = UninstallRunner.SplitCommandLine("\"C:\\Program Files\\Vendor\\uninst.exe\" /S /norestart", out exe, out cmdArgs);
            AssertEqual(true, splitQuoted, "SplitCommandLine parses quoted path");
            AssertEqual("C:\\Program Files\\Vendor\\uninst.exe", exe, "SplitCommandLine extracts quoted exe path");
            AssertEqual("/S /norestart", cmdArgs, "SplitCommandLine extracts arguments after quoted path");

            bool splitUnquoted = UninstallRunner.SplitCommandLine("msiexec.exe /x {GUID}", out exe, out cmdArgs);
            AssertEqual(true, splitUnquoted, "SplitCommandLine parses unquoted path");
            AssertEqual("msiexec.exe", exe, "SplitCommandLine extracts unquoted exe path");
            AssertEqual("/x {GUID}", cmdArgs, "SplitCommandLine extracts arguments after unquoted path");

            bool splitEmpty = UninstallRunner.SplitCommandLine("   ", out exe, out cmdArgs);
            AssertEqual(false, splitEmpty, "SplitCommandLine returns false for whitespace");

            AssertEqual(
                "KLLOGIN=\"KLAdmin\" KLPASSWD=\"p@ss\"\"1\" /qn /norestart",
                UninstallRunner.BuildKasperskyMsiArgs("KLAdmin", "p@ss\"1"),
                "BuildKasperskyMsiArgs formats login and escapes quotes in password"
            );
            AssertEqual(
                "KLPASSWD=\"secret\" /qn /norestart",
                UninstallRunner.BuildKasperskyMsiArgs("", "secret"),
                "BuildKasperskyMsiArgs omits KLLOGIN when login is empty"
            );
            AssertEqual(
                "",
                UninstallRunner.BuildKasperskyMsiArgs("KLAdmin", ""),
                "BuildKasperskyMsiArgs returns empty string when password is empty"
            );

            AssertEqual(ResidualPolicy.AbortScan, UninstallRunner.GetResidualPolicy(1602, false), "GetResidualPolicy returns AbortScan for 1602");
            AssertEqual(ResidualPolicy.WarnAndUnchecked, UninstallRunner.GetResidualPolicy(1603, false), "GetResidualPolicy returns WarnAndUnchecked for 1603");
            AssertEqual(ResidualPolicy.PreCheckAll, UninstallRunner.GetResidualPolicy(0, false), "GetResidualPolicy returns PreCheckAll for 0");
            AssertEqual(ResidualPolicy.PreCheckAll, UninstallRunner.GetResidualPolicy(3010, false), "GetResidualPolicy returns PreCheckAll for 3010");
            AssertEqual(ResidualPolicy.PreCheckAll, UninstallRunner.GetResidualPolicy(1641, false), "GetResidualPolicy returns PreCheckAll for 1641");
            AssertEqual(ResidualPolicy.PreCheckAll, UninstallRunner.GetResidualPolicy(1, true), "GetResidualPolicy returns PreCheckAll for orphan regardless of exit code");

            string klHint = UninstallRunner.GetExitCodeHint(VendorKind.Kaspersky, 1603);
            AssertTrue(
                klHint.IndexOf("Self-Defense", StringComparison.OrdinalIgnoreCase) >= 0 &&
                klHint.IndexOf("kavremover", StringComparison.OrdinalIgnoreCase) >= 0,
                "GetExitCodeHint(Kaspersky, 1603) mentions Self-Defense and kavremover"
            );
            string klAgentHint = UninstallRunner.GetExitCodeHint(VendorKind.KasperskyAgent, 1603);
            AssertTrue(
                klAgentHint.IndexOf("Self-Defense", StringComparison.OrdinalIgnoreCase) >= 0,
                "GetExitCodeHint(KasperskyAgent, 1603) mentions Self-Defense"
            );
            string fgHint = UninstallRunner.GetExitCodeHint(VendorKind.Fortinet, 1603);
            AssertTrue(
                fgHint.IndexOf("FCRemove.exe", StringComparison.OrdinalIgnoreCase) >= 0,
                "GetExitCodeHint(Fortinet, 1603) mentions FCRemove.exe"
            );
            AssertEqual("", UninstallRunner.GetExitCodeHint(VendorKind.None, 0), "GetExitCodeHint(None, 0) returns empty string");

            AppEntry orphanApp = new AppEntry
            {
                DisplayName = "Orphan",
                IsOrphan = true,
                UninstallString = "cmd.exe /c exit 9"
            };
            AssertEqual(0, UninstallRunner.RunUninstaller(orphanApp, "", ""), "RunUninstaller returns 0 for orphan app");

            AppEntry quietApp = new AppEntry
            {
                DisplayName = "QuietPref",
                QuietUninstallString = "cmd.exe /c exit 7",
                UninstallString = "cmd.exe /c exit 9"
            };
            AssertEqual(7, UninstallRunner.RunUninstaller(quietApp, "", ""), "RunUninstaller prefers QuietUninstallString over UninstallString");

            AppEntry fallbackApp = new AppEntry
            {
                DisplayName = "Fallback",
                QuietUninstallString = "",
                UninstallString = "cmd.exe /c exit 5"
            };
            AssertEqual(5, UninstallRunner.RunUninstaller(fallbackApp, "", ""), "RunUninstaller falls back to UninstallString");
        }

        public static int Main(string[] args)
        {
            TestSafetyGuards();
            TestAppScanner();
            TestResidualScanner();
            TestUninstallRunner();

            Console.WriteLine();
            Console.WriteLine("Test Summary: " + _passed + " passed, " + _failed + " failed.");
            return _failed > 0 ? 1 : 0;
        }
    }
}
