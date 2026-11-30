using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;

namespace CleanerWindows
{
    public enum ResidualPolicy
    {
        PreCheckAll,
        AbortScan,
        WarnAndUnchecked
    }

    public static class UninstallRunner
    {
        // Stop user-mode FortiClient processes that commonly trigger MSI 1603 file-in-use locks.
        private static readonly string[] FortinetUserProcessNames = new string[]
        {
            "FortiTray",
            "FortiClient",
            "FortiSSLVPNdaemon",
            "FortiESNAC",
            "FCAuth",
            "scheduler",
            "Fct_SecSvr"
        };

        // Some MSI entries (e.g. Kaspersky Network Agent) register /I instead of /X, which launches Repair instead of Uninstall.
        private static readonly Regex MsiInstallRegex = new Regex(
            @"^(.*?\bmsiexec(?:\.exe)?\b[^\r\n]*?)\s+/I\s*(\{[0-9A-Fa-f-]+\})(.*)$",
            RegexOptions.IgnoreCase);

        private static readonly Regex QuotedCommandRegex = new Regex(
            "^\"([^\"]+)\"\\s*(.*)$",
            RegexOptions.Singleline);

        private static readonly Regex UnquotedCommandRegex = new Regex(
            @"^([^\s]+)\s*(.*)$",
            RegexOptions.Singleline);

        private static readonly Regex MsiExecTokenRegex = new Regex(
            @"\bmsiexec(?:\.exe)?\b",
            RegexOptions.IgnoreCase);

        public static string ResolveUninstallCommand(string command)
        {
            if (string.IsNullOrWhiteSpace(command))
            {
                return string.Empty;
            }

            Match match = MsiInstallRegex.Match(command);
            if (match.Success)
            {
                return match.Groups[1].Value + " /X" + match.Groups[2].Value + match.Groups[3].Value;
            }

            return command;
        }

        public static bool SplitCommandLine(string command, out string filePath, out string arguments)
        {
            filePath = string.Empty;
            arguments = string.Empty;

            if (string.IsNullOrWhiteSpace(command))
            {
                return false;
            }

            string trimmed = command.Trim();
            Match match = trimmed.StartsWith("\"", StringComparison.Ordinal)
                ? QuotedCommandRegex.Match(trimmed)
                : UnquotedCommandRegex.Match(trimmed);

            if (!match.Success)
            {
                return false;
            }

            filePath = match.Groups[1].Value;
            arguments = match.Groups[2].Value.Trim();
            return !string.IsNullOrWhiteSpace(filePath);
        }

        public static string BuildKasperskyMsiArgs(string login, string password)
        {
            if (string.IsNullOrEmpty(password))
            {
                return string.Empty;
            }

            string safePass = password.Replace("\"", "\"\"");
            if (!string.IsNullOrWhiteSpace(login))
            {
                string safeLogin = login.Trim().Replace("\"", "\"\"");
                return "KLLOGIN=\"" + safeLogin + "\" KLPASSWD=\"" + safePass + "\" /qn /norestart";
            }

            return "KLPASSWD=\"" + safePass + "\" /qn /norestart";
        }

        public static ResidualPolicy GetResidualPolicy(int exitCode, bool isOrphan)
        {
            if (isOrphan || exitCode == 0 || exitCode == 3010 || exitCode == 1641)
            {
                return ResidualPolicy.PreCheckAll;
            }

            if (exitCode == 1602)
            {
                return ResidualPolicy.AbortScan;
            }

            return ResidualPolicy.WarnAndUnchecked;
        }

        public static string GetExitCodeHint(VendorKind vendor, int exitCode)
        {
            if ((vendor == VendorKind.Kaspersky || vendor == VendorKind.KasperskyAgent) && exitCode == 1603)
            {
                return "Catatan: Error 1603 pada Kaspersky umumnya karena Self-Defense atau password uninstall salah/tidak diisi. Jika password tidak diketahui, gunakan kavremover/cleaner.exe resmi di Safe Mode.";
            }

            if (vendor == VendorKind.Fortinet && exitCode == 1603)
            {
                return "Catatan: Error 1603 pada FortiClient umumnya karena driver/service masih terkunci. Gunakan FCRemove.exe resmi di Safe Mode jika gagal total.";
            }

            if (exitCode == 1602)
            {
                return "Proses uninstall dibatalkan oleh pengguna (kode 1602).";
            }

            if (exitCode == 3010 || exitCode == 1641)
            {
                return "Uninstaller selesai; restart Windows diperlukan untuk menyelesaikan penghapusan.";
            }

            return string.Empty;
        }

        public static void StopFortinetUserProcesses()
        {
            foreach (string name in FortinetUserProcessNames)
            {
                try
                {
                    Process[] procs = Process.GetProcessesByName(name);
                    foreach (Process proc in procs)
                    {
                        using (proc)
                        {
                            try
                            {
                                if (!proc.HasExited)
                                {
                                    proc.Kill();
                                    proc.WaitForExit(3000);
                                }
                            }
                            catch
                            {
                            }
                        }
                    }
                }
                catch
                {
                }
            }
        }

        public static int RunUninstaller(AppEntry app, string klLogin, string klPassword)
        {
            if (app == null)
            {
                throw new ArgumentNullException("app");
            }

            string rawCmd = !string.IsNullOrWhiteSpace(app.QuietUninstallString)
                ? app.QuietUninstallString
                : app.UninstallString;

            if (app.IsOrphan || string.IsNullOrWhiteSpace(rawCmd))
            {
                return 0;
            }

            string uninstCmd = ResolveUninstallCommand(rawCmd);

            if (app.Vendor == VendorKind.Fortinet)
            {
                StopFortinetUserProcesses();
            }

            string fullCmd = uninstCmd;
            if ((app.Vendor == VendorKind.Kaspersky || app.Vendor == VendorKind.KasperskyAgent) &&
                MsiExecTokenRegex.IsMatch(uninstCmd))
            {
                string extraMsiArgs = BuildKasperskyMsiArgs(klLogin, klPassword);
                if (!string.IsNullOrEmpty(extraMsiArgs))
                {
                    fullCmd = uninstCmd.TrimEnd() + " " + extraMsiArgs;
                }
            }

            string filePath;
            string arguments;
            if (!SplitCommandLine(fullCmd, out filePath, out arguments))
            {
                return RunViaCmd(fullCmd);
            }

            try
            {
                return StartAndWait(filePath, arguments);
            }
            catch (Win32Exception)
            {
                return RunViaCmd(fullCmd);
            }
            catch (FileNotFoundException)
            {
                return RunViaCmd(fullCmd);
            }
        }

        private static int RunViaCmd(string fullCmd)
        {
            return StartAndWait("cmd.exe", "/s /c \"" + fullCmd + "\"");
        }

        internal static bool IsCmdExecutable(string fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName))
            {
                return false;
            }
            try
            {
                string baseName = Path.GetFileName(fileName.Trim());
                return string.Equals(baseName, "cmd.exe", StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        private static int StartAndWait(string fileName, string arguments)
        {
            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = fileName;
            psi.Arguments = arguments ?? string.Empty;
            psi.UseShellExecute = false;
            psi.CreateNoWindow = IsCmdExecutable(fileName);

            using (Process proc = Process.Start(psi))
            {
                if (proc == null)
                {
                    return -1;
                }
                proc.WaitForExit();
                return proc.ExitCode;
            }
        }
    }
}
