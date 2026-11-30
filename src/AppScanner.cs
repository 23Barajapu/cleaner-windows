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
            return SafetyGuards.NormalizeAppText(text);
        }

        public static VendorKind GetAppVendorKind(string displayName, string publisher)
        {
            return SafetyGuards.DetectVendorKind(displayName, publisher);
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
                using (RegistryKey rootKey = SafetyGuards.OpenRegistryKey(rootPath))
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
            string name = NormalizeAppText(SafetyGuards.GetRegistryString(subKey, "DisplayName"));
            if (string.IsNullOrWhiteSpace(name))
            {
                return null;
            }

            if (SafetyGuards.GetRegistryInt64(subKey, "SystemComponent") == 1)
            {
                return null;
            }

            string parentKeyName = SafetyGuards.GetRegistryString(subKey, "ParentKeyName");
            if (!string.IsNullOrEmpty(parentKeyName))
            {
                return null;
            }

            string uninst = SafetyGuards.GetRegistryString(subKey, "UninstallString");
            string quiet = SafetyGuards.GetRegistryString(subKey, "QuietUninstallString");
            if (string.IsNullOrWhiteSpace(uninst) && string.IsNullOrWhiteSpace(quiet))
            {
                return null;
            }

            string ver = SafetyGuards.GetRegistryString(subKey, "DisplayVersion");
            string dedupKey = name + "|" + ver;
            if (!seen.Add(dedupKey))
            {
                return null;
            }

            string publisher = NormalizeAppText(SafetyGuards.GetRegistryString(subKey, "Publisher"));
            return new AppEntry
            {
                DisplayName = name,
                DisplayVersion = ver,
                Publisher = publisher,
                InstallLocation = SafetyGuards.GetRegistryString(subKey, "InstallLocation").Trim(),
                UninstallString = uninst,
                QuietUninstallString = quiet,
                EstimatedSizeKB = SafetyGuards.GetRegistryInt64(subKey, "EstimatedSize"),
                RegistryPath = registryPath,
                IsOrphan = false,
                Vendor = GetAppVendorKind(name, publisher)
            };
        }

        private static void AppendOrphanVendorApps(List<AppEntry> apps)
        {
            string pf64 = SafetyGuards.GetProgramFiles64();
            string pf86 = SafetyGuards.GetProgramFilesX86();
            string pData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);

            foreach (OrphanSpec spec in OrphanSpecs)
            {
                if (HasInstalledVendor(apps, spec.Vendor))
                {
                    continue;
                }

                string foundPath = FindFirstExistingDirectory(new string[]
                {
                    SafetyGuards.SafeCombine(pf64, spec.FolderName),
                    SafetyGuards.SafeCombine(pf86, spec.FolderName),
                    SafetyGuards.SafeCombine(pData, spec.FolderName)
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
                if (SafetyGuards.RegistryKeyExists(regPath))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
