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
            string sysDir = Environment.GetFolderPath(Environment.SpecialFolder.System);
            string sysX86Dir = Environment.GetFolderPath(Environment.SpecialFolder.SystemX86);
            string[] protectedTrees = new string[]
            {
                sysDir,
                sysX86Dir,
                string.IsNullOrEmpty(sysDir) ? string.Empty : Path.Combine(sysDir, "drivers"),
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

            string rawTemp = Path.GetTempPath();
            if (!string.IsNullOrWhiteSpace(rawTemp))
            {
                string tempRoot = Path.GetFullPath(rawTemp).TrimEnd('\\');
                if (string.Equals(full, tempRoot, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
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

            RegistryHive unusedHive;
            string shortHive;
            if (!TryMapHive(head, out unusedHive, out shortHive))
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
            string head = slashIdx >= 0 ? trimmed.Substring(0, slashIdx) : trimmed;
            string rest = slashIdx >= 0 ? trimmed.Substring(slashIdx + 1).TrimStart('\\') : string.Empty;

            string unusedPrefix;
            if (!TryMapHive(head, out hive, out unusedPrefix))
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
            if (!TryParseRegistryPath(path, out hive, out subKey))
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

        internal static string NormalizeAppText(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return string.Empty;
            }
            return Regex.Replace(text, @"[\u00A0\s]+", " ").Trim();
        }

        internal static VendorKind DetectVendorKind(string displayName, string publisher)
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

        private static bool TryMapHive(string head, out RegistryHive hive, out string shortPrefix)
        {
            string clean = (head ?? string.Empty).TrimEnd(':');
            if (string.Equals(clean, "HKLM", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(clean, "HKEY_LOCAL_MACHINE", StringComparison.OrdinalIgnoreCase))
            {
                hive = RegistryHive.LocalMachine;
                shortPrefix = "HKLM:";
                return true;
            }
            if (string.Equals(clean, "HKCU", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(clean, "HKEY_CURRENT_USER", StringComparison.OrdinalIgnoreCase))
            {
                hive = RegistryHive.CurrentUser;
                shortPrefix = "HKCU:";
                return true;
            }
            if (string.Equals(clean, "HKCR", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(clean, "HKEY_CLASSES_ROOT", StringComparison.OrdinalIgnoreCase))
            {
                hive = RegistryHive.ClassesRoot;
                shortPrefix = "HKCR:";
                return true;
            }
            if (string.Equals(clean, "HKU", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(clean, "HKEY_USERS", StringComparison.OrdinalIgnoreCase))
            {
                hive = RegistryHive.Users;
                shortPrefix = "HKU:";
                return true;
            }
            if (string.Equals(clean, "HKCC", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(clean, "HKEY_CURRENT_CONFIG", StringComparison.OrdinalIgnoreCase))
            {
                hive = RegistryHive.CurrentConfig;
                shortPrefix = "HKCC:";
                return true;
            }

            hive = RegistryHive.LocalMachine;
            shortPrefix = null;
            return false;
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
