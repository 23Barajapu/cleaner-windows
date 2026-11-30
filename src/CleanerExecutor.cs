using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.ServiceProcess;
using System.Text;
using Microsoft.VisualBasic.FileIO;
using Microsoft.Win32;

namespace CleanerWindows
{
    public static class CleanerExecutor
    {
        public static string FormatRegValueEntry(string name, object value, RegistryValueKind kind)
        {
            string prefix = string.IsNullOrEmpty(name)
                ? "@="
                : ("\"" + EscapeRegString(name) + "\"=");

            switch (kind)
            {
                case RegistryValueKind.String:
                    return prefix + "\"" + EscapeRegString(value != null ? Convert.ToString(value) : string.Empty) + "\"";

                case RegistryValueKind.DWord:
                    return prefix + "dword:" + ConvertToUInt32(value).ToString("x8");

                case RegistryValueKind.QWord:
                    return prefix + "hex(b):" + FormatHexBytes(BitConverter.GetBytes(ConvertToUInt64(value)));

                case RegistryValueKind.Binary:
                    byte[] binBytes = value as byte[];
                    return prefix + "hex:" + FormatHexBytes(binBytes ?? new byte[0]);

                case RegistryValueKind.ExpandString:
                    string expStr = value != null ? Convert.ToString(value) : string.Empty;
                    byte[] expBytes = Encoding.Unicode.GetBytes(expStr + "\0");
                    return prefix + "hex(2):" + FormatHexBytes(expBytes);

                case RegistryValueKind.MultiString:
                    return prefix + "hex(7):" + FormatHexBytes(EncodeMultiString(value));

                case RegistryValueKind.None:
                    byte[] noneBytes = value as byte[];
                    return prefix + "hex(0):" + FormatHexBytes(noneBytes ?? new byte[0]);

                default:
                    byte[] rawBytes = value as byte[];
                    if (rawBytes != null)
                    {
                        return prefix + "hex:" + FormatHexBytes(rawBytes);
                    }
                    return prefix + "\"" + EscapeRegString(value != null ? Convert.ToString(value) : string.Empty) + "\"";
            }
        }

        public static string ExportRegistryBackup(
            IEnumerable<string> regKeys,
            IEnumerable<RegistryValueItem> regValues,
            string backupDir)
        {
            if (string.IsNullOrWhiteSpace(backupDir))
            {
                throw new ArgumentException("Backup directory cannot be empty.", "backupDir");
            }

            Directory.CreateDirectory(backupDir);
            string backupFile = Path.Combine(backupDir, "backup.reg");
            string tempFile = Path.Combine(backupDir, "backup.reg.tmp");

            HashSet<string> exportedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            try
            {
                using (StreamWriter writer = new StreamWriter(tempFile, false, new UnicodeEncoding(false, true)))
                {
                    writer.WriteLine("Windows Registry Editor Version 5.00");
                    writer.WriteLine();

                    if (regKeys != null)
                    {
                        foreach (string regKeyPath in regKeys)
                        {
                            if (string.IsNullOrWhiteSpace(regKeyPath))
                            {
                                continue;
                            }

                            RegistryHive hive;
                            string subKey;
                            if (!SafetyGuards.TryParseRegistryPath(regKeyPath, out hive, out subKey))
                            {
                                continue;
                            }

                            using (RegistryKey key = OpenRegistryKey(hive, subKey, false))
                            {
                                if (key != null)
                                {
                                    ExportKeyRecursive(writer, hive, subKey, key, exportedKeys);
                                }
                            }
                        }
                    }

                    if (regValues != null)
                    {
                        ExportSelectedValues(writer, regValues, exportedKeys);
                    }
                }

                if (File.Exists(backupFile))
                {
                    File.Delete(backupFile);
                }
                File.Move(tempFile, backupFile);
            }
            catch
            {
                try
                {
                    if (File.Exists(tempFile))
                    {
                        File.Delete(tempFile);
                    }
                }
                catch
                {
                }
                throw;
            }

            return backupFile;
        }

        public static CleanupResult ExecuteCleanup(
            AppEntry app,
            ResidualReport selected,
            bool permanentDelete,
            string backupRootOverride = null)
        {
            return ExecuteCleanup(app, selected, permanentDelete, backupRootOverride, null, null);
        }

        internal static CleanupResult ExecuteCleanup(
            AppEntry app,
            ResidualReport selected,
            bool permanentDelete,
            string backupRootOverride,
            HashSet<string> classFilterOverride,
            Func<string, bool> protectedDriverOverride)
        {
            CleanupResult result = new CleanupResult();
            string backupDir = ResolveBackupDirectory(app, backupRootOverride);
            result.BackupDirectory = backupDir;

            if (selected == null)
            {
                return result;
            }

            // 1. Stop and delete selected services first so locked binaries can be removed.
            if (selected.Services != null)
            {
                HashSet<string> classFilters = classFilterOverride ?? SafetyGuards.GetClassFilterNames();
                Func<string, bool> isProtectedDriver = protectedDriverOverride ?? SafetyGuards.IsProtectedActiveKasperskyDriver;
                foreach (string svcName in selected.Services)
                {
                    if (string.IsNullOrWhiteSpace(svcName))
                    {
                        continue;
                    }
                    string trimmedSvc = svcName.Trim();
                    if (classFilters.Contains(trimmedSvc))
                    {
                        result.Failures.Add("Blocked class-filter service: " + trimmedSvc);
                        continue;
                    }
                    if (isProtectedDriver(trimmedSvc))
                    {
                        result.Failures.Add("Blocked active Kaspersky kernel driver service: " + trimmedSvc);
                        continue;
                    }
                    StopAndDeleteService(trimmedSvc, result);
                }
            }

            // 2. Delete selected files and shortcuts, re-checking IsSafeFolderPath right before each delete.
            if (selected.Files != null)
            {
                foreach (string filePath in selected.Files)
                {
                    DeleteFileSafe(filePath, permanentDelete, result);
                }
            }

            if (selected.Shortcuts != null)
            {
                foreach (string shortcutPath in selected.Shortcuts)
                {
                    DeleteFileSafe(shortcutPath, permanentDelete, result);
                }
            }

            // 3. Delete selected folders, re-checking IsSafeFolderPath right before each delete.
            if (selected.Folders != null)
            {
                foreach (string folderPath in selected.Folders)
                {
                    DeleteFolderSafe(folderPath, permanentDelete, result);
                }
            }

            // 4. Backup registry items first; abort ALL registry deletions if backup export fails.
            bool hasRegKeys = selected.RegistryKeys != null && selected.RegistryKeys.Count > 0;
            bool hasRegValues = selected.RegistryValues != null && selected.RegistryValues.Count > 0;
            if (hasRegKeys || hasRegValues)
            {
                try
                {
                    ExportRegistryBackup(selected.RegistryKeys, selected.RegistryValues, backupDir);
                }
                catch (Exception ex)
                {
                    result.Failures.Add("Registry backup failed (registry deletion aborted): " + ex.Message);
                    return result;
                }

                if (hasRegKeys)
                {
                    foreach (string regKeyPath in selected.RegistryKeys)
                    {
                        DeleteRegistryKeySafe(regKeyPath, result);
                    }
                }

                if (hasRegValues)
                {
                    foreach (RegistryValueItem valueItem in selected.RegistryValues)
                    {
                        DeleteRegistryValueSafe(valueItem, result);
                    }
                }
            }

            return result;
        }

        private static string ResolveBackupDirectory(AppEntry app, string backupRootOverride)
        {
            if (!string.IsNullOrWhiteSpace(backupRootOverride))
            {
                return backupRootOverride.Trim();
            }

            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string appName = app != null ? app.DisplayName : "App";
            string safeAppName = SanitizeFileName(appName);
            string folderName = DateTime.Now.ToString("yyyyMMdd-HHmmss") + "_" + safeAppName;
            return Path.Combine(Path.Combine(Path.Combine(localAppData, "CleanerWindows"), "Backups"), folderName);
        }

        private static string SanitizeFileName(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return "App";
            }

            char[] invalid = Path.GetInvalidFileNameChars();
            HashSet<char> invalidSet = new HashSet<char>(invalid);
            StringBuilder sb = new StringBuilder(name.Length);
            foreach (char ch in name.Trim())
            {
                if (invalidSet.Contains(ch) || ch == ' ')
                {
                    sb.Append('_');
                }
                else
                {
                    sb.Append(ch);
                }
            }

            string result = sb.ToString().Trim('_');
            if (result.Length == 0)
            {
                return "App";
            }
            if (result.Length > 48)
            {
                return result.Substring(0, 48);
            }
            return result;
        }

        private static void StopAndDeleteService(string svcName, CleanupResult result)
        {
            try
            {
                using (ServiceController sc = new ServiceController(svcName))
                {
                    ServiceControllerStatus status = sc.Status;
                    if (status != ServiceControllerStatus.Stopped && status != ServiceControllerStatus.StopPending)
                    {
                        if (sc.CanStop)
                        {
                            sc.Stop();
                        }
                    }
                    sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(15));
                }
            }
            catch
            {
                // Proceed to sc.exe delete even if service is already stopped, non-stoppable, or missing.
            }

            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = "sc.exe";
                psi.Arguments = "delete \"" + svcName.Replace("\"", string.Empty) + "\"";
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;

                using (Process proc = Process.Start(psi))
                {
                    if (proc == null)
                    {
                        result.Failures.Add("Failed to launch sc.exe for service: " + svcName);
                        return;
                    }

                    StringBuilder stdoutSb = new StringBuilder();
                    StringBuilder stderrSb = new StringBuilder();
                    object outputSync = new object();
                    proc.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e)
                    {
                        if (e.Data != null)
                        {
                            lock (outputSync) { stdoutSb.AppendLine(e.Data); }
                        }
                    };
                    proc.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e)
                    {
                        if (e.Data != null)
                        {
                            lock (outputSync) { stderrSb.AppendLine(e.Data); }
                        }
                    };
                    proc.BeginOutputReadLine();
                    proc.BeginErrorReadLine();

                    if (!proc.WaitForExit(15000))
                    {
                        try { proc.Kill(); } catch { }
                        result.Failures.Add("Timed out deleting service: " + svcName);
                        return;
                    }
                    proc.WaitForExit();

                    string stdout = stdoutSb.ToString();
                    string stderr = stderrSb.ToString();

                    // Exit code 1060 means the service does not exist (already deleted).
                    if (proc.ExitCode == 0 || proc.ExitCode == 1060)
                    {
                        result.Succeeded.Add("Service: " + svcName);
                    }
                    else
                    {
                        string detail = !string.IsNullOrWhiteSpace(stderr) ? stderr.Trim() : stdout.Trim();
                        result.Failures.Add("Failed to delete service " + svcName + " (exit " + proc.ExitCode + "): " + detail);
                    }
                }
            }
            catch (Exception ex)
            {
                result.Failures.Add("Service delete error for " + svcName + ": " + ex.Message);
            }
        }

        private static void DeleteFileSafe(string filePath, bool permanentDelete, CleanupResult result)
        {
            if (string.IsNullOrWhiteSpace(filePath))
            {
                return;
            }

            if (!SafetyGuards.IsSafeFolderPath(filePath))
            {
                result.Failures.Add("Blocked unsafe file path: " + filePath);
                return;
            }

            try
            {
                if (!File.Exists(filePath))
                {
                    return;
                }

                RecycleOption option = permanentDelete
                    ? RecycleOption.DeletePermanently
                    : RecycleOption.SendToRecycleBin;

                FileSystem.DeleteFile(filePath, UIOption.OnlyErrorDialogs, option, UICancelOption.ThrowException);
                result.Succeeded.Add(filePath);
            }
            catch (Exception ex)
            {
                result.Failures.Add("Failed to delete file " + filePath + ": " + ex.Message);
            }
        }

        private static void DeleteFolderSafe(string folderPath, bool permanentDelete, CleanupResult result)
        {
            if (string.IsNullOrWhiteSpace(folderPath))
            {
                return;
            }

            if (!SafetyGuards.IsSafeFolderPath(folderPath))
            {
                result.Failures.Add("Blocked unsafe folder path: " + folderPath);
                return;
            }

            try
            {
                if (!Directory.Exists(folderPath))
                {
                    return;
                }

                RecycleOption option = permanentDelete
                    ? RecycleOption.DeletePermanently
                    : RecycleOption.SendToRecycleBin;

                FileSystem.DeleteDirectory(folderPath, UIOption.OnlyErrorDialogs, option, UICancelOption.ThrowException);
                result.Succeeded.Add(folderPath);
            }
            catch (Exception ex)
            {
                result.Failures.Add("Failed to delete folder " + folderPath + ": " + ex.Message);
            }
        }

        private static void DeleteRegistryKeySafe(string regKeyPath, CleanupResult result)
        {
            if (string.IsNullOrWhiteSpace(regKeyPath))
            {
                return;
            }

            if (!SafetyGuards.IsSafeRegistryKey(regKeyPath))
            {
                result.Failures.Add("Blocked unsafe registry key: " + regKeyPath);
                return;
            }

            RegistryHive hive;
            string subKey;
            if (!SafetyGuards.TryParseRegistryPath(regKeyPath, out hive, out subKey) || string.IsNullOrEmpty(subKey))
            {
                result.Failures.Add("Invalid registry key path: " + regKeyPath);
                return;
            }

            try
            {
                RegistryView view = hive == RegistryHive.LocalMachine ? RegistryView.Registry64 : RegistryView.Default;
                using (RegistryKey baseKey = RegistryKey.OpenBaseKey(hive, view))
                {
                    using (RegistryKey existing = baseKey.OpenSubKey(subKey, false))
                    {
                        if (existing == null)
                        {
                            return;
                        }
                    }

                    baseKey.DeleteSubKeyTree(subKey, false);
                    result.Succeeded.Add(regKeyPath);
                }
            }
            catch (Exception ex)
            {
                result.Failures.Add("Failed to delete registry key " + regKeyPath + ": " + ex.Message);
            }
        }

        private static void DeleteRegistryValueSafe(RegistryValueItem valueItem, CleanupResult result)
        {
            if (valueItem == null || string.IsNullOrWhiteSpace(valueItem.Path) || string.IsNullOrEmpty(valueItem.Name))
            {
                return;
            }

            RegistryHive hive;
            string subKey;
            if (!IsSafeRegistryValueTarget(valueItem.Path, out hive, out subKey))
            {
                result.Failures.Add("Blocked unsafe registry value path: " + valueItem.Path + "\\" + valueItem.Name);
                return;
            }

            try
            {
                using (RegistryKey key = OpenRegistryKey(hive, subKey, true))
                {
                    if (key == null)
                    {
                        return;
                    }

                    object existing = key.GetValue(valueItem.Name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                    if (existing == null)
                    {
                        return;
                    }

                    key.DeleteValue(valueItem.Name, false);
                    result.Succeeded.Add(valueItem.Path + "\\" + valueItem.Name);
                }
            }
            catch (Exception ex)
            {
                result.Failures.Add("Failed to delete registry value " + valueItem.Path + "\\" + valueItem.Name + ": " + ex.Message);
            }
        }

        private static bool IsSafeRegistryValueTarget(string path, out RegistryHive hive, out string subKey)
        {
            if (!SafetyGuards.TryParseRegistryPath(path, out hive, out subKey))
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

            // Individual value deletion may target protected container keys like Run or SharedDLLs,
            // but must never target top-level hive roots (e.g. HKLM:\Software).
            string[] parts = subKey.Split(new char[] { '\\' }, StringSplitOptions.RemoveEmptyEntries);
            return parts.Length >= 2;
        }

        private static void ExportKeyRecursive(
            StreamWriter writer,
            RegistryHive hive,
            string subKey,
            RegistryKey key,
            HashSet<string> exportedKeys)
        {
            string fullKeyPath = ToFullRegistryPath(hive, subKey);
            if (!exportedKeys.Add(fullKeyPath))
            {
                return;
            }

            writer.WriteLine("[" + fullKeyPath + "]");

            string[] valueNames;
            try
            {
                valueNames = key.GetValueNames();
            }
            catch
            {
                valueNames = new string[0];
            }

            foreach (string valueName in valueNames)
            {
                try
                {
                    object val = key.GetValue(valueName, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                    if (val == null)
                    {
                        continue;
                    }
                    RegistryValueKind kind = key.GetValueKind(valueName);
                    writer.WriteLine(FormatRegValueEntry(valueName, val, kind));
                }
                catch
                {
                    // Skip unreadable individual values cleanly.
                }
            }

            writer.WriteLine();

            string[] subKeyNames;
            try
            {
                subKeyNames = key.GetSubKeyNames();
            }
            catch
            {
                subKeyNames = new string[0];
            }

            foreach (string childName in subKeyNames)
            {
                string childSubKey = string.IsNullOrEmpty(subKey) ? childName : (subKey + "\\" + childName);
                try
                {
                    using (RegistryKey childKey = key.OpenSubKey(childName, false))
                    {
                        if (childKey != null)
                        {
                            ExportKeyRecursive(writer, hive, childSubKey, childKey, exportedKeys);
                        }
                    }
                }
                catch
                {
                    // Skip inaccessible child subkeys cleanly.
                }
            }
        }

        private static void ExportSelectedValues(
            StreamWriter writer,
            IEnumerable<RegistryValueItem> regValues,
            HashSet<string> exportedKeys)
        {
            Dictionary<string, List<RegistryValueItem>> grouped = new Dictionary<string, List<RegistryValueItem>>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, RegistryHive> hiveMap = new Dictionary<string, RegistryHive>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, string> subKeyMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            List<string> order = new List<string>();

            foreach (RegistryValueItem item in regValues)
            {
                if (item == null || string.IsNullOrWhiteSpace(item.Path))
                {
                    continue;
                }

                RegistryHive hive;
                string subKey;
                if (!SafetyGuards.TryParseRegistryPath(item.Path, out hive, out subKey))
                {
                    continue;
                }

                string fullPath = ToFullRegistryPath(hive, subKey);
                if (exportedKeys.Contains(fullPath))
                {
                    continue;
                }

                List<RegistryValueItem> list;
                if (!grouped.TryGetValue(fullPath, out list))
                {
                    list = new List<RegistryValueItem>();
                    grouped[fullPath] = list;
                    hiveMap[fullPath] = hive;
                    subKeyMap[fullPath] = subKey;
                    order.Add(fullPath);
                }
                list.Add(item);
            }

            foreach (string fullPath in order)
            {
                RegistryHive hive = hiveMap[fullPath];
                string subKey = subKeyMap[fullPath];
                using (RegistryKey key = OpenRegistryKey(hive, subKey, false))
                {
                    if (key == null)
                    {
                        continue;
                    }

                    bool wroteHeader = false;
                    foreach (RegistryValueItem item in grouped[fullPath])
                    {
                        try
                        {
                            object val = key.GetValue(item.Name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                            if (val == null)
                            {
                                continue;
                            }

                            if (!wroteHeader)
                            {
                                writer.WriteLine("[" + fullPath + "]");
                                wroteHeader = true;
                            }

                            RegistryValueKind kind = key.GetValueKind(item.Name);
                            writer.WriteLine(FormatRegValueEntry(item.Name, val, kind));
                        }
                        catch
                        {
                            // Skip unreadable value cleanly.
                        }
                    }

                    if (wroteHeader)
                    {
                        writer.WriteLine();
                    }
                }
            }
        }

        private static RegistryKey OpenRegistryKey(RegistryHive hive, string subKey, bool writable)
        {
            RegistryView view = hive == RegistryHive.LocalMachine ? RegistryView.Registry64 : RegistryView.Default;
            if (string.IsNullOrEmpty(subKey))
            {
                return RegistryKey.OpenBaseKey(hive, view);
            }

            using (RegistryKey baseKey = RegistryKey.OpenBaseKey(hive, view))
            {
                return baseKey.OpenSubKey(subKey, writable);
            }
        }

        private static string ToFullRegistryPath(RegistryHive hive, string subKey)
        {
            string rootName;
            switch (hive)
            {
                case RegistryHive.LocalMachine:
                    rootName = "HKEY_LOCAL_MACHINE";
                    break;
                case RegistryHive.CurrentUser:
                    rootName = "HKEY_CURRENT_USER";
                    break;
                case RegistryHive.ClassesRoot:
                    rootName = "HKEY_CLASSES_ROOT";
                    break;
                case RegistryHive.Users:
                    rootName = "HKEY_USERS";
                    break;
                case RegistryHive.CurrentConfig:
                    rootName = "HKEY_CURRENT_CONFIG";
                    break;
                default:
                    rootName = "HKEY_LOCAL_MACHINE";
                    break;
            }

            return string.IsNullOrEmpty(subKey) ? rootName : (rootName + "\\" + subKey);
        }

        private static string EscapeRegString(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }
            return value.Replace("\\", "\\\\").Replace("\"", "\\\"");
        }

        private static string FormatHexBytes(byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0)
            {
                return string.Empty;
            }

            StringBuilder sb = new StringBuilder(bytes.Length * 3);
            for (int i = 0; i < bytes.Length; i++)
            {
                if (i > 0)
                {
                    sb.Append(',');
                }
                sb.Append(bytes[i].ToString("x2"));
            }
            return sb.ToString();
        }

        private static byte[] EncodeMultiString(object value)
        {
            string[] arr = value as string[];
            if (arr == null)
            {
                if (value is string)
                {
                    arr = new string[] { (string)value };
                }
                else
                {
                    arr = new string[0];
                }
            }

            if (arr.Length == 0)
            {
                return Encoding.Unicode.GetBytes("\0");
            }

            StringBuilder sb = new StringBuilder();
            foreach (string item in arr)
            {
                sb.Append(item ?? string.Empty);
                sb.Append('\0');
            }
            sb.Append('\0');
            return Encoding.Unicode.GetBytes(sb.ToString());
        }

        private static uint ConvertToUInt32(object value)
        {
            if (value == null)
            {
                return 0;
            }
            if (value is int)
            {
                return unchecked((uint)(int)value);
            }
            if (value is uint)
            {
                return (uint)value;
            }
            if (value is long)
            {
                return unchecked((uint)(long)value);
            }
            if (value is ulong)
            {
                return unchecked((uint)(ulong)value);
            }
            try
            {
                return unchecked((uint)Convert.ToInt64(value));
            }
            catch
            {
                return 0;
            }
        }

        private static ulong ConvertToUInt64(object value)
        {
            if (value == null)
            {
                return 0;
            }
            if (value is long)
            {
                return unchecked((ulong)(long)value);
            }
            if (value is ulong)
            {
                return (ulong)value;
            }
            if (value is int)
            {
                return unchecked((ulong)(long)(int)value);
            }
            if (value is uint)
            {
                return (uint)value;
            }
            try
            {
                return Convert.ToUInt64(value);
            }
            catch
            {
                try
                {
                    return unchecked((ulong)Convert.ToInt64(value));
                }
                catch
                {
                    return 0;
                }
            }
        }
    }
}
