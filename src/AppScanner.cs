using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace CleanerWindows
{
    public static class AppScanner
    {
        private static readonly string[] UninstallRoots = new string[]
        {
            @"HKLM:\Software\Microsoft\Windows\CurrentVersion\Uninstall",
            @"HKLM:\Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall",
            @"HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall"
        };

        private sealed class OrphanSpec
        {
            public VendorKind Vendor { get; set; }
            public string DisplayName { get; set; }
            public string Publisher { get; set; }
            public string FolderName { get; set; }
            public string RegistryName { get; set; }
        }

        private static readonly OrphanSpec[] OrphanSpecs = new OrphanSpec[]
        {
            new OrphanSpec
            {
                Vendor = VendorKind.Fortinet,
                DisplayName = "Fortinet / FortiClient [Sisa Terdeteksi]",
                Publisher = "Fortinet Inc.",
                FolderName = "Fortinet",
                RegistryName = "Fortinet"
            },
            new OrphanSpec
            {
                Vendor = VendorKind.Kaspersky,
                DisplayName = "Kaspersky [Sisa Terdeteksi]",
                Publisher = "AO Kaspersky Lab",
                FolderName = "Kaspersky Lab",
                RegistryName = "KasperskyLab"
            }
        };

        public static string NormalizeAppText(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return string.Empty;
            }
            return Regex.Replace(text, @"[\u00A0\s]+", " ").Trim();
        }

        public static VendorKind GetAppVendorKind(string displayName, string publisher)
        {
            string haystack = (displayName ?? string.Empty) + " " + (publisher ?? string.Empty);
            if (Regex.IsMatch(haystack, @"FortiClient|Fortinet", RegexOptions.IgnoreCase))
            {
                return VendorKind.Fortinet;
            }
            if (Regex.IsMatch(haystack, @"Kaspersky", RegexOptions.IgnoreCase))
            {
                if (Regex.IsMatch(haystack, @"Network\s*Agent|klnagent", RegexOptions.IgnoreCase))
                {
                    return VendorKind.KasperskyAgent;
                }
                return VendorKind.Kaspersky;
            }
            return VendorKind.None;
        }

        public static List<AppEntry> GetInstalledApps()
        {
            List<AppEntry> apps = new List<AppEntry>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (string rootPath in UninstallRoots)
            {
                ScanUninstallRoot(rootPath, apps, seen);
            }

            AppendOrphanVendorApps(apps);

            apps.Sort(delegate(AppEntry a, AppEntry b)
            {
                return string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase);
            });

            return apps;
        }

        private static void ScanUninstallRoot(string rootPath, List<AppEntry> apps, HashSet<string> seen)
        {
            try
            {
                using (RegistryKey rootKey = OpenRegistryKey(rootPath))
                {
                    if (rootKey == null)
                    {
                        return;
                    }

                    string[] subNames = rootKey.GetSubKeyNames();
                    foreach (string subName in subNames)
                    {
                        try
                        {
                            using (RegistryKey subKey = rootKey.OpenSubKey(subName, false))
                            {
                                if (subKey == null)
                                {
                                    continue;
                                }

                                AppEntry entry = TryBuildAppEntry(subKey, rootPath + "\\" + subName, seen);
                                if (entry != null)
                                {
                                    apps.Add(entry);
                                }
                            }
                        }
                        catch
                        {
                            // Skip inaccessible uninstall subkeys safely.
                        }
                    }
                }
            }
            catch
            {
                // Skip inaccessible uninstall roots safely.
            }
        }

        private static AppEntry TryBuildAppEntry(RegistryKey subKey, string registryPath, HashSet<string> seen)
        {
            string name = NormalizeAppText(GetRegistryString(subKey, "DisplayName"));
            if (string.IsNullOrWhiteSpace(name))
            {
                return null;
            }

            if (GetRegistryInt64(subKey, "SystemComponent") == 1)
            {
                return null;
            }

            string parentKeyName = GetRegistryString(subKey, "ParentKeyName");
            if (!string.IsNullOrEmpty(parentKeyName))
            {
                return null;
            }

            string uninst = GetRegistryString(subKey, "UninstallString");
            string quiet = GetRegistryString(subKey, "QuietUninstallString");
            if (string.IsNullOrWhiteSpace(uninst) && string.IsNullOrWhiteSpace(quiet))
            {
                return null;
            }

            string ver = GetRegistryString(subKey, "DisplayVersion");
            string dedupKey = name + "|" + ver;
            if (!seen.Add(dedupKey))
            {
                return null;
            }

            string publisher = NormalizeAppText(GetRegistryString(subKey, "Publisher"));
            return new AppEntry
            {
                DisplayName = name,
                DisplayVersion = ver,
                Publisher = publisher,
                InstallLocation = GetRegistryString(subKey, "InstallLocation").Trim(),
                UninstallString = uninst,
                QuietUninstallString = quiet,
                EstimatedSizeKB = GetRegistryInt64(subKey, "EstimatedSize"),
                RegistryPath = registryPath,
                IsOrphan = false,
                Vendor = GetAppVendorKind(name, publisher)
            };
        }

        private static void AppendOrphanVendorApps(List<AppEntry> apps)
        {
            string pf64 = GetProgramFiles64();
            string pf86 = GetProgramFilesX86();
            string pData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);

            foreach (OrphanSpec spec in OrphanSpecs)
            {
                if (HasInstalledVendor(apps, spec.Vendor))
                {
                    continue;
                }

                string foundPath = FindFirstExistingDirectory(new string[]
                {
                    SafeCombine(pf64, spec.FolderName),
                    SafeCombine(pf86, spec.FolderName),
                    SafeCombine(pData, spec.FolderName)
                });

                bool foundReg = AnyRegistryKeyExists(new string[]
                {
                    @"HKLM:\SOFTWARE\" + spec.RegistryName,
                    @"HKLM:\SOFTWARE\WOW6432Node\" + spec.RegistryName,
                    @"HKCU:\SOFTWARE\" + spec.RegistryName
                });

                bool foundSvc = ResidualScanner.GetVendorServices(spec.Vendor).Count > 0;

                if (!string.IsNullOrEmpty(foundPath) || foundReg || foundSvc)
                {
                    apps.Add(new AppEntry
                    {
                        DisplayName = spec.DisplayName,
                        DisplayVersion = "-",
                        Publisher = spec.Publisher,
                        InstallLocation = foundPath ?? string.Empty,
                        UninstallString = string.Empty,
                        QuietUninstallString = string.Empty,
                        EstimatedSizeKB = 0,
                        RegistryPath = string.Empty,
                        IsOrphan = true,
                        Vendor = spec.Vendor
                    });
                }
            }
        }

        private static bool HasInstalledVendor(List<AppEntry> apps, VendorKind targetVendor)
        {
            foreach (AppEntry app in apps)
            {
                if (targetVendor == VendorKind.Kaspersky)
                {
                    if (app.Vendor == VendorKind.Kaspersky || app.Vendor == VendorKind.KasperskyAgent)
                    {
                        return true;
                    }
                }
                else if (app.Vendor == targetVendor)
                {
                    return true;
                }
            }
            return false;
        }

        private static string FindFirstExistingDirectory(string[] candidates)
        {
            foreach (string path in candidates)
            {
                if (!string.IsNullOrEmpty(path))
                {
                    try
                    {
                        if (Directory.Exists(path))
                        {
                            return path;
                        }
                    }
                    catch
                    {
                        // Ignore malformed or inaccessible directory candidates.
                    }
                }
            }
            return null;
        }

        private static bool AnyRegistryKeyExists(string[] regPaths)
        {
            foreach (string regPath in regPaths)
            {
                if (RegistryKeyExists(regPath))
                {
                    return true;
                }
            }
            return false;
        }

        internal static bool RegistryKeyExists(string path)
        {
            try
            {
                using (RegistryKey key = OpenRegistryKey(path))
                {
                    return key != null;
                }
            }
            catch
            {
                return false;
            }
        }

        internal static RegistryKey OpenRegistryKey(string path)
        {
            RegistryHive hive;
            string subKey;
            if (!SafetyGuards.TryParseRegistryPath(path, out hive, out subKey))
            {
                return null;
            }

            RegistryView view = hive == RegistryHive.LocalMachine ? RegistryView.Registry64 : RegistryView.Default;
            if (string.IsNullOrEmpty(subKey))
            {
                return RegistryKey.OpenBaseKey(hive, view);
            }

            using (RegistryKey baseKey = RegistryKey.OpenBaseKey(hive, view))
            {
                return baseKey.OpenSubKey(subKey, false);
            }
        }

        internal static string GetRegistryString(RegistryKey key, string valueName)
        {
            if (key == null)
            {
                return string.Empty;
            }
            try
            {
                object val = key.GetValue(valueName);
                return val != null ? Convert.ToString(val) : string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }

        internal static long GetRegistryInt64(RegistryKey key, string valueName)
        {
            if (key == null)
            {
                return 0;
            }
            try
            {
                object val = key.GetValue(valueName);
                if (val == null)
                {
                    return 0;
                }
                if (val is int)
                {
                    return (int)val;
                }
                if (val is long)
                {
                    return (long)val;
                }
                long parsed;
                if (long.TryParse(Convert.ToString(val), out parsed))
                {
                    return parsed;
                }
            }
            catch
            {
                return 0;
            }
            return 0;
        }

        internal static string GetProgramFiles64()
        {
            string p64 = Environment.GetEnvironmentVariable("ProgramW6432");
            if (!string.IsNullOrEmpty(p64))
            {
                return p64;
            }
            return Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        }

        internal static string GetProgramFilesX86()
        {
            string p86 = Environment.GetEnvironmentVariable("ProgramFiles(x86)");
            if (!string.IsNullOrEmpty(p86))
            {
                return p86;
            }
            return Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        }

        internal static string SafeCombine(string baseDir, string child)
        {
            if (string.IsNullOrEmpty(baseDir) || string.IsNullOrEmpty(child))
            {
                return string.Empty;
            }
            try
            {
                return Path.Combine(baseDir, child);
            }
            catch
            {
                return string.Empty;
            }
        }
    }
}
