using System;
using System.Collections.Generic;

namespace CleanerWindows
{
    public enum VendorKind
    {
        None,
        Fortinet,
        Kaspersky,
        KasperskyAgent
    }

    public class AppEntry
    {
        public string DisplayName { get; set; }
        public string DisplayVersion { get; set; }
        public string Publisher { get; set; }
        public string InstallLocation { get; set; }
        public string UninstallString { get; set; }
        public string QuietUninstallString { get; set; }
        public long EstimatedSizeKB { get; set; }
        public string RegistryPath { get; set; }
        public bool IsOrphan { get; set; }
        public VendorKind Vendor { get; set; }

        public AppEntry()
        {
            DisplayName = string.Empty;
            DisplayVersion = string.Empty;
            Publisher = string.Empty;
            InstallLocation = string.Empty;
            UninstallString = string.Empty;
            QuietUninstallString = string.Empty;
            EstimatedSizeKB = 0;
            RegistryPath = string.Empty;
            IsOrphan = false;
            Vendor = VendorKind.None;
        }
    }

    public class RegistryValueItem
    {
        public string Path { get; set; }
        public string Name { get; set; }

        public RegistryValueItem()
        {
            Path = string.Empty;
            Name = string.Empty;
        }

        public RegistryValueItem(string path, string name)
        {
            Path = path ?? string.Empty;
            Name = name ?? string.Empty;
        }
    }

    public class ResidualReport
    {
        public List<string> Folders { get; set; }
        public List<string> Files { get; set; }
        public List<string> RegistryKeys { get; set; }
        public List<RegistryValueItem> RegistryValues { get; set; }
        public List<string> Shortcuts { get; set; }
        public List<string> Services { get; set; }

        public ResidualReport()
        {
            Folders = new List<string>();
            Files = new List<string>();
            RegistryKeys = new List<string>();
            RegistryValues = new List<RegistryValueItem>();
            Shortcuts = new List<string>();
            Services = new List<string>();
        }
    }

    public class CleanupResult
    {
        public string BackupDirectory { get; set; }
        public List<string> Succeeded { get; set; }
        public List<string> Failures { get; set; }

        public CleanupResult()
        {
            BackupDirectory = string.Empty;
            Succeeded = new List<string>();
            Failures = new List<string>();
        }
    }
}
