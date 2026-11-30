# Design Doc: Cleaner Windows Portable Desktop GUI

## 1. Intent and Why

Upgrade `cleaner-windows` from a PowerShell TUI script into a standalone, portable Windows desktop application (`CleanerWindows.exe`) that looks and behaves like a native Windows utility while prioritizing safety and reversibility ("tidak beresiko").

Target users: IT support technicians and everyday Windows users who need to cleanly remove stubborn software (including FortiClient/Fortinet and Kaspersky Endpoint Security / Network Agent) and Revo-style leftovers without running terminal scripts or installing extra runtimes.

## 2. Goals, Non-Goals, and Anti-Goals

### Goals
- Single portable `.exe` (`CleanerWindows.exe`) compiled natively on Windows with built-in `.NET Framework 4.x` (`csc.exe`), requiring zero external SDKs or runtime downloads.
- Embedded UAC manifest (`requireAdministrator`) and DPI awareness (`SetProcessDPIAware` / `AutoScaleMode.Dpi`).
- Light-first clean Windows utility UI with a working Light/Dark mode toggle (WCAG AA contrast verified in both themes).
- Safe-by-default removal pipeline:
  - Automatic `.reg` backup export before deleting any registry keys or values.
  - Default deletion to Recycle Bin for files/folders/shortcuts (with explicit opt-in checkbox for permanent shift-delete).
  - Interactive checkbox preview before any residual deletion (risky keys unchecked by default if official uninstaller failed).
  - Strict guards protecting Windows system paths, root registry hives, active Kaspersky kernel `.sys` drivers, and `Control\Class` UpperFilters/LowerFilters drivers.
- Full parity with [cleaner.ps1](file:///c:/laragon/www/cleaner-windows/cleaner.ps1) features: NBSP normalization, MSI `/I` to `/X` rewrite, Fortinet process stop, optional Kaspersky `KLLOGIN`/`KLPASSWD` dialog, orphan `[Sisa Terdeteksi]` detection, and Revo-style deep registry key/value scanning.
- Keep [cleaner.ps1](file:///c:/laragon/www/cleaner-windows/cleaner.ps1) and [tests/cleaner.tests.ps1](file:///c:/laragon/www/cleaner-windows/tests/cleaner.tests.ps1) intact for PowerShell CLI users.

### Non-Goals
- No Windows installer (`.msi` or setup wizard). An uninstaller utility must remain portable and leave zero footprint on target machines.
- No bypass of Kaspersky Self-Defense or administrator uninstall passwords. Without valid credentials, guide the user to official Safe Mode tools (`kavremover` / `cleaner.exe` / `FCRemove.exe`).
- No telemetry, auto-updater, or network calls.

### Anti-Goals
- Never freeze the UI thread during registry/filesystem scanning.
- Never auto-delete files, services, or registry entries without explicit user confirmation in the preview dialog.
- Never allow deletion of protected OS directories, registry roots, or device class filter drivers.

## 3. Approaches Considered

1. **Portable TUI `.exe` (C# Wrapper around `cleaner.ps1`)**
   - Compiles a minimal console launcher that embeds or invokes `cleaner.ps1`.
   - Tradeoff: fast to ship and reuses PowerShell directly, but still renders as a black terminal box and depends on `powershell.exe`.
2. **Portable Desktop GUI `.exe` (C# WinForms Native via `csc.exe`) [SELECTED]**
   - Native Windows desktop app using `System.Windows.Forms`, `System.Drawing`, `Microsoft.Win32`, `System.ServiceProcess`, and `Microsoft.VisualBasic.FileIO` (for Recycle Bin), compiled via `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`.
   - Tradeoff: requires porting scanner/cleaner logic from PowerShell to C# and building a C# test suite, but produces a genuine zero-dependency portable Windows app with familiar controls and safer interactive review.
3. **Full Installer + WPF / .NET 8 Self-Contained App**
   - Tradeoff: requires installing .NET 8 SDK (~200MB), produces huge 60MB+ binary or installed footprint, violating portable simplicity.

## 4. Visual Direction and Antislop Specification

- **Design Read**: Portable Windows system utility for IT technicians and end users, Light-first clean Windows native style with Light/Dark toggle, dial `ENERGY 1 / RHYTHM 1 / MOTION 1`.
- **Typography**: `Segoe UI` (9pt/10pt/12pt) for UI controls; `Consolas` (9pt) strictly for command lines, filesystem paths, and registry paths.
- **Color Palette (WCAG AA >= 4.5:1 normal text, >= 3:1 UI borders)**:
  - Light theme (default): Background `#F8FAFC`, Surface `#FFFFFF`, Border `#CBD5E1`, Text `#0F172A`, Muted `#475569`, Primary Accent `#0F52BA` (text `#FFFFFF`), Danger `#B91C1C` (text `#FFFFFF`), Warning Bg `#FEF3C7` / Text `#78350F`.
  - Dark theme (toggle): Background `#0F172A`, Surface `#1E293B`, Border `#475569`, Text `#F8FAFC`, Muted `#CBD5E1`, Primary Accent `#1D4ED8` (text `#FFFFFF`), Danger `#B91C1C` (text `#FFFFFF`), Warning Bg `#451A03` / Text `#FDE68A`.
- **UI States and Accessibility**:
  - Loading state: progress bar + status label ("Memindai aplikasi terpasang..." / "Memindai sisa residual...") with disabled action buttons (`cursor: not-allowed` equivalent / `UseWaitCursor`) while background task runs.
  - Empty state: clear inline message in list area when search yields 0 items, plus "Reset pencarian" action.
  - Error state: non-crashing inline banner + modal explanation on access denied or exit code `1603`, never silent failure.
  - Keyboard: `Ctrl+F` focuses search box, `Up/Down` navigates list, `Enter` triggers action on selected app, `F5` refreshes list, `Esc` closes modals, logical `TabIndex` order.

## 5. Architecture and File Layout

```text
src/
  app.manifest              # UAC requireAdministrator + Windows 10/11 DPI/compatibility
  Program.cs                # Entry point, DPI init, unhandled exception handler
  Models.cs                 # AppEntry, ResidualReport, RegistryValueItem, CleanupResult
  Theme.cs                  # Light/Dark color tokens and recursive WinForms styling
  SafetyGuards.cs           # Path guard, registry root guard, Control\Class filter guard
  AppScanner.cs             # HKLM/HKCU Uninstall scan, NBSP normalization, orphan detection
  UninstallRunner.cs        # MSI /I->/X rewrite, FortiClient process stop, exit code handling
  ResidualScanner.cs        # Folders, shortcuts, services, Revo-style reg keys & values
  CleanerExecutor.cs        # .reg backup export, Recycle Bin/permanent delete, service delete
  MainForm.cs               # Main window: search, list, details, single-app Uninstall & Clean
  KasperskyAuthDialog.cs    # Masked KLPASSWD + KLLOGIN prompt dialog
  ResidualDialog.cs         # Grouped checkbox preview + backup path + delete
tests/
  CleanerGui.Tests.cs       # Self-contained C# unit test runner (read-only + temp dir/fake tests)
build.bat                   # Compiles dist\CleanerWindows.exe and dist\CleanerGui.Tests.exe, runs tests
```

### Interaction and Execution Contracts (Settled Calls)
- **Single-app flow (`MainForm.cs`)**: Supports single-item selection with one primary action button (`Uninstall & Clean`), matching `cleaner.ps1` parity (no multi-select batch queue). Entries marked `[Sisa Terdeteksi]` skip `UninstallRunner` and open `ResidualScanner` directly.
- **Uninstaller precedence (`UninstallRunner.cs`)**: Prefers `QuietUninstallString` when present (parity with `cleaner.ps1`), otherwise falls back to `UninstallString`, rewriting MSI `/I{GUID}` to `/X{GUID}`. While the external uninstaller runs, `MainForm` disables actions and displays a non-blocking waiting status.
- **Kaspersky auth dialog contract (`KasperskyAuthDialog.cs`)**: Provides optional `KLLOGIN` and masked `KLPASSWD` inputs with two buttons:
  - `Lanjutkan`: runs `msiexec` with credentials if password is non-empty, or without credentials if password is left blank.
  - `Batal` (or `Esc`): aborts the entire uninstall operation and returns to `MainForm` without launching `msiexec` or scanning residuals.

## 6. Safety Mechanisms ("Tidak Beresiko")

1. **System & Kernel Guards (`SafetyGuards.cs`)**:
   - `IsSafeFolderPath`: blocks drive roots, `Windows`, `Program Files`, `Program Files (x86)`, `ProgramData`, `Users`, `System32`, `SysWOW64`, `Drivers`, and user profile root.
   - `IsSafeRegistryKey`: blocks root hives and protected leaf keys (`Microsoft`, `Windows`, `CurrentVersion`, `Classes`, `Services`, `Uninstall`, `Products`, `Features`, `Run`, `RunOnce`, `App Paths`, `Applications`, `EventLog`, `FirewallRules`, `MuiCache`, `SharedDLLs`, `Policies`, `WOW6432Node`, `Software`).
   - `GetClassFilterNames`: reads `HKLM\SYSTEM\CurrentControlSet\Control\Class\*\UpperFilters` and `LowerFilters`; any matching driver name is excluded from service deletion.
   - Active kernel driver guard: Kaspersky drivers (`Type` 1 or 2) whose `.sys` target exists on disk are never force-deleted.
   - Cross-product scoping: `KasperskyAgent` (`NetworkAgent`) and `Kaspersky` (`Endpoint Security`) remain strictly isolated from each other.
2. **Pre-Delete Registry Backup (`CleanerExecutor.cs`)**:
   - Before deleting any selected registry key or value, exports affected target keys and values into a valid Windows Registry Editor Version 5.00 `.reg` file under `%LOCALAPPDATA%\CleanerWindows\Backups\<yyyyMMdd-HHmmss>_<safeAppName>\backup.reg`.
   - Displays the exact backup folder path in the Residual Preview and completion summary with a button to open the backup folder in Explorer.
   - If backup creation fails, aborts registry deletion and reports the error instead of deleting unbacked keys.
3. **Recycle Bin Default for Filesystem (`CleanerExecutor.cs`)**:
   - Folders, files, and shortcuts default to `RecycleOption.SendToRecycleBin` via `Microsoft.VisualBasic.FileIO.FileSystem` so accidental selections can be restored from Recycle Bin.
   - An explicit unchecked checkbox ("Hapus permanen tanpa Recycle Bin") lets advanced users bypass Recycle Bin only when chosen.
4. **Failure-Aware Flow and Defaults (`UninstallRunner.cs`, `ResidualDialog.cs`)**:
   - If the official uninstaller exits with `1602` (cancelled by user), stops immediately and returns to `MainForm` without scanning or deleting residuals.
   - If the official uninstaller exits with any other failure code (outside `0`, `3010`, `1641`, `1602`, e.g., `1603`), displays an error summary (including Safe Mode tool guidance for Kaspersky/FortiClient) and asks the user whether to scan residuals anyway. If the user proceeds, `ResidualDialog` displays a warning banner and leaves **all items in every category unchecked by default** so nothing can be deleted by accident.
   - Only when the official uninstaller succeeded (`0`, `3010`, `1641`) or the entry is `[Sisa Terdeteksi]` are discovered residuals pre-checked for review before the user clicks **Bersihkan Item Terpilih**.

## 7. What Is Left to the Builder

- Exact pixel dimensions, column widths, and responsive anchoring/docking inside `MainForm.cs`, `ResidualDialog.cs`, and `KasperskyAuthDialog.cs` (must prevent clipping on 100%-200% Windows DPI scaling).
- Exact `.reg` v5 serializer / `reg.exe export` fallback implementation details for registry values and keys.
- Exact `build.bat` flags (`/target:winexe`, `/win32manifest:src\app.manifest`, references to `System.Windows.Forms.dll`, `System.Drawing.dll`, `System.ServiceProcess.dll`, `Microsoft.VisualBasic.dll`).
- Updating `.gitignore` to ignore `dist/` build outputs.
