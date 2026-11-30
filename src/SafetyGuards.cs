using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace CleanerWindows
{
    public static class SafetyGuards
    {
        private static readonly HashSet<string> ProtectedRegLeaves = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Microsoft",
            "Windows",
            "CurrentVersion",
            "Classes",
            "Services",
            "Uninstall",
            "Products",
            "Features",
            "Run",
            "RunOnce",
            "App Paths",
            "Applications",
            "EventLog",
            "Application",
            "System",
            "Explorer",
            "StartupApproved",
            "SharedDLLs",
            "FirewallRules",
            "MuiCache",
            "Policies",
            "WOW6432Node",
            "Software"
        };

        private static readonly Regex PackedGuidRegex = new Regex(
            @"\{([0-9A-Fa-f]{8})-([0-9A-Fa-f]{4})-([0-9A-Fa-f]{4})-([0-9A-Fa-f]{4})-([0-9A-Fa-f]{12})\}",
            RegexOptions.Compiled
        );

        public static bool IsSafeFolderPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return false;
            }

            string full;
            try
            {
                string trimmed = path.Trim().Replace('/', '\\');
                if (!IsFullyQualifiedPath(trimmed))
                {
                    return false;
                }
                full = Path.GetFullPath(trimmed).TrimEnd('\\');
            }
            catch
            {
                return false;
            }

            // Block drive roots like "C:" (from "C:\") or UNC roots.
            if (full.Length <= 2 && full.EndsWith(":", StringComparison.Ordinal))
            {
                return false;
            }
            string root = Path.GetPathRoot(full);
            if (string.IsNullOrEmpty(root) || string.Equals(full, root.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            // Block standard top-level OS directories on any drive letter.
            string[] drivePrefixes = new string[]
            {
                root.TrimEnd('\\') + "\\Windows",
                root.TrimEnd('\\') + "\\Program Files",
                root.TrimEnd('\\') + "\\Program Files (x86)",
                root.TrimEnd('\\') + "\\ProgramData",
                root.TrimEnd('\\') + "\\Users"
            };
            foreach (string protectedRoot in drivePrefixes)
            {
                if (string.Equals(full, protectedRoot, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }

            // Block System32, SysWOW64, Drivers, and WinSxS (exact and any descendant).
            string[] protectedTrees = new string[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.System),
                Environment.GetFolderPath(Environment.SpecialFolder.SystemX86),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "drivers"),
                root.TrimEnd('\\') + "\\Windows\\System32",
                root.TrimEnd('\\') + "\\Windows\\SysWOW64",
                root.TrimEnd('\\') + "\\Windows\\System32\\drivers",
                root.TrimEnd('\\') + "\\Windows\\Drivers",
                root.TrimEnd('\\') + "\\Windows\\WinSxS"
            };
            foreach (string tree in protectedTrees)
            {
                if (IsSameOrSubPath(full, tree))
                {
                    return false;
                }
            }

            // Block exact special folders (user profile, AppData, LocalAppData, CommonProgramFiles, etc.).
            Environment.SpecialFolder[] exactSpecials = new Environment.SpecialFolder[]
            {
                Environment.SpecialFolder.Windows,
                Environment.SpecialFolder.ProgramFiles,
                Environment.SpecialFolder.ProgramFilesX86,
                Environment.SpecialFolder.CommonProgramFiles,
                Environment.SpecialFolder.CommonProgramFilesX86,
                Environment.SpecialFolder.CommonApplicationData,
                Environment.SpecialFolder.UserProfile,
                Environment.SpecialFolder.ApplicationData,
                Environment.SpecialFolder.LocalApplicationData,
                Environment.SpecialFolder.Desktop,
                Environment.SpecialFolder.DesktopDirectory,
                Environment.SpecialFolder.CommonDesktopDirectory,
                Environment.SpecialFolder.StartMenu,
                Environment.SpecialFolder.Programs,
                Environment.SpecialFolder.CommonPrograms
            };
            foreach (Environment.SpecialFolder sf in exactSpecials)
            {
                string specialPath = Environment.GetFolderPath(sf);
                if (!string.IsNullOrEmpty(specialPath) &&
                    string.Equals(full, specialPath.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }

            string tempRoot = Path.GetTempPath().TrimEnd('\\');
            if (string.Equals(full, tempRoot, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            return true;
        }

        private static bool IsFullyQualifiedPath(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return false;
            }

            if (path.StartsWith("\\\\", StringComparison.Ordinal))
            {
                return path.Length > 2;
            }

            if (path.Length >= 3 &&
                ((path[0] >= 'A' && path[0] <= 'Z') || (path[0] >= 'a' && path[0] <= 'z')) &&
                path[1] == ':' &&
                path[2] == '\\')
            {
                return true;
            }

            return false;
        }

        private static bool IsSameOrSubPath(string candidate, string parent)
        {
            if (string.IsNullOrEmpty(parent))
            {
                return false;
            }
            string normParent = parent.TrimEnd('\\');
            if (string.Equals(candidate, normParent, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            return candidate.StartsWith(normParent + "\\", StringComparison.OrdinalIgnoreCase);
        }

        private static string StripRegistryPrefixAndTrim(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return string.Empty;
            }

            string trimmed = path.Trim();
            const string psPrefix = "Microsoft.PowerShell.Core\\Registry::";
            if (trimmed.StartsWith(psPrefix, StringComparison.OrdinalIgnoreCase))
            {
                trimmed = trimmed.Substring(psPrefix.Length);
            }

            return trimmed.TrimEnd('\\');
        }

        public static string NormalizeRegistryPath(string path)
        {
            string trimmed = StripRegistryPrefixAndTrim(path);
            if (trimmed.Length == 0)
            {
                return string.Empty;
            }

            int slashIdx = trimmed.IndexOf('\\');
            string head = slashIdx >= 0 ? trimmed.Substring(0, slashIdx) : trimmed;
            string rest = slashIdx >= 0 ? trimmed.Substring(slashIdx + 1).TrimStart('\\') : string.Empty;

            string shortHive = MapHiveToShortPrefix(head);
            if (shortHive == null)
            {
                return trimmed;
            }

            return string.IsNullOrEmpty(rest) ? shortHive : (shortHive + "\\" + rest);
        }

        public static bool TryParseRegistryPath(string path, out RegistryHive hive, out string subKey)
        {
            hive = RegistryHive.LocalMachine;
            subKey = string.Empty;

            string trimmed = StripRegistryPrefixAndTrim(path);
            if (trimmed.Length == 0)
            {
                return false;
            }

            int slashIdx = trimmed.IndexOf('\\');
            string head = (slashIdx >= 0 ? trimmed.Substring(0, slashIdx) : trimmed).TrimEnd(':');
            string rest = slashIdx >= 0 ? trimmed.Substring(slashIdx + 1).TrimStart('\\') : string.Empty;

            if (string.Equals(head, "HKLM", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(head, "HKEY_LOCAL_MACHINE", StringComparison.OrdinalIgnoreCase))
            {
                hive = RegistryHive.LocalMachine;
            }
            else if (string.Equals(head, "HKCU", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(head, "HKEY_CURRENT_USER", StringComparison.OrdinalIgnoreCase))
            {
                hive = RegistryHive.CurrentUser;
            }
            else if (string.Equals(head, "HKCR", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(head, "HKEY_CLASSES_ROOT", StringComparison.OrdinalIgnoreCase))
            {
                hive = RegistryHive.ClassesRoot;
            }
            else if (string.Equals(head, "HKU", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(head, "HKEY_USERS", StringComparison.OrdinalIgnoreCase))
            {
                hive = RegistryHive.Users;
            }
            else if (string.Equals(head, "HKCC", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(head, "HKEY_CURRENT_CONFIG", StringComparison.OrdinalIgnoreCase))
            {
                hive = RegistryHive.CurrentConfig;
            }
            else
            {
                return false;
            }

            subKey = rest;
            return true;
        }

        public static bool IsSafeRegistryKey(string path)
        {
            RegistryHive hive;
            string subKey;
            if (!TryParseRegistryPath(path, out hive, out subKey))
            {
                return false;
            }

            if (hive != RegistryHive.LocalMachine && hive != RegistryHive.CurrentUser)
            {
                return false;
            }

            if (string.IsNullOrWhiteSpace(subKey))
            {
                return false;
            }

            string[] parts = subKey.Split(new char[] { '\\' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2)
            {
                return false;
            }

            string leaf = parts[parts.Length - 1];
            if (ProtectedRegLeaves.Contains(leaf))
            {
                return false;
            }

            return true;
        }

        public static string ConvertGuidToPacked(string guid)
        {
            if (string.IsNullOrWhiteSpace(guid))
            {
                return null;
            }

            Match match = PackedGuidRegex.Match(guid);
            if (!match.Success)
            {
                return null;
            }

            StringBuilder sb = new StringBuilder(32);
            AppendReversed(sb, match.Groups[1].Value);
            AppendReversed(sb, match.Groups[2].Value);
            AppendReversed(sb, match.Groups[3].Value);
            AppendSwappedPairs(sb, match.Groups[4].Value);
            AppendSwappedPairs(sb, match.Groups[5].Value);
            return sb.ToString().ToUpperInvariant();
        }

        public static HashSet<string> GetClassFilterNames()
        {
            HashSet<string> filters = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                using (RegistryKey classRoot = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class", false))
                {
                    if (classRoot == null)
                    {
                        return filters;
                    }

                    string[] subKeyNames = classRoot.GetSubKeyNames();
                    foreach (string subName in subKeyNames)
                    {
                        try
                        {
                            using (RegistryKey subKey = classRoot.OpenSubKey(subName, false))
                            {
                                if (subKey == null)
                                {
                                    continue;
                                }
                                CollectFilterValues(subKey.GetValue("UpperFilters"), filters);
                                CollectFilterValues(subKey.GetValue("LowerFilters"), filters);
                            }
                        }
                        catch
                        {
                            // Skip inaccessible device class keys safely.
                        }
                    }
                }
            }
            catch
            {
                // Return collected filters without throwing if Control\Class is inaccessible.
            }

            return filters;
        }

        private static void CollectFilterValues(object rawValue, HashSet<string> filters)
        {
            if (rawValue == null)
            {
                return;
            }

            string[] multi = rawValue as string[];
            if (multi != null)
            {
                foreach (string item in multi)
                {
                    if (!string.IsNullOrWhiteSpace(item))
                    {
                        filters.Add(item.Trim());
                    }
                }
                return;
            }

            string single = rawValue as string;
            if (!string.IsNullOrWhiteSpace(single))
            {
                filters.Add(single.Trim());
            }
        }

        private static readonly Regex KasperskyDriverImageRegex = new Regex(
            @"Kaspersky|KES|KLIF|klbackup|klflt|klhk|klim6|klpd|klpnp|klupd|kltap|klkbd|klmou|kldisk|klelam|klgse|klids|klwtp",
            RegexOptions.IgnoreCase | RegexOptions.Compiled
        );

        public static bool IsProtectedActiveKasperskyDriver(string serviceName)
        {
            if (string.IsNullOrWhiteSpace(serviceName))
            {
                return false;
            }

            string trimmed = serviceName.Trim();
            if (!Regex.IsMatch(trimmed, @"^kl", RegexOptions.IgnoreCase))
            {
                return false;
            }

            try
            {
                using (RegistryKey baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (RegistryKey props = baseKey.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + trimmed, false))
                {
                    if (props == null)
                    {
                        return false;
                    }

                    object rawImg = props.GetValue("ImagePath", null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                    string img = rawImg != null ? Convert.ToString(rawImg) : string.Empty;

                    object rawType = props.GetValue("Type");
                    long svcType = 0;
                    if (rawType != null)
                    {
                        long.TryParse(Convert.ToString(rawType), out svcType);
                    }

                    return IsProtectedActiveKasperskyDriver(trimmed, img, svcType);
                }
            }
            catch
            {
                // Fail safe: treat inaccessible kl* driver service entries (e.g. Self-Defense protected) as active.
                return true;
            }
        }

        internal static bool IsKasperskyDriverImagePath(string imagePath)
        {
            return !string.IsNullOrWhiteSpace(imagePath) && KasperskyDriverImageRegex.IsMatch(imagePath);
        }

        internal static bool IsProtectedActiveKasperskyDriver(string serviceName, string imagePath, long serviceType)
        {
            if (string.IsNullOrWhiteSpace(serviceName) ||
                !Regex.IsMatch(serviceName.Trim(), @"^kl", RegexOptions.IgnoreCase))
            {
                return false;
            }

            if (serviceType != 1 && serviceType != 2)
            {
                return false;
            }

            if (!IsKasperskyDriverImagePath(imagePath))
            {
                return false;
            }

            string winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            string resolved = imagePath.Trim();
            resolved = Regex.Replace(resolved, @"^""([^""]+)"".*$", "$1");
            resolved = Regex.Replace(resolved, @"^\\\?\?\\", string.Empty, RegexOptions.IgnoreCase);
            resolved = Regex.Replace(resolved, @"^\\SystemRoot\\", winDir + "\\", RegexOptions.IgnoreCase);
            resolved = Regex.Replace(resolved, @"^system32\\", winDir + "\\System32\\", RegexOptions.IgnoreCase).Trim();
            resolved = Environment.ExpandEnvironmentVariables(resolved);

            if (string.IsNullOrEmpty(resolved))
            {
                return false;
            }

            try
            {
                return File.Exists(resolved);
            }
            catch
            {
                return false;
            }
        }

        private static string MapHiveToShortPrefix(string head)
        {
            string clean = head.TrimEnd(':');
            if (string.Equals(clean, "HKLM", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(clean, "HKEY_LOCAL_MACHINE", StringComparison.OrdinalIgnoreCase))
            {
                return "HKLM:";
            }
            if (string.Equals(clean, "HKCU", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(clean, "HKEY_CURRENT_USER", StringComparison.OrdinalIgnoreCase))
            {
                return "HKCU:";
            }
            if (string.Equals(clean, "HKCR", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(clean, "HKEY_CLASSES_ROOT", StringComparison.OrdinalIgnoreCase))
            {
                return "HKCR:";
            }
            if (string.Equals(clean, "HKU", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(clean, "HKEY_USERS", StringComparison.OrdinalIgnoreCase))
            {
                return "HKU:";
            }
            if (string.Equals(clean, "HKCC", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(clean, "HKEY_CURRENT_CONFIG", StringComparison.OrdinalIgnoreCase))
            {
                return "HKCC:";
            }
            return null;
        }

        private static void AppendReversed(StringBuilder sb, string value)
        {
            for (int i = value.Length - 1; i >= 0; i--)
            {
                sb.Append(value[i]);
            }
        }

        private static void AppendSwappedPairs(StringBuilder sb, string value)
        {
            for (int i = 0; i + 1 < value.Length; i += 2)
            {
                sb.Append(value[i + 1]);
                sb.Append(value[i]);
            }
        }
    }
}
