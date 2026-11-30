using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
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

            AssertEqual(false, SafetyGuards.IsSafeFolderPath(null), "IsSafeFolderPath blocks null");
            AssertEqual(false, SafetyGuards.IsSafeFolderPath("   "), "IsSafeFolderPath blocks whitespace");
            AssertEqual(false, SafetyGuards.IsSafeFolderPath("\\\\server"), "IsSafeFolderPath blocks bare UNC server");
            AssertEqual(false, SafetyGuards.IsSafeFolderPath("C:\\Users"), "IsSafeFolderPath blocks C:\\Users");
            AssertEqual(false, SafetyGuards.IsSafeFolderPath("C:\\ProgramData"), "IsSafeFolderPath blocks C:\\ProgramData");
            AssertEqual(false, SafetyGuards.IsSafeFolderPath(Path.GetTempPath()), "IsSafeFolderPath blocks temp root");
            AssertEqual(false, SafetyGuards.IsSafeFolderPath("C:/Windows/System32"), "IsSafeFolderPath blocks forward-slash C:/Windows/System32");
            AssertEqual(false, SafetyGuards.IsSafeFolderPath("C:\\Windows\\System32\\drivers\\etc\\hosts"), "IsSafeFolderPath blocks System32 descendant");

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

            AssertEqual(false, SafetyGuards.IsSafeRegistryKey(null), "IsSafeRegistryKey blocks null");
            AssertEqual(false, SafetyGuards.IsSafeRegistryKey(""), "IsSafeRegistryKey blocks empty string");
            AssertEqual(false, SafetyGuards.IsSafeRegistryKey("HKCR:\\CLSID\\{1234}"), "IsSafeRegistryKey blocks HKCR hive");
            AssertEqual(false, SafetyGuards.IsSafeRegistryKey("HKU:\\.DEFAULT\\Software"), "IsSafeRegistryKey blocks HKU hive");
            AssertEqual(false, SafetyGuards.IsSafeRegistryKey("HKLM:\\Software\\Vendor\\Run"), "IsSafeRegistryKey blocks Run leaf");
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
            AssertEqual(false, SafetyGuards.TryParseRegistryPath("INVALID_HIVE\\Software\\Test", out hive, out subKey), "TryParseRegistryPath rejects unknown hive");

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
            AssertEqual((string)null, SafetyGuards.ConvertGuidToPacked(null), "ConvertGuidToPacked returns null for null");
            AssertEqual((string)null, SafetyGuards.ConvertGuidToPacked("not-a-guid"), "ConvertGuidToPacked returns null for non-GUID");

            HashSet<string> filters = SafetyGuards.GetClassFilterNames();
            AssertTrue(filters != null, "GetClassFilterNames returns non-null HashSet<string>");

            AssertEqual(
                "HKLM:\\SOFTWARE\\Test[1]",
                SafetyGuards.NormalizeRegistryPath("Microsoft.PowerShell.Core\\Registry::HKEY_LOCAL_MACHINE\\SOFTWARE\\Test[1]\\"),
                "NormalizeRegistryPath normalizes PowerShell registry path"
            );
            AssertEqual(
                "HKU:\\S-1-5-18\\Environment",
                SafetyGuards.NormalizeRegistryPath("HKEY_USERS\\S-1-5-18\\Environment\\"),
                "NormalizeRegistryPath maps HKEY_USERS to HKU:"
            );
            AssertEqual("", SafetyGuards.NormalizeRegistryPath(null), "NormalizeRegistryPath returns empty for null");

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
            AssertTrue(
                UninstallRunner.GetExitCodeHint(VendorKind.None, 1602).IndexOf("1602", StringComparison.Ordinal) >= 0,
                "GetExitCodeHint(None, 1602) explains user cancellation"
            );
            AssertTrue(
                UninstallRunner.GetExitCodeHint(VendorKind.None, 3010).IndexOf("restart", StringComparison.OrdinalIgnoreCase) >= 0,
                "GetExitCodeHint(None, 3010) mentions restart"
            );
            AssertTrue(
                UninstallRunner.GetExitCodeHint(VendorKind.None, 1641).IndexOf("restart", StringComparison.OrdinalIgnoreCase) >= 0,
                "GetExitCodeHint(None, 1641) mentions restart"
            );

            AssertEqual(true, UninstallRunner.IsCmdExecutable("cmd.exe"), "IsCmdExecutable matches cmd.exe");
            AssertEqual(true, UninstallRunner.IsCmdExecutable(@"C:\Windows\System32\cmd.exe"), "IsCmdExecutable matches full path to cmd.exe");
            AssertEqual(false, UninstallRunner.IsCmdExecutable(@"C:\Windows\notepad.exe"), "IsCmdExecutable returns false for non-cmd executable");

            bool threwNullArg = false;
            try
            {
                UninstallRunner.RunUninstaller(null, "", "");
            }
            catch (ArgumentNullException)
            {
                threwNullArg = true;
            }
            AssertEqual(true, threwNullArg, "RunUninstaller(null) throws ArgumentNullException");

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

            AppEntry cmdFallbackApp = new AppEntry
            {
                DisplayName = "CmdFallback",
                UninstallString = "if 1==1 exit /b 4"
            };
            AssertEqual(4, UninstallRunner.RunUninstaller(cmdFallbackApp, "", ""), "RunUninstaller falls back to RunViaCmd for shell builtin");
        }

        private static void TestCleanerExecutor()
        {
            Console.WriteLine("Running CleanerExecutor tests...");

            AssertEqual(
                "\"App\\\\Path\"=\"C:\\\\Program Files\\\\Test \\\"App\\\"\"",
                CleanerExecutor.FormatRegValueEntry("App\\Path", "C:\\Program Files\\Test \"App\"", RegistryValueKind.String),
                "FormatRegValueEntry escapes backslash and quotes in REG_SZ"
            );

            AssertEqual(
                "\"Enabled\"=dword:00000001",
                CleanerExecutor.FormatRegValueEntry("Enabled", 1, RegistryValueKind.DWord),
                "FormatRegValueEntry formats DWord as lowercase 8-digit hex"
            );

            string expandEntry = CleanerExecutor.FormatRegValueEntry("Expand", "%SystemRoot%\\app.exe", RegistryValueKind.ExpandString);
            AssertTrue(
                expandEntry.StartsWith("\"Expand\"=hex(2):", StringComparison.Ordinal) &&
                expandEntry.EndsWith(",00,00", StringComparison.Ordinal),
                "FormatRegValueEntry formats ExpandString with hex(2): and UTF-16LE null terminator"
            );

            AssertEqual(
                "@=\"DefaultVal\"",
                CleanerExecutor.FormatRegValueEntry("", "DefaultVal", RegistryValueKind.String),
                "FormatRegValueEntry formats empty name as @="
            );

            string qwordEntry = CleanerExecutor.FormatRegValueEntry("BigNum", 1L, RegistryValueKind.QWord);
            AssertEqual(
                "\"BigNum\"=hex(b):01,00,00,00,00,00,00,00",
                qwordEntry,
                "FormatRegValueEntry formats QWord as hex(b): little-endian bytes"
            );

            string maxQwordEntry = CleanerExecutor.FormatRegValueEntry("MaxQWord", "18446744073709551615", RegistryValueKind.QWord);
            AssertEqual(
                "\"MaxQWord\"=hex(b):ff,ff,ff,ff,ff,ff,ff,ff",
                maxQwordEntry,
                "FormatRegValueEntry formats unsigned max QWord string via Convert.ToUInt64"
            );

            string binEntry = CleanerExecutor.FormatRegValueEntry("Bin", new byte[] { 0xDE, 0xAD, 0xBE, 0xEF }, RegistryValueKind.Binary);
            AssertEqual(
                "\"Bin\"=hex:de,ad,be,ef",
                binEntry,
                "FormatRegValueEntry formats Binary as hex:"
            );

            string multiEntry = CleanerExecutor.FormatRegValueEntry("Multi", new string[] { "A", "B" }, RegistryValueKind.MultiString);
            AssertEqual(
                "\"Multi\"=hex(7):41,00,00,00,42,00,00,00,00,00",
                multiEntry,
                "FormatRegValueEntry formats MultiString as hex(7): UTF-16LE double-null terminated"
            );

            // Happy-path ExecuteCleanup with temp dir, temp file, and temp HKCU registry key/value.
            string tempRoot = Path.Combine(Path.GetTempPath(), "CleanerExecTest_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            string targetDir = Path.Combine(tempRoot, "AppDir");
            string targetFile = Path.Combine(tempRoot, "LooseFile.txt");
            string backupDir = Path.Combine(tempRoot, "BackupOut");
            const string tempRegSubKey = @"Software\CleanerWindowsUnitTestTemp";
            const string tempRegFull = @"HKCU:\" + tempRegSubKey;
            const string tempValRegSubKey = @"Software\CleanerWindowsUnitTestTempVal";
            const string tempValRegFull = @"HKCU:\" + tempValRegSubKey;

            Directory.CreateDirectory(targetDir);
            File.WriteAllText(Path.Combine(targetDir, "inside.txt"), "hello");
            File.WriteAllText(targetFile, "loose");

            try
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(tempRegSubKey))
                {
                    k.SetValue("App\\Path", "C:\\Test \"App\"", RegistryValueKind.String);
                    k.SetValue("Enabled", 1, RegistryValueKind.DWord);
                    k.SetValue("Expand", "%SystemRoot%\\app.exe", RegistryValueKind.ExpandString);
                    using (RegistryKey sub = k.CreateSubKey("Child"))
                    {
                        sub.SetValue("ChildVal", "ok", RegistryValueKind.String);
                    }
                }
                using (RegistryKey vk = Registry.CurrentUser.CreateSubKey(tempValRegSubKey))
                {
                    vk.SetValue("TargetValue", "remove-me", RegistryValueKind.String);
                    vk.SetValue("KeepValue", "keep-me", RegistryValueKind.String);
                }

                AppEntry app = new AppEntry { DisplayName = "Unit Test App" };
                ResidualReport selected = new ResidualReport();
                selected.Folders.Add(targetDir);
                selected.Files.Add(targetFile);
                selected.RegistryKeys.Add(tempRegFull);
                selected.RegistryValues.Add(new RegistryValueItem(tempValRegFull, "TargetValue"));

                CleanupResult res = CleanerExecutor.ExecuteCleanup(app, selected, true, backupDir);
                string expectedRegPath = Path.Combine(backupDir, "backup.reg");

                AssertEqual(0, res.Failures.Count, "ExecuteCleanup happy path produces 0 failures");
                AssertEqual(false, Directory.Exists(targetDir), "ExecuteCleanup deletes selected temp folder");
                AssertEqual(false, File.Exists(targetFile), "ExecuteCleanup deletes selected temp file");
                AssertTrue(File.Exists(expectedRegPath), "ExecuteCleanup creates backup.reg in backupRootOverride");

                byte[] rawBytes = File.ReadAllBytes(expectedRegPath);
                AssertTrue(rawBytes.Length >= 2 && rawBytes[0] == 0xFF && rawBytes[1] == 0xFE, "backup.reg starts with UTF-16LE BOM");
                string regText = System.Text.Encoding.Unicode.GetString(rawBytes);
                AssertTrue(regText.IndexOf("Windows Registry Editor Version 5.00", StringComparison.Ordinal) >= 0, "backup.reg has RegEdit5 header");
                AssertTrue(regText.IndexOf("[HKEY_CURRENT_USER\\" + tempRegSubKey + "\\Child]", StringComparison.OrdinalIgnoreCase) >= 0, "backup.reg exports child subkeys recursively");
                AssertTrue(regText.IndexOf("\"TargetValue\"=\"remove-me\"", StringComparison.Ordinal) >= 0, "backup.reg exports selected RegistryValueItem");

                using (RegistryKey checkDeleted = Registry.CurrentUser.OpenSubKey(tempRegSubKey, false))
                {
                    AssertTrue(checkDeleted == null, "ExecuteCleanup deletes selected HKCU temp key after backup");
                }
                using (RegistryKey checkValKey = Registry.CurrentUser.OpenSubKey(tempValRegSubKey, false))
                {
                    AssertTrue(checkValKey != null, "ExecuteCleanup preserves parent key of RegistryValueItem");
                    AssertTrue(checkValKey.GetValue("TargetValue") == null, "ExecuteCleanup deletes selected RegistryValueItem");
                    AssertEqual("keep-me", Convert.ToString(checkValKey.GetValue("KeepValue")), "ExecuteCleanup preserves sibling values");
                }
            }
            finally
            {
                try { Registry.CurrentUser.DeleteSubKeyTree(tempRegSubKey, false); } catch { }
                try { Registry.CurrentUser.DeleteSubKeyTree(tempValRegSubKey, false); } catch { }
                try { if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true); } catch { }
            }

            // Abort-on-backup-failure test: file-blocked backupDir prevents writing backup.reg.
            string abortRoot = Path.Combine(Path.GetTempPath(), "CleanerExecAbort_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(abortRoot);
            string blockingFile = Path.Combine(abortRoot, "blocked_backup_dir");
            File.WriteAllText(blockingFile, "not a directory");

            try
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(tempRegSubKey))
                {
                    k.SetValue("PreserveMe", "still-here", RegistryValueKind.String);
                }

                AppEntry app = new AppEntry { DisplayName = "Abort Test" };
                ResidualReport selected = new ResidualReport();
                selected.RegistryKeys.Add(tempRegFull);

                CleanupResult abortRes = CleanerExecutor.ExecuteCleanup(app, selected, true, blockingFile);
                AssertTrue(abortRes.Failures.Count > 0, "ExecuteCleanup records failure when backupRootOverride is invalid/blocked");
                AssertEqual(0, abortRes.Succeeded.Count, "ExecuteCleanup does not succeed on registry delete when backup fails");

                using (RegistryKey stillExists = Registry.CurrentUser.OpenSubKey(tempRegSubKey, false))
                {
                    AssertTrue(stillExists != null, "ExecuteCleanup preserves registry key when backup write fails");
                }

                // Safety guard re-check test: unsafe folder/key must be rejected.
                ResidualReport unsafeSelected = new ResidualReport();
                unsafeSelected.Folders.Add("C:\\Windows");
                unsafeSelected.RegistryKeys.Add("HKCU:\\Software");
                CleanupResult unsafeRes = CleanerExecutor.ExecuteCleanup(app, unsafeSelected, true, Path.Combine(abortRoot, "safe_bkp"));
                AssertTrue(unsafeRes.Failures.Count >= 2, "ExecuteCleanup blocks unsafe folder and unsafe registry key");

                // Active Kaspersky driver path resolution unit checks (\??\, \SystemRoot\, system32\, Type 1/2 vs 16).
                string dummySys = Path.Combine(abortRoot, "klflt_dummy.sys");
                File.WriteAllText(dummySys, "dummy");
                AssertEqual(
                    true,
                    SafetyGuards.IsProtectedActiveKasperskyDriver("klflt_dummy", "\\??\\" + dummySys, 1),
                    "IsProtectedActiveKasperskyDriver resolves \\??\\ prefix for Type=1"
                );
                AssertEqual(
                    false,
                    SafetyGuards.IsProtectedActiveKasperskyDriver("klflt_dummy", "\\??\\" + dummySys + ".missing", 1),
                    "IsProtectedActiveKasperskyDriver returns false when driver file does not exist"
                );
                AssertEqual(
                    false,
                    SafetyGuards.IsProtectedActiveKasperskyDriver("klflt_dummy", "\\??\\" + dummySys, 16),
                    "IsProtectedActiveKasperskyDriver returns false for Type=16 user-mode service"
                );
                AssertEqual(
                    false,
                    SafetyGuards.IsProtectedActiveKasperskyDriver("otherdrv", "\\??\\" + dummySys, 1),
                    "IsProtectedActiveKasperskyDriver returns false for non-kl service name"
                );
                AssertEqual(
                    false,
                    SafetyGuards.IsProtectedActiveKasperskyDriver("klNonExistentUnitTestService_12345"),
                    "IsProtectedActiveKasperskyDriver returns false for non-existent service"
                );

                // Deterministic class-filter & active Kaspersky driver guard checks (always run regardless of host software).
                HashSet<string> mockFilters = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "MockFilterDrv" };
                ResidualReport mockFilterSelected = new ResidualReport();
                mockFilterSelected.Services.Add("  MockFilterDrv  ");
                CleanupResult mockFilterRes = CleanerExecutor.ExecuteCleanup(
                    app,
                    mockFilterSelected,
                    true,
                    Path.Combine(abortRoot, "mock_filter_bkp"),
                    mockFilters,
                    delegate { return false; }
                );
                AssertEqual(0, mockFilterRes.Succeeded.Count, "ExecuteCleanup blocks deterministic class-filter service");
                AssertTrue(
                    mockFilterRes.Failures.Count == 1 &&
                    mockFilterRes.Failures[0].IndexOf("Blocked class-filter service: MockFilterDrv", StringComparison.Ordinal) >= 0,
                    "ExecuteCleanup records Blocked class-filter service deterministically"
                );

                ResidualReport mockKlSelected = new ResidualReport();
                mockKlSelected.Services.Add(" klMockDrv ");
                CleanupResult mockKlRes = CleanerExecutor.ExecuteCleanup(
                    app,
                    mockKlSelected,
                    true,
                    Path.Combine(abortRoot, "mock_kl_bkp"),
                    new HashSet<string>(StringComparer.OrdinalIgnoreCase),
                    delegate(string svc) { return string.Equals(svc, "klMockDrv", StringComparison.OrdinalIgnoreCase); }
                );
                AssertEqual(0, mockKlRes.Succeeded.Count, "ExecuteCleanup blocks deterministic active Kaspersky driver");
                AssertTrue(
                    mockKlRes.Failures.Count == 1 &&
                    mockKlRes.Failures[0].IndexOf("Blocked active Kaspersky kernel driver service: klMockDrv", StringComparison.Ordinal) >= 0,
                    "ExecuteCleanup records Blocked active Kaspersky kernel driver deterministically"
                );

                // Default backupRootOverride == null resolves under %LOCALAPPDATA%\CleanerWindows\Backups.
                CleanupResult defaultBackupRes = CleanerExecutor.ExecuteCleanup(
                    new AppEntry { DisplayName = "My Test:App" },
                    new ResidualReport(),
                    false,
                    null
                );
                string expectedBackupPrefix = Path.Combine(
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CleanerWindows"),
                    "Backups"
                );
                AssertTrue(
                    defaultBackupRes.BackupDirectory.StartsWith(expectedBackupPrefix, StringComparison.OrdinalIgnoreCase) &&
                    defaultBackupRes.BackupDirectory.EndsWith("_My_Test_App", StringComparison.Ordinal),
                    "ExecuteCleanup resolves null backupRootOverride to %LOCALAPPDATA%\\CleanerWindows\\Backups\\<ts>_<SanitizedName>"
                );

                // Whitespace-padded class filter driver service must be blocked before sc.exe delete.
                HashSet<string> classFilters = SafetyGuards.GetClassFilterNames();
                string sampleFilter = null;
                foreach (string f in classFilters)
                {
                    sampleFilter = f;
                    break;
                }
                if (!string.IsNullOrEmpty(sampleFilter))
                {
                    ResidualReport filterSelected = new ResidualReport();
                    filterSelected.Services.Add("  " + sampleFilter + "  ");
                    CleanupResult filterRes = CleanerExecutor.ExecuteCleanup(app, filterSelected, true, Path.Combine(abortRoot, "filter_bkp"));
                    AssertEqual(0, filterRes.Succeeded.Count, "ExecuteCleanup does not delete whitespace-padded class filter driver");
                    AssertTrue(
                        filterRes.Failures.Count == 1 &&
                        filterRes.Failures[0].IndexOf("Blocked class-filter service: " + sampleFilter, StringComparison.OrdinalIgnoreCase) >= 0,
                        "ExecuteCleanup records Blocked class-filter service for whitespace-padded " + sampleFilter
                    );
                }

                // Active Kaspersky .sys kernel driver service (not in Control\Class filters) must be blocked before sc.exe delete.
                string sampleActiveKlDriver = null;
                using (RegistryKey svcRoot = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64).OpenSubKey(@"SYSTEM\CurrentControlSet\Services", false))
                {
                    if (svcRoot != null)
                    {
                        foreach (string sName in svcRoot.GetSubKeyNames())
                        {
                            if (!classFilters.Contains(sName) && SafetyGuards.IsProtectedActiveKasperskyDriver(sName))
                            {
                                sampleActiveKlDriver = sName;
                                break;
                            }
                        }
                    }
                }
                if (!string.IsNullOrEmpty(sampleActiveKlDriver))
                {
                    ResidualReport klDrvSelected = new ResidualReport();
                    klDrvSelected.Services.Add(" " + sampleActiveKlDriver + " ");
                    CleanupResult klDrvRes = CleanerExecutor.ExecuteCleanup(app, klDrvSelected, true, Path.Combine(abortRoot, "kldrv_bkp"));
                    AssertEqual(0, klDrvRes.Succeeded.Count, "ExecuteCleanup does not delete active Kaspersky kernel driver");
                    AssertTrue(
                        klDrvRes.Failures.Count == 1 &&
                        klDrvRes.Failures[0].IndexOf("Blocked active Kaspersky kernel driver service: " + sampleActiveKlDriver, StringComparison.OrdinalIgnoreCase) >= 0,
                        "ExecuteCleanup records Blocked active Kaspersky kernel driver service for " + sampleActiveKlDriver
                    );
                }
            }
            finally
            {
                try { Registry.CurrentUser.DeleteSubKeyTree(tempRegSubKey, false); } catch { }
                try { if (Directory.Exists(abortRoot)) Directory.Delete(abortRoot, true); } catch { }
            }
        }

        private static int CountCheckedTreeNodes(TreeNodeCollection nodes)
        {
            int count = 0;
            foreach (TreeNode node in nodes)
            {
                if (node.Checked)
                {
                    count++;
                }
                count += CountCheckedTreeNodes(node.Nodes);
            }
            return count;
        }

        private static int CountCheckedLeafNodes(TreeNodeCollection nodes)
        {
            int count = 0;
            foreach (TreeNode node in nodes)
            {
                if (node.Nodes.Count == 0)
                {
                    if (node.Checked)
                    {
                        count++;
                    }
                }
                else
                {
                    count += CountCheckedLeafNodes(node.Nodes);
                }
            }
            return count;
        }

        private static int CountTotalLeafNodes(TreeNodeCollection nodes)
        {
            int count = 0;
            foreach (TreeNode node in nodes)
            {
                if (node.Nodes.Count == 0)
                {
                    count++;
                }
                else
                {
                    count += CountTotalLeafNodes(node.Nodes);
                }
            }
            return count;
        }

        private static void TestThemeAndDialogs()
        {
            Console.WriteLine("Running Theme and UI Dialog tests...");

            double bwRatio = Theme.ContrastRatio(Color.Black, Color.White);
            AssertTrue(bwRatio >= 20.99 && bwRatio <= 21.01, "ContrastRatio(Black, White) is 21:1");

            // Light theme WCAG AA checks
            AssertTrue(Theme.ContrastRatio(Theme.Light.Text, Theme.Light.Background) >= 4.5, "Light Text vs Background >= 4.5");
            AssertTrue(Theme.ContrastRatio(Theme.Light.Text, Theme.Light.Surface) >= 4.5, "Light Text vs Surface >= 4.5");
            AssertTrue(Theme.ContrastRatio(Theme.Light.MutedText, Theme.Light.Surface) >= 4.5, "Light MutedText vs Surface >= 4.5");
            AssertTrue(Theme.ContrastRatio(Theme.Light.AccentText, Theme.Light.Accent) >= 4.5, "Light AccentText vs Accent >= 4.5");
            AssertTrue(Theme.ContrastRatio(Theme.Light.DangerText, Theme.Light.Danger) >= 4.5, "Light DangerText vs Danger >= 4.5");
            AssertTrue(Theme.ContrastRatio(Theme.Light.WarningText, Theme.Light.WarningBackground) >= 4.5, "Light WarningText vs WarningBackground >= 4.5");
            AssertTrue(Theme.ContrastRatio(Theme.Light.ErrorText, Theme.Light.ErrorBackground) >= 4.5, "Light ErrorText vs ErrorBackground >= 4.5");
            AssertTrue(Theme.ContrastRatio(Theme.Light.ControlBorder, Theme.Light.Surface) >= 3.0, "Light ControlBorder vs Surface >= 3.0");
            AssertTrue(Theme.ContrastRatio(Theme.Light.ControlBorder, Theme.Light.Background) >= 3.0, "Light ControlBorder vs Background >= 3.0");
            AssertTrue(Theme.ContrastRatio(Theme.Light.FocusBorder, Theme.Light.Surface) >= 3.0, "Light FocusBorder vs Surface >= 3.0");

            // Dark theme WCAG AA checks
            AssertTrue(Theme.ContrastRatio(Theme.Dark.Text, Theme.Dark.Background) >= 4.5, "Dark Text vs Background >= 4.5");
            AssertTrue(Theme.ContrastRatio(Theme.Dark.Text, Theme.Dark.Surface) >= 4.5, "Dark Text vs Surface >= 4.5");
            AssertTrue(Theme.ContrastRatio(Theme.Dark.MutedText, Theme.Dark.Surface) >= 4.5, "Dark MutedText vs Surface >= 4.5");
            AssertTrue(Theme.ContrastRatio(Theme.Dark.AccentText, Theme.Dark.Accent) >= 4.5, "Dark AccentText vs Accent >= 4.5");
            AssertTrue(Theme.ContrastRatio(Theme.Dark.DangerText, Theme.Dark.Danger) >= 4.5, "Dark DangerText vs Danger >= 4.5");
            AssertTrue(Theme.ContrastRatio(Theme.Dark.WarningText, Theme.Dark.WarningBackground) >= 4.5, "Dark WarningText vs WarningBackground >= 4.5");
            AssertTrue(Theme.ContrastRatio(Theme.Dark.ErrorText, Theme.Dark.ErrorBackground) >= 4.5, "Dark ErrorText vs ErrorBackground >= 4.5");
            AssertTrue(Theme.ContrastRatio(Theme.Dark.ControlBorder, Theme.Dark.Surface) >= 3.0, "Dark ControlBorder vs Surface >= 3.0");
            AssertTrue(Theme.ContrastRatio(Theme.Dark.ControlBorder, Theme.Dark.Background) >= 3.0, "Dark ControlBorder vs Background >= 3.0");
            AssertTrue(Theme.ContrastRatio(Theme.Dark.FocusBorder, Theme.Dark.Surface) >= 3.0, "Dark FocusBorder vs Surface >= 3.0");

            using (Panel sampleRoot = new Panel())
            using (Button sampleBtn = new Button())
            using (TextBox sampleInput = new TextBox())
            {
                sampleBtn.Text = "Aksi";
                sampleRoot.Controls.Add(sampleBtn);
                sampleRoot.Controls.Add(sampleInput);

                Theme.Apply(sampleRoot, Theme.Light);
                AssertEqual(Theme.Light.Background, sampleRoot.BackColor, "Theme.Apply sets Light Background on Panel");
                AssertEqual(Theme.Light.Surface, sampleInput.BackColor, "Theme.Apply sets Light Surface on TextBox");

                Theme.Apply(sampleRoot, Theme.Dark);
                AssertEqual(Theme.Dark.Background, sampleRoot.BackColor, "Theme.Apply sets Dark Background on Panel");
                AssertEqual(Theme.Dark.Surface, sampleInput.BackColor, "Theme.Apply sets Dark Surface on TextBox");
                AssertEqual(Theme.Dark.Text, sampleInput.ForeColor, "Theme.Apply sets Dark Text on TextBox");
            }

            AppEntry sampleApp = new AppEntry
            {
                DisplayName = "Sample Cleaner Test",
                Publisher = "Sample Vendor",
                Vendor = VendorKind.None
            };
            ResidualReport sampleReport = new ResidualReport();
            sampleReport.Services.Add("SampleSvc");
            sampleReport.Folders.Add(@"C:\ProgramData\SampleApp");
            sampleReport.Files.Add(@"C:\ProgramData\SampleApp\app.log");
            sampleReport.RegistryKeys.Add(@"HKCU:\Software\SampleApp");
            sampleReport.RegistryValues.Add(new RegistryValueItem(@"HKCU:\Software\Microsoft\Windows\CurrentVersion\Run", "SampleApp"));
            sampleReport.Shortcuts.Add(@"C:\Users\Public\Desktop\SampleApp.lnk");

            using (ResidualDialog warnDlg = new ResidualDialog(sampleApp, sampleReport, ResidualPolicy.WarnAndUnchecked, 1603, Theme.Light))
            {
                AssertEqual(6, CountTotalLeafNodes(warnDlg.ResidualTree.Nodes), "ResidualDialog populates all 6 residual categories");
                AssertEqual(0, CountCheckedTreeNodes(warnDlg.ResidualTree.Nodes), "ResidualDialog(WarnAndUnchecked) initializes zero checked nodes");
                AssertEqual(0, CountCheckedLeafNodes(warnDlg.ResidualTree.Nodes), "ResidualDialog(WarnAndUnchecked) initializes zero checked leaves");
                AssertEqual(0, warnDlg.SelectedReport.Services.Count, "ResidualDialog(WarnAndUnchecked) SelectedReport has 0 services");
                AssertEqual(0, warnDlg.SelectedReport.Folders.Count, "ResidualDialog(WarnAndUnchecked) SelectedReport has 0 folders");
                AssertEqual(0, warnDlg.SelectedReport.RegistryKeys.Count, "ResidualDialog(WarnAndUnchecked) SelectedReport has 0 registry keys");
                AssertEqual(false, warnDlg.PermanentDelete, "ResidualDialog defaults PermanentDelete to false");
            }

            using (ResidualDialog preDlg = new ResidualDialog(sampleApp, sampleReport, ResidualPolicy.PreCheckAll, 0, Theme.Dark))
            {
                AssertEqual(6, CountTotalLeafNodes(preDlg.ResidualTree.Nodes), "ResidualDialog(PreCheckAll) populates all 6 residual items");
                AssertEqual(6, CountCheckedLeafNodes(preDlg.ResidualTree.Nodes), "ResidualDialog(PreCheckAll) initializes all residual leaf nodes checked");
                AssertEqual(12, CountCheckedTreeNodes(preDlg.ResidualTree.Nodes), "ResidualDialog(PreCheckAll) checks all 6 group and 6 leaf nodes");
                AssertEqual(1, preDlg.SelectedReport.Services.Count, "ResidualDialog(PreCheckAll) SelectedReport includes Services");
                AssertEqual(1, preDlg.SelectedReport.Folders.Count, "ResidualDialog(PreCheckAll) SelectedReport includes Folders");
                AssertEqual(1, preDlg.SelectedReport.Files.Count, "ResidualDialog(PreCheckAll) SelectedReport includes Files");
                AssertEqual(1, preDlg.SelectedReport.RegistryKeys.Count, "ResidualDialog(PreCheckAll) SelectedReport includes RegistryKeys");
                AssertEqual(1, preDlg.SelectedReport.RegistryValues.Count, "ResidualDialog(PreCheckAll) SelectedReport includes RegistryValues");
                AssertEqual(1, preDlg.SelectedReport.Shortcuts.Count, "ResidualDialog(PreCheckAll) SelectedReport includes Shortcuts");
                AssertEqual(false, preDlg.PermanentDelete, "ResidualDialog(PreCheckAll) defaults PermanentDelete to false");
                AssertEqual(AutoScaleMode.Dpi, preDlg.AutoScaleMode, "ResidualDialog uses AutoScaleMode.Dpi");
                AssertEqual(new SizeF(96f, 96f), preDlg.AutoScaleDimensions, "ResidualDialog sets AutoScaleDimensions to 96x96");
                AssertEqual(false, preDlg.SubtitleLabel.UseMnemonic, "ResidualDialog SubtitleLabel disables UseMnemonic");

                preDlg.SetAllChecked(false);
                AssertEqual(0, CountCheckedTreeNodes(preDlg.ResidualTree.Nodes), "ResidualDialog.SetAllChecked(false) unchecks all nodes");
                AssertEqual(0, preDlg.SelectedReport.RegistryKeys.Count, "ResidualDialog.SetAllChecked(false) clears SelectedReport");

                preDlg.SetAllChecked(true);
                AssertEqual(6, CountCheckedLeafNodes(preDlg.ResidualTree.Nodes), "ResidualDialog.SetAllChecked(true) re-checks all residual nodes");
            }

            ResidualReport sparseReport = new ResidualReport();
            sparseReport.Services.Add("ValidSvc");
            sparseReport.Services.Add("   ");
            using (ResidualDialog sparseDlg = new ResidualDialog(sampleApp, sparseReport, ResidualPolicy.PreCheckAll, 0, Theme.Light))
            {
                AssertEqual("Services (1)", sparseDlg.ResidualTree.Nodes[0].Text, "ResidualDialog group node label uses actual non-empty node count");
            }

            using (KasperskyAuthDialog klDlg = new KasperskyAuthDialog("Kaspersky Endpoint Security & Agent (Long Multi-Line Verification Title)", Theme.Light))
            {
                AssertEqual("", klDlg.KasperskyLogin, "KasperskyAuthDialog initializes empty login");
                AssertEqual("", klDlg.KasperskyPassword, "KasperskyAuthDialog initializes empty password");
                AssertTrue(klDlg.AcceptButton != null && klDlg.CancelButton != null, "KasperskyAuthDialog configures AcceptButton and CancelButton");
                AssertEqual(AutoScaleMode.Dpi, klDlg.AutoScaleMode, "KasperskyAuthDialog uses AutoScaleMode.Dpi");
                AssertEqual(new SizeF(96f, 96f), klDlg.AutoScaleDimensions, "KasperskyAuthDialog sets AutoScaleDimensions to 96x96");
                AssertEqual(true, klDlg.AutoSize, "KasperskyAuthDialog enables AutoSize");
                AssertEqual(false, klDlg.TitleLabel.UseMnemonic, "KasperskyAuthDialog TitleLabel disables UseMnemonic");
            }

            AppEntry klMsiApp = new AppEntry
            {
                DisplayName = "Kaspersky Endpoint Security for Windows",
                Vendor = VendorKind.Kaspersky,
                IsOrphan = false,
                UninstallString = "MsiExec.exe /I{C3CCF7FB-0F9D-453C-B061-6A388FEAF6A5}"
            };
            AssertEqual(true, MainForm.ShouldPromptKasperskyAuth(klMsiApp), "ShouldPromptKasperskyAuth returns true for non-orphan Kaspersky msiexec");
            klMsiApp.IsOrphan = true;
            AssertEqual(false, MainForm.ShouldPromptKasperskyAuth(klMsiApp), "ShouldPromptKasperskyAuth returns false for orphan Kaspersky");

            AssertEqual(true, MainForm.MatchesFilter(klMsiApp, "endpoint"), "MatchesFilter matches DisplayName case-insensitively");
            AssertEqual(false, MainForm.MatchesFilter(klMsiApp, "forticlient"), "MatchesFilter returns false when query does not match");

            using (TextBox wrappedInput = new TextBox())
            using (Panel inputBox = Theme.WrapWithBorder(wrappedInput, true))
            {
                wrappedInput.BorderStyle = BorderStyle.None;
                AssertTrue(inputBox.Height > 0 && inputBox.Height <= 44, "Theme.WrapWithBorder sizes single-line input panel compactly (" + inputBox.Height + "px)");
            }

            using (MainForm form = new MainForm(false))
            {
                AssertEqual(AutoScaleMode.Dpi, form.AutoScaleMode, "MainForm uses AutoScaleMode.Dpi");
                AssertEqual(new SizeF(96f, 96f), form.AutoScaleDimensions, "MainForm sets AutoScaleDimensions to 96x96");
                AssertEqual(new Size(760, 520), form.MinimumSize, "MainForm sets MinimumSize 760x520");
                AssertEqual(Theme.Light.Background, form.BackColor, "MainForm starts in Light theme");
                AssertEqual(false, form.UninstallButton.UseMnemonic, "MainForm Uninstall & Clean button disables UseMnemonic");
                AssertEqual(false, form.DetailNameLabel.UseMnemonic, "MainForm DetailNameLabel disables UseMnemonic");
                AssertEqual(false, form.DetailMetaLabel.UseMnemonic, "MainForm DetailMetaLabel disables UseMnemonic");
                AssertEqual(true, form.DetailNameLabel.AutoEllipsis, "MainForm DetailNameLabel enables AutoEllipsis");
                AssertEqual(true, form.DetailMetaLabel.AutoEllipsis, "MainForm DetailMetaLabel enables AutoEllipsis");

                form.Opacity = 0;
                form.ShowInTaskbar = false;
                form.StartPosition = FormStartPosition.Manual;
                form.Location = new Point(-32000, -32000);
                form.Show();
                Application.DoEvents();

                List<AppEntry> sampleList = new List<AppEntry>();
                sampleList.Add(new AppEntry { DisplayName = "Foo & Bar", Publisher = "AT&T Inc.", DisplayVersion = "1.0" });
                form.BeginListLoading();
                AssertEqual(true, form.LoadingPanel.Visible, "MainForm BeginListLoading shows LoadingPanel");
                form.CompleteRefreshApps(sampleList, null);
                AssertEqual(false, form.LoadingPanel.Visible, "MainForm CompleteRefreshApps(success) hides LoadingPanel");
                AssertEqual(true, form.AppListView.Visible, "MainForm CompleteRefreshApps(success) shows AppListView");
                AssertEqual("Foo & Bar", form.DetailNameLabel.Text, "MainForm preserves & in DetailNameLabel");
                AssertEqual(true, form.AppListView.Items[0].Focused, "MainForm CompleteRefreshApps(success) focuses first item");

                form.BeginListLoading();
                form.CompleteRefreshApps(null, new InvalidOperationException("Simulasi gagal scan"));
                AssertEqual(false, form.LoadingPanel.Visible, "MainForm CompleteRefreshApps(error) hides LoadingPanel");
                AssertEqual(false, form.AppListView.Visible, "MainForm CompleteRefreshApps(error) hides AppListView");
                AssertEqual(true, form.EmptyPanel.Visible, "MainForm CompleteRefreshApps(error) shows EmptyPanel");
                AssertEqual(true, form.RefreshEmptyButton.Visible, "MainForm CompleteRefreshApps(error) shows RefreshEmptyButton");
                AssertEqual(true, form.ErrorBannerPanel.Visible, "MainForm CompleteRefreshApps(error) shows ErrorBannerPanel");
                AssertEqual(false, form.UninstallButton.Enabled, "MainForm CompleteRefreshApps(error) disables UninstallButton");
                AssertEqual("Belum ada aplikasi dipilih", form.DetailNameLabel.Text, "MainForm CompleteRefreshApps(error) resets DetailNameLabel");

                form.BeginListLoading(true);
                AssertEqual(true, form.ErrorBannerPanel.Visible, "MainForm BeginListLoading(true) preserves ErrorBannerPanel");
                form.CompleteRefreshApps(sampleList, null);
                AssertEqual(true, form.ErrorBannerPanel.Visible, "MainForm CompleteRefreshApps preserves ErrorBannerPanel when BeginListLoading(true)");

                form.Close();
            }
        }

        [STAThread]
        public static int Main(string[] args)
        {
            TestSafetyGuards();
            TestAppScanner();
            TestResidualScanner();
            TestUninstallRunner();
            TestCleanerExecutor();
            TestThemeAndDialogs();

            Console.WriteLine();
            Console.WriteLine("Test Summary: " + _passed + " passed, " + _failed + " failed.");
            return _failed > 0 ? 1 : 0;
        }
    }
}
