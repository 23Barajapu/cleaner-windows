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

        public static int Main(string[] args)
        {
            TestSafetyGuards();

            Console.WriteLine();
            Console.WriteLine("Test Summary: " + _passed + " passed, " + _failed + " failed.");
            return _failed > 0 ? 1 : 0;
        }
    }
}
