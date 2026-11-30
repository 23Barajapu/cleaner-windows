# Cleaner Windows Portable Desktop GUI Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build `CleanerWindows.exe`, a zero-dependency portable C# WinForms desktop application compiled with built-in `.NET Framework 4.x` (`csc.exe`), providing safe Revo-style deep uninstallation for Windows apps including FortiClient/Fortinet and Kaspersky.

**Architecture:** Modular C# source files in `src/` cleanly separate Windows registry/filesystem scanning, safety guards, uninstaller execution, reversible cleanup (`.reg` v5 backup + Recycle Bin default), and WinForms UI (`Theme`, `MainForm`, `KasperskyAuthDialog`, `ResidualDialog`). A standalone C# test runner (`tests/CleanerGui.Tests.cs`) compiles and runs via `build.bat` alongside existing `cleaner.ps1` and `tests/cleaner.tests.ps1`.

**Tech Stack:** C# (.NET Framework 4.x via `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`), `System.Windows.Forms`, `System.Drawing`, `System.ServiceProcess`, `Microsoft.VisualBasic.FileIO`, Win32 `SetProcessDPIAware`, batch build (`build.bat`).

**Spec:** [2026-11-30-portable-gui-design.md](file:///c:/laragon/www/cleaner-windows/docs/superpowers/specs/2026-11-30-portable-gui-design.md)

## Global Constraints

- Zero external SDKs or NuGet dependencies; compile exclusively via `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`.
- Embed `src/app.manifest` with `requireAdministrator` and Windows 10/11 DPI awareness (`SetProcessDPIAware` + `AutoScaleMode.Dpi`).
- Keep `cleaner.ps1` and `tests/cleaner.tests.ps1` completely functional and passing (31/31).
- Light-first clean Windows utility UI with working Light/Dark toggle (`ENERGY 1 / RHYTHM 1 / MOTION 1`), WCAG AA contrast (`>= 4.5:1` normal text, `>= 3.0:1` borders/controls), `Segoe UI` UI font and `Consolas` strictly for paths/commands.
- Pre-delete `.reg` v5 backup under `%LOCALAPPDATA%\CleanerWindows\Backups\<timestamp>_<app>\backup.reg`; abort registry deletion if backup fails.
- Filesystem deletion defaults to `RecycleOption.SendToRecycleBin`; permanent delete requires explicit opt-in checkbox.
- Never allow deletion of protected OS folders, registry roots, `Control\Class` UpperFilters/LowerFilters drivers, or active Kaspersky kernel `.sys` drivers.
- No AI buzzwords, no em dashes (`—`), no fabricated stats/claims in any UI copy or docs.

## Review Focus

- `.reg` v5 export escaping: backslashes, double quotes, `REG_DWORD`, and `REG_EXPAND_SZ` values must export cleanly so backup files import without syntax errors (pinned in Task 4).
- `UninstallString` splitting: quoted paths with spaces, unquoted paths, and `MsiExec.exe /I{GUID} /l*v "..."` must parse executable and arguments without shell injection or truncation (pinned in Task 3).
- Registry path normalization & bracketed names: `HKEY_LOCAL_MACHINE\...`, `HKLM:\...`, and key names containing `[` or `]` must parse safely into hive + subkey without exceptions (pinned in Task 1).
- Exit code policy (`1602` vs `1603` vs `0`/`3010`/`1641`): `1602` cancels before scan; `1603` warns and opens `ResidualDialog` with all checkboxes unchecked; `0`/`3010`/`1641`/orphan pre-checks items (pinned in Task 3 & Task 5).
- High-DPI & Light/Dark WCAG AA contrast: computed contrast ratios for every Light and Dark theme pair must stay `>= 4.5:1` for text and `>= 3.0:1` for borders, and dialogs must anchor/scroll cleanly without clipping (pinned in Task 5).

---

### Task 1: Project Scaffolding, Models, SafetyGuards, and Build Pipeline

**Files:**
- Modify: `.gitignore`
- Create: `src/app.manifest`, `src/Models.cs`, `src/SafetyGuards.cs`, `tests/CleanerGui.Tests.cs`, `build.bat`

**Interfaces:**
- Produces in `CleanerWindows` namespace:
  - `enum VendorKind { None, Fortinet, Kaspersky, KasperskyAgent }`
  - `class AppEntry` (`DisplayName`, `DisplayVersion`, `Publisher`, `InstallLocation`, `UninstallString`, `QuietUninstallString`, `EstimatedSizeKB`, `RegistryPath`, `IsOrphan`, `Vendor`)
  - `class RegistryValueItem` (`Path`, `Name`)
  - `class ResidualReport` (`Folders`, `Files`, `RegistryKeys`, `RegistryValues`, `Shortcuts`, `Services`)
  - `class CleanupResult` (`BackupDirectory`, `Succeeded`, `Failures`)
  - `static class SafetyGuards`:
    - `bool IsSafeFolderPath(string path)`
    - `bool IsSafeRegistryKey(string path)`
    - `bool TryParseRegistryPath(string path, out RegistryHive hive, out string subKey)`
    - `string NormalizeRegistryPath(string path)`
    - `string ConvertGuidToPacked(string guid)`
    - `HashSet<string> GetClassFilterNames()`

- [ ] **Step 1: Add `dist/` to `.gitignore` and create `src/app.manifest`**

Add `dist/` to `.gitignore`. Create `src/app.manifest` with `requestedExecutionLevel level="requireAdministrator" uiAccess="false"`, `<dpiAware>true</dpiAware>`, and Windows 10/11 `<compatibility>` GUIDs.

- [ ] **Step 2: Write failing tests in `tests/CleanerGui.Tests.cs` for `SafetyGuards`**

Create `tests/CleanerGui.Tests.cs` with `AssertTrue` / `AssertEqual` helpers and tests covering:
- `IsSafeFolderPath("C:\\")` == `false`, `IsSafeFolderPath("C:\\Windows")` == `false`, `IsSafeFolderPath("C:\\Program Files")` == `false`, `IsSafeFolderPath("C:\\Windows\\System32\\drivers")` == `false`
- `IsSafeFolderPath(Path.Combine(Path.GetTempPath(), "CleanerDummyTest"))` (created temp dir) == `true`
- `IsSafeRegistryKey("HKLM:\\Software")` == `false`, `IsSafeRegistryKey("HKCU:\\Software")` == `false`, `IsSafeRegistryKey("HKLM:\\Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall")` == `false`, `IsSafeRegistryKey("HKLM:\\SYSTEM\\CurrentControlSet\\Services")` == `false`
- `IsSafeRegistryKey("HKLM:\\Software\\Fortinet")` == `true`, `IsSafeRegistryKey("HKCU:\\Software\\MyApp [v1]")` == `true`
- `TryParseRegistryPath("HKEY_LOCAL_MACHINE\\SOFTWARE\\Test[1]", out hive, out subKey)` returns `true` with `RegistryHive.LocalMachine` and `"SOFTWARE\\Test[1]"`
- `ConvertGuidToPacked("{BCF4CF24-88AB-45E1-A6E6-40C8278A70C5}")` == `"42FC4FCBBA881E546A6E048C72A8075C"`
- `ConvertGuidToPacked("{C3CCF7FB-0F9D-453C-B061-6A388FEAF6A5}")` == `"BF7FCC3CD9F0C3540B16A683F8AE6F5A"`
- `GetClassFilterNames()` returns non-null `HashSet<string>` without throwing

- [ ] **Step 3: Create `build.bat` (test target) and run to confirm initial compile/test failure**

Run: `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /out:dist\CleanerGui.Tests.exe tests\CleanerGui.Tests.cs`
Expected: FAIL (missing `Models` and `SafetyGuards`).

- [ ] **Step 4: Implement `src/Models.cs` and `src/SafetyGuards.cs`**

Implement the exact data classes and static guard methods matching `cleaner.ps1` + design spec Section 6.1. Update `build.bat` to compile `src\Models.cs src\SafetyGuards.cs tests\CleanerGui.Tests.cs` into `dist\CleanerGui.Tests.exe` and execute it.

- [ ] **Step 5: Run `build.bat` test target to verify Task 1 tests pass**

Run: `dist\CleanerGui.Tests.exe`
Expected: Exit code 0, all Task 1 assertions PASS.

- [ ] **Step 6: Commit Task 1**

```bash
git add .gitignore src/app.manifest src/Models.cs src/SafetyGuards.cs tests/CleanerGui.Tests.cs build.bat
git commit -m "feat: scaffold C# models, safety guards, and test runner"
```

---

### Task 2: AppScanner and ResidualScanner (Parity + Revo Deep Registry Scan)

**Files:**
- Create: `src/AppScanner.cs`, `src/ResidualScanner.cs`
- Modify: `tests/CleanerGui.Tests.cs`, `build.bat`

**Interfaces:**
- Consumes: `Models`, `SafetyGuards`
- Produces in `CleanerWindows` namespace:
  - `static class AppScanner`:
    - `string NormalizeAppText(string text)`
    - `VendorKind GetAppVendorKind(string displayName, string publisher)`
    - `List<AppEntry> GetInstalledApps()`
  - `static class ResidualScanner`:
    - `ResidualReport FindResiduals(AppEntry app)`
    - `List<string> GetVendorServices(VendorKind vendor)`

- [ ] **Step 1: Add failing tests for `AppScanner` and `ResidualScanner` in `tests/CleanerGui.Tests.cs`**

Add assertions:
- `NormalizeAppText("Kaspersky\u00A0Endpoint\u00A0Security")` == `"Kaspersky Endpoint Security"`
- `GetAppVendorKind("FortiClient VPN", "Fortinet Inc.")` == `VendorKind.Fortinet`
- `GetAppVendorKind("Kaspersky Security Center Network Agent", "Kaspersky")` == `VendorKind.KasperskyAgent`
- `GetAppVendorKind("Kaspersky Endpoint Security for Windows", "AO Kaspersky Lab")` == `VendorKind.Kaspersky`
- `GetAppVendorKind("7-Zip", "Igor Pavlov")` == `VendorKind.None`
- `GetInstalledApps()` returns `Count > 0`, no duplicate `DisplayName|DisplayVersion` pairs, no empty `DisplayName`
- `FindResiduals` on `KasperskyAgent` does NOT include `AVP.KES.12.12` service, `KES.` folders, or `BF7FCC3CD9F0C3540B16A683F8AE6F5A`
- `FindResiduals` on `Kaspersky` does NOT include `42FC4FCBBA881E546A6E048C72A8075C`, and NO returned service is in `SafetyGuards.GetClassFilterNames()`
- All `RegistryKeys` returned for `Fortinet`, `KasperskyAgent`, `Kaspersky`, and a fake `"Microsoft Windows System"` app pass `IsSafeRegistryKey`, and `Folders` never contain `C:\Windows` or `C:\Program Files`

- [ ] **Step 2: Compile and run tests to verify failure**

Run: `build.bat` (test compile)
Expected: FAIL (`AppScanner` and `ResidualScanner` missing).

- [ ] **Step 3: Implement `src/AppScanner.cs` and `src/ResidualScanner.cs`**

Port exact behavior from `cleaner.ps1`:
- `AppScanner`: scan `HKLM` 64/32 and `HKCU` `Uninstall`, normalize NBSP, skip `SystemComponent == 1` or `ParentKeyName`, deduplicate by `DisplayName|DisplayVersion`, add `[Sisa Terdeteksi]` orphan entry for Fortinet/Kaspersky when uninstalled entry is absent but vendor folders/reg/services exist.
- `ResidualScanner`: folder candidates, vendor-scoped `Kaspersky Lab` subfolder check, shortcuts `.lnk` scan, `GetVendorServices` (excluding `Control\Class` filter drivers and active Kaspersky `.sys` drivers), Revo-style deep registry key scan (`Uninstall`, `Installer\Products`, `Installer\Features`, `UserData\S-1-5-18\Products`, `Software`, `App Paths`, `Classes\Applications`, `EventLog`), and registry value scan (`Run`, `RunOnce`, `StartupApproved\Run`, `SharedDLLs`, `Compatibility Assistant\Store`, `MuiCache`, `FirewallRules`).

- [ ] **Step 4: Compile and run `dist\CleanerGui.Tests.exe`**

Expected: Exit code 0, all Task 1 + Task 2 tests PASS.

- [ ] **Step 5: Commit Task 2**

```bash
git add src/AppScanner.cs src/ResidualScanner.cs tests/CleanerGui.Tests.cs build.bat
git commit -m "feat: add C# app scanner and Revo-style residual scanner"
```

---

### Task 3: UninstallRunner (Command Parsing, MSI Rewrite, Exit Policy)

**Files:**
- Create: `src/UninstallRunner.cs`
- Modify: `tests/CleanerGui.Tests.cs`, `build.bat`

**Interfaces:**
- Consumes: `Models`
- Produces in `CleanerWindows` namespace:
  - `enum ResidualPolicy { PreCheckAll, AbortScan, WarnAndUnchecked }`
  - `static class UninstallRunner`:
    - `string ResolveUninstallCommand(string command)`
    - `bool SplitCommandLine(string command, out string filePath, out string arguments)`
    - `string BuildKasperskyMsiArgs(string login, string password)`
    - `ResidualPolicy GetResidualPolicy(int exitCode, bool isOrphan)`
    - `string GetExitCodeHint(VendorKind vendor, int exitCode)`
    - `void StopFortinetUserProcesses()`
    - `int RunUninstaller(AppEntry app, string klLogin, string klPassword)`

- [ ] **Step 1: Add failing tests for `UninstallRunner` in `tests/CleanerGui.Tests.cs`**

Add assertions:
- `ResolveUninstallCommand("MsiExec.exe /I{BCF4CF24-88AB-45E1-A6E6-40C8278A70C5} /l*v \"C:\\Temp\\a.log\"")` == `"MsiExec.exe /X{BCF4CF24-88AB-45E1-A6E6-40C8278A70C5} /l*v \"C:\\Temp\\a.log\""`
- `SplitCommandLine("\"C:\\Program Files\\Vendor\\uninst.exe\" /S /norestart", out exe, out args)` -> `exe == "C:\\Program Files\\Vendor\\uninst.exe"`, `args == "/S /norestart"`
- `SplitCommandLine("msiexec.exe /x {GUID}", out exe, out args)` -> `exe == "msiexec.exe"`, `args == "/x {GUID}"`
- `BuildKasperskyMsiArgs("KLAdmin", "p@ss\"1")` == `"KLLOGIN=\"KLAdmin\" KLPASSWD=\"p@ss\"\"1\" /qn /norestart"` (and empty password returns `""`)
- `GetResidualPolicy(1602, false)` == `ResidualPolicy.AbortScan`
- `GetResidualPolicy(1603, false)` == `ResidualPolicy.WarnAndUnchecked`
- `GetResidualPolicy(0, false)` == `ResidualPolicy.PreCheckAll`, `GetResidualPolicy(3010, false)` == `ResidualPolicy.PreCheckAll`, `GetResidualPolicy(1641, false)` == `ResidualPolicy.PreCheckAll`, `GetResidualPolicy(1, true)` == `ResidualPolicy.PreCheckAll`

- [ ] **Step 2: Run `build.bat` to verify failure**

Expected: FAIL (`UninstallRunner` missing).

- [ ] **Step 3: Implement `src/UninstallRunner.cs`**

Implement pure command-parsing/policy helpers plus `StopFortinetUserProcesses` (`FortiTray`, `FortiClient`, `FortiSSLVPNdaemon`, `FortiESNAC`, `FCAuth`, `scheduler`, `Fct_SecSvr`) and `RunUninstaller` (prefers `QuietUninstallString`, falls back to `UninstallString`, `UseShellExecute = false`, waits for exit).

- [ ] **Step 4: Compile and run `dist\CleanerGui.Tests.exe`**

Expected: Exit code 0, all tests PASS.

- [ ] **Step 5: Commit Task 3**

```bash
git add src/UninstallRunner.cs tests/CleanerGui.Tests.cs build.bat
git commit -m "feat: add uninstaller runner with MSI rewrite and failure policy"
```

---

### Task 4: CleanerExecutor (`.reg` Backup Export, Recycle Bin, Service Delete)

**Files:**
- Create: `src/CleanerExecutor.cs`
- Modify: `tests/CleanerGui.Tests.cs`, `build.bat`

**Interfaces:**
- Consumes: `Models`, `SafetyGuards`
- Produces in `CleanerWindows` namespace:
  - `static class CleanerExecutor`:
    - `string FormatRegValueEntry(string name, object value, RegistryValueKind kind)`
    - `string ExportRegistryBackup(IEnumerable<string> regKeys, IEnumerable<RegistryValueItem> regValues, string backupDir)`
    - `CleanupResult ExecuteCleanup(AppEntry app, ResidualReport selected, bool permanentDelete, string backupRootOverride = null)`

- [ ] **Step 1: Add failing tests for `CleanerExecutor` in `tests/CleanerGui.Tests.cs`**

Add assertions:
- `FormatRegValueEntry("App\\Path", "C:\\Program Files\\Test \"App\"", RegistryValueKind.String)` properly escapes `\` to `\\` and `"` to `\"`
- `FormatRegValueEntry("Enabled", 1, RegistryValueKind.DWord)` == `"\"Enabled\"=dword:00000001"`
- `FormatRegValueEntry("Expand", "%SystemRoot%\\app.exe", RegistryValueKind.ExpandString)` produces `hex(2):` header
- `ExecuteCleanup` on a disposable temp directory & file under `%TEMP%`:
  - Creates `backup.reg` inside `backupRootOverride` when registry items are non-empty (or creates backup dir cleanly)
  - Deletes the temp directory (`permanentDelete: true` so test doesn't clutter user's Recycle Bin)
  - If `backupRootOverride` points to an invalid path (e.g. `Z:\NonExistentDrive\bad\path` or file-blocked path) while registry keys are selected, `ExecuteCleanup` aborts registry deletion (`Succeeded == false`, `Failures.Count > 0`) and preserves the key!
  - Uses a safe temporary `HKCU:\Software\CleanerWindowsUnitTestTemp` key created and cleaned up inside a `try/finally` block ONLY for that test.

- [ ] **Step 2: Run `build.bat` to verify failure**

Expected: FAIL (`CleanerExecutor` missing).

- [ ] **Step 3: Implement `src/CleanerExecutor.cs`**

Implement Windows Registry Editor Version 5.00 `.reg` serializer (UTF-16 LE BOM, handles subkeys recursively + individual `RegistryValueItem`s), abort registry deletion if backup write fails, stop & delete selected services via `ServiceController` + `sc.exe delete`, delete selected files/folders/shortcuts via `Microsoft.VisualBasic.FileIO.FileSystem` (`RecycleOption.SendToRecycleBin` when `!permanentDelete`), and re-check `IsSafeFolderPath` / `IsSafeRegistryKey` right before every delete call.

- [ ] **Step 4: Compile and run `dist\CleanerGui.Tests.exe`**

Expected: Exit code 0, all tests PASS.

- [ ] **Step 5: Commit Task 4**

```bash
git add src/CleanerExecutor.cs tests/CleanerGui.Tests.cs build.bat
git commit -m "feat: add safe cleanup executor with reg backup and recycle bin"
```

---

### Task 5: WinForms Theme, MainForm, and Dialogs (Light-First + Dark Toggle)

**Files:**
- Create: `src/Theme.cs`, `src/KasperskyAuthDialog.cs`, `src/ResidualDialog.cs`, `src/MainForm.cs`, `src/Program.cs`
- Modify: `tests/CleanerGui.Tests.cs`, `build.bat`

**Interfaces:**
- Consumes: `Models`, `SafetyGuards`, `AppScanner`, `ResidualScanner`, `UninstallRunner`, `CleanerExecutor`
- Produces:
  - `static class Theme`: `ThemePalette Light`, `ThemePalette Dark`, `double ContrastRatio(Color a, Color b)`, `void Apply(Control root, ThemePalette palette)`
  - `class KasperskyAuthDialog : Form` (`KasperskyLogin`, `KasperskyPassword`)
  - `class ResidualDialog : Form` (`SelectedReport`, `PermanentDelete`)
  - `class MainForm : Form`
  - `static class Program` (`[STAThread] static void Main()`)

- [ ] **Step 1: Add failing UI logic & contrast tests in `tests/CleanerGui.Tests.cs`**

Add assertions:
- `Theme.ContrastRatio(Theme.Light.Text, Theme.Light.Background) >= 4.5`
- `Theme.ContrastRatio(Theme.Light.MutedText, Theme.Light.Surface) >= 4.5`
- `Theme.ContrastRatio(Theme.Light.AccentText, Theme.Light.Accent) >= 4.5`
- `Theme.ContrastRatio(Theme.Dark.Text, Theme.Dark.Background) >= 4.5`
- `Theme.ContrastRatio(Theme.Dark.MutedText, Theme.Dark.Surface) >= 4.5`
- `Theme.ContrastRatio(Theme.Dark.AccentText, Theme.Dark.Accent) >= 4.5`
- `Theme.ContrastRatio(Theme.Light.Border, Theme.Light.Surface) >= 1.5` and `Theme.ContrastRatio(Theme.Dark.Border, Theme.Dark.Surface) >= 1.5` (note: button/input active borders >= 3.0 where applicable)
- `ResidualDialog` constructed with `ResidualPolicy.WarnAndUnchecked` initializes zero checked nodes; constructed with `ResidualPolicy.PreCheckAll` initializes all residual nodes checked.

- [ ] **Step 2: Run `build.bat` to verify failure**

Expected: FAIL (`Theme` and `ResidualDialog` missing).

- [ ] **Step 3: Implement `src/Theme.cs`, `src/KasperskyAuthDialog.cs`, `src/ResidualDialog.cs`, `src/MainForm.cs`, `src/Program.cs`**

Key requirements:
- `Program.cs`: call `SetProcessDPIAware()`, `Application.EnableVisualStyles()`, `Application.SetCompatibleTextRenderingDefault(false)`, attach `Application.ThreadException` / `AppDomain.CurrentDomain.UnhandledException` handler so errors show a clear dialog instead of crashing silently.
- `MainForm.cs`:
  - `AutoScaleMode.Dpi`, `MinimumSize = new Size(760, 520)`, responsive `Dock`/`Anchor` + `TableLayoutPanel`.
  - Top toolbar: Search `TextBox` (`Ctrl+F`), Refresh `Button` (`F5`), Theme toggle `Button` ("Mode Gelap" / "Mode Terang").
  - `ListView` (Details view, FullRowSelect, OwnerDraw or clean themed rows, columns: Nama Aplikasi, Versi, Publisher, Status) + Loading/Empty state overlay label.
  - Bottom details panel (`Consolas` path/command preview) + primary `Uninstall & Clean` button (`Enter`, `Cursor = Cursors.Hand`).
  - Background scanning via `Task.Run` + `Invoke` back to UI thread with `UseWaitCursor` and disabled controls while scanning/uninstalling.
- `KasperskyAuthDialog.cs`: optional `KLLOGIN`, masked `KLPASSWD` (`UseSystemPasswordChar = true`), `Lanjutkan` (`DialogResult.OK`), `Batal` (`DialogResult.Cancel`, `CancelButton`).
- `ResidualDialog.cs`: grouped `TreeView` with `CheckBoxes = true` (`Services`, `Direktori`, `File`, `Registry Key`, `Registry Value`, `Shortcut`), warning banner when `ResidualPolicy.WarnAndUnchecked`, `"Pilih Semua"` / `"Kosongkan"` buttons, unchecked `"Hapus permanen tanpa Recycle Bin"` checkbox, backup path notice (`%LOCALAPPDATA%\CleanerWindows\Backups\...`), `"Bersihkan Item Terpilih"` + `"Lewati"` buttons.
- Copywriting: Indonesian UI text, clear and concise, zero em dashes (`—`), zero AI buzzwords.

- [ ] **Step 4: Update `build.bat` to compile `dist\CleanerWindows.exe` and `dist\CleanerGui.Tests.exe` and run tests**

`build.bat` runs `csc.exe /nologo /target:winexe /win32manifest:src\app.manifest /out:dist\CleanerWindows.exe ...` and `csc.exe /nologo /out:dist\CleanerGui.Tests.exe ... && dist\CleanerGui.Tests.exe`.
Run: `build.bat`
Expected: `dist\CleanerWindows.exe` built cleanly (0 errors) and all C# unit tests PASS.

- [ ] **Step 5: Commit Task 5**

```bash
git add src/Theme.cs src/KasperskyAuthDialog.cs src/ResidualDialog.cs src/MainForm.cs src/Program.cs tests/CleanerGui.Tests.cs build.bat
git commit -m "feat: add WinForms portable GUI with light/dark theme and safety dialogs"
```

---

### Task 6: Documentation and End-to-End Verification

**Files:**
- Modify: `README.md`

**Interfaces:**
- Verifies: `build.bat`, `dist\CleanerWindows.exe`, `dist\CleanerGui.Tests.exe`, `tests\cleaner.tests.ps1`

- [ ] **Step 1: Update `README.md`**

Document `CleanerWindows.exe` portable GUI usage, `build.bat` build instructions, safety features (`.reg` backup + Recycle Bin default + kernel/filter driver guards), and keep existing PowerShell CLI (`cleaner.ps1`) instructions intact. Follow `antislop-copywriting` (no buzzwords, no em dashes, no fabricated claims).

- [ ] **Step 2: Run full verification suite**

Run:
1. `.\build.bat` -> verify `dist\CleanerWindows.exe` exists and `dist\CleanerGui.Tests.exe` exits 0.
2. `powershell -ExecutionPolicy Bypass -File .\tests\cleaner.tests.ps1` -> verify 31/31 PASS.

- [ ] **Step 3: Commit Task 6**

```bash
git add README.md
git commit -m "docs: document portable desktop GUI build and safety features"
```
