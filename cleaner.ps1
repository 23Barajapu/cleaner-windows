<#
.SYNOPSIS
    Windows Deep Uninstaller TUI - Copot Software Sampai ke Akarnya
.DESCRIPTION
    Aplikasi terminal interaktif native PowerShell untuk mencopot software di Windows
    dan membersihkan seluruh file sisa (AppData, ProgramData, Program Files) dan Registry.
#>

# 1. Elevasi Administrator otomatis
function Ensure-Admin {
    $currentPrincipal = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
    if (-not $currentPrincipal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
        Write-Host "Meminta hak akses Administrator..." -ForegroundColor Yellow
        $processInfo = New-Object System.Diagnostics.ProcessStartInfo
        $processInfo.FileName = "powershell.exe"
        $processInfo.Arguments = "-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`""
        $processInfo.Verb = "runas"
        try {
            [System.Diagnostics.Process]::Start($processInfo) | Out-Null
            Exit
        } catch {
            Write-Host "Gagal memperoleh hak Administrator. Jalankan terminal sebagai Administrator." -ForegroundColor Red
            Pause
            Exit
        }
    }
}

# 2. Scanner Software Terinstall
function Get-InstalledApps {
    $regPaths = @(
        "HKLM:\Software\Microsoft\Windows\CurrentVersion\Uninstall\*",
        "HKLM:\Software\Wow6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*",
        "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\*"
    )
    
    $apps = [System.Collections.Generic.List[PSObject]]::new()
    $seen = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)

    foreach ($path in $regPaths) {
        if (-not (Test-Path (Split-Path $path))) { continue }
        $keys = Get-ItemProperty $path -ErrorAction SilentlyContinue
        foreach ($k in $keys) {
            $name = $k.DisplayName
            if ([string]::IsNullOrWhiteSpace($name)) { continue }
            if ($k.SystemComponent -eq 1 -or $k.ParentKeyName) { continue }
            
            $uninst = $k.UninstallString
            $quiet = $k.QuietUninstallString
            if ([string]::IsNullOrWhiteSpace($uninst) -and [string]::IsNullOrWhiteSpace($quiet)) { continue }
            
            # Key deduplikasi: nama + versi
            $ver = if ($k.DisplayVersion) { $k.DisplayVersion } else { "" }
            $dedupKey = "$name|$ver"
            if ($seen.Contains($dedupKey)) { continue }
            $seen.Add($dedupKey) | Out-Null

            $appObj = [PSCustomObject]@{
                DisplayName         = $name.Trim()
                DisplayVersion      = $ver
                Publisher           = if ($k.Publisher) { $k.Publisher.Trim() } else { "" }
                InstallLocation     = if ($k.InstallLocation) { $k.InstallLocation.Trim() } else { "" }
                UninstallString     = $uninst
                QuietUninstallString= $quiet
                EstimatedSizeKB     = if ($k.EstimatedSize) { [int64]$k.EstimatedSize } else { 0 }
                RegistryPath        = $k.PSPath
                Selected            = $false
            }
            $apps.Add($appObj)
        }
    }

    return ($apps | Sort-Object DisplayName)
}

# 3. Deep Scanner Sisa File & Registry
function Find-Residuals {
    param(
        [Parameter(Mandatory=$true)]
        [PSObject]$App
    )

    $appName = $App.DisplayName
    $publisher = $App.Publisher
    $installLoc = $App.InstallLocation

    # Token nama aplikasi untuk pencocokan folder/registry
    # Buang simbol dan versi angka murni
    $cleanName = ($appName -replace '\(.*\)|\[.*\]|v?\d+(\.\d+)+', '').Trim()
    $nameKeywords = @($cleanName, $appName) | Where-Object { $_.Length -ge 3 } | Select-Object -Unique

    # Filter kata umum yang berisiko bahaya
    $blacklistedNames = @("windows", "microsoft", "system", "program files", "appdata", "local", "roaming", "common files", "temp")
    $nameKeywords = $nameKeywords | Where-Object { $blacklistedNames -notcontains $_.ToLower() }

    $foundFolders = [System.Collections.Generic.List[string]]::new()
    $foundFiles = [System.Collections.Generic.List[string]]::new()
    $foundRegKeys = [System.Collections.Generic.List[string]]::new()
    $foundShortcuts = [System.Collections.Generic.List[string]]::new()

    # Target folder sistem
    $targetDirs = @(
        $env:LOCALAPPDATA,
        $env:APPDATA,
        $env:ProgramData,
        ${env:ProgramFiles},
        ${env:ProgramFiles(x86)},
        "$env:USERPROFILE\.config",
        "$env:USERPROFILE"
    ) | Where-Object { $_ -and (Test-Path $_) }

    function Add-UniquePath($list, $path) {
        if ([string]::IsNullOrWhiteSpace($path)) { return }
        $norm = $path.TrimEnd('\', '/')
        if (-not (Test-Path $norm)) { return }
        if ($norm -match '^[A-Za-z]:$' -or $norm -match '^[A-Za-z]:\\(Program Files|Windows|Users|ProgramData)$') { return }
        if (-not $list.Contains($norm)) {
            $list.Add($norm)
        }
    }

    # Jika InstallLocation valid & masih ada
    if ($installLoc) {
        Add-UniquePath $foundFolders $installLoc
    }

    # Cari di direktori target
    foreach ($base in $targetDirs) {
        foreach ($kw in $nameKeywords) {
            Add-UniquePath $foundFolders (Join-Path $base $kw)
            if ($publisher -and $publisher.Length -ge 3) {
                Add-UniquePath $foundFolders (Join-Path $base "$publisher\$kw")
            }
        }
    }

    # Cari Shortcuts
    $shortcutDirs = @(
        [Environment]::GetFolderPath('Desktop'),
        "$env:PUBLIC\Desktop",
        "$env:APPDATA\Microsoft\Windows\Start Menu\Programs",
        "$env:ProgramData\Microsoft\Windows\Start Menu\Programs"
    ) | Where-Object { $_ -and (Test-Path $_) }

    foreach ($sDir in $shortcutDirs) {
        foreach ($kw in $nameKeywords) {
            $scs = Get-ChildItem -Path $sDir -Filter "*$kw*.lnk" -Recurse -File -ErrorAction SilentlyContinue
            foreach ($s in $scs) {
                if (-not $foundShortcuts.Contains($s.FullName)) {
                    $foundShortcuts.Add($s.FullName)
                }
            }
        }
    }

    # Cari Registry Leftovers
    $regSearchRoots = @(
        "HKCU:\Software",
        "HKLM:\Software",
        "HKLM:\Software\WOW6432Node"
    )

    foreach ($rRoot in $regSearchRoots) {
        if (-not (Test-Path $rRoot)) { continue }
        foreach ($kw in $nameKeywords) {
            $directKey = Join-Path $rRoot $kw
            if (Test-Path $directKey) {
                if (-not $foundRegKeys.Contains($directKey)) {
                    $foundRegKeys.Add($directKey)
                }
            }
            if ($publisher -and $publisher.Length -ge 3) {
                $pubKey = Join-Path $rRoot "$publisher\$kw"
                if (Test-Path $pubKey) {
                    if (-not $foundRegKeys.Contains($pubKey)) {
                        $foundRegKeys.Add($pubKey)
                    }
                }
            }
        }
    }

    return [PSCustomObject]@{
        Folders   = $foundFolders
        Files     = $foundFiles
        Registry  = $foundRegKeys
        Shortcuts = $foundShortcuts
    }
}

# 4. Eksekusi Uninstaller Resmi
function Invoke-AppUninstall {
    param(
        [Parameter(Mandatory=$true)]
        [PSObject]$App
    )

    Clear-Host
    Write-Host "============================================================" -ForegroundColor Cyan
    Write-Host " MENJALANKAN UNINSTALLER RESMI: $($App.DisplayName)" -ForegroundColor Yellow
    Write-Host "============================================================" -ForegroundColor Cyan
    Write-Host ""

    $uninstCmd = if ($App.QuietUninstallString) { $App.QuietUninstallString } else { $App.UninstallString }
    Write-Host "Perintah: $uninstCmd" -ForegroundColor Gray
    Write-Host "Menunggu proses uninstaller selesai..." -ForegroundColor White

    try {
        if ($uninstCmd -match '^"([^"]+)"\s*(.*)$') {
            $exe = $matches[1]
            $argsStr = $matches[2]
            $proc = Start-Process -FilePath $exe -ArgumentList $argsStr -PassThru -Wait -ErrorAction Stop
        } elseif ($uninstCmd -match '^([^\s]+)\s*(.*)$') {
            $exe = $matches[1]
            $argsStr = $matches[2]
            $proc = Start-Process -FilePath $exe -ArgumentList $argsStr -PassThru -Wait -ErrorAction Stop
        } else {
            $proc = Start-Process -FilePath $uninstCmd -PassThru -Wait -ErrorAction Stop
        }
        Write-Host "Uninstaller standar selesai (Exit code: $($proc.ExitCode))." -ForegroundColor Green
    } catch {
        Write-Host "Gagal mengeksekusi langsung via Start-Process. Mencoba via cmd..." -ForegroundColor Yellow
        cmd.exe /c "$uninstCmd"
    }

    Start-Sleep -Seconds 2
}

# 5. Deep Cleaner Execution
function Clean-Residuals {
    param(
        [Parameter(Mandatory=$true)]
        [PSObject]$App
    )

    Clear-Host
    Write-Host "============================================================" -ForegroundColor Cyan
    Write-Host " DEEP SCAN SISA RESIDUAL (MENCARI SAMPAI KE AKAR): $($App.DisplayName)" -ForegroundColor Yellow
    Write-Host "============================================================" -ForegroundColor Cyan
    Write-Host ""

    $residuals = Find-Residuals -App $App

    $hasResiduals = ($residuals.Folders.Count + $residuals.Files.Count + $residuals.Registry.Count + $residuals.Shortcuts.Count) -gt 0

    if (-not $hasResiduals) {
        Write-Host "[OK] Tidak ditemukan sisa folder, registry, atau shortcut!" -ForegroundColor Green
        Write-Host ""
        Write-Host "Tekan sembarang tombol untuk kembali..." -ForegroundColor Gray
        [Console]::ReadKey($true) | Out-Null
        return
    }

    Write-Host "Ditemukan sisa komponen berikut:" -ForegroundColor White
    Write-Host ""

    if ($residuals.Folders.Count -gt 0) {
        Write-Host "[Direktori Sisa]:" -ForegroundColor Red
        foreach ($f in $residuals.Folders) {
            Write-Host "  [-] $f" -ForegroundColor DarkRed
        }
    }

    if ($residuals.Registry.Count -gt 0) {
        Write-Host "[Registry Key Sisa]:" -ForegroundColor Magenta
        foreach ($r in $residuals.Registry) {
            Write-Host "  [-] $r" -ForegroundColor DarkMagenta
        }
    }

    if ($residuals.Shortcuts.Count -gt 0) {
        Write-Host "[Shortcut Sisa]:" -ForegroundColor Yellow
        foreach ($s in $residuals.Shortcuts) {
            Write-Host "  [-] $s" -ForegroundColor DarkYellow
        }
    }

    Write-Host ""
    Write-Host "------------------------------------------------------------" -ForegroundColor Gray
    $confirm = Read-Host "Hapus semua sisa di atas sampai bersih? (Y/N)"
    
    if ($confirm -match '^[Yy]') {
        Write-Host ""
        Write-Host "Membersihkan sisa..." -ForegroundColor Yellow

        # Hapus Direktori
        foreach ($f in $residuals.Folders) {
            try {
                if (Test-Path $f) {
                    Remove-Item -Path $f -Recurse -Force -ErrorAction Stop
                    Write-Host "  [TERHAPUS] Folder: $f" -ForegroundColor Green
                }
            } catch {
                Write-Host "  [GAGAL] Folder: $f ($($_.Exception.Message))" -ForegroundColor Red
            }
        }

        # Hapus Registry
        foreach ($r in $residuals.Registry) {
            try {
                if (Test-Path $r) {
                    Remove-Item -Path $r -Recurse -Force -ErrorAction Stop
                    Write-Host "  [TERHAPUS] Registry: $r" -ForegroundColor Green
                }
            } catch {
                Write-Host "  [GAGAL] Registry: $r ($($_.Exception.Message))" -ForegroundColor Red
            }
        }

        # Hapus Shortcuts
        foreach ($s in $residuals.Shortcuts) {
            try {
                if (Test-Path $s) {
                    Remove-Item -Path $s -Force -ErrorAction Stop
                    Write-Host "  [TERHAPUS] Shortcut: $s" -ForegroundColor Green
                }
            } catch {
                Write-Host "  [GAGAL] Shortcut: $s ($($_.Exception.Message))" -ForegroundColor Red
            }
        }

        Write-Host ""
        Write-Host "[SUKSES] Seluruh sisa aplikasi berhasil dibersihkan sampai ke akarnya!" -ForegroundColor Green
    } else {
        Write-Host "[DIBATALKAN] Pembersihan sisa dilewati." -ForegroundColor Yellow
    }

    Write-Host ""
    Write-Host "Tekan sembarang tombol untuk kembali ke menu..." -ForegroundColor Gray
    [Console]::ReadKey($true) | Out-Null
}

# 6. Terminal UI (TUI) Menu Utama
function Show-TUI {
    $apps = Get-InstalledApps
    $filterText = ""
    $selectedIndex = 0
    $pageOffset = 0
    $windowHeight = $Host.UI.RawUI.WindowSize.Height
    $pageSize = [Math]::Max(10, $windowHeight - 12)

    [Console]::CursorVisible = $false

    while ($true) {
        # Filter daftar
        $filtered = if ([string]::IsNullOrWhiteSpace($filterText)) {
            $apps
        } else {
            $apps | Where-Object {
                $_.DisplayName -like "*$filterText*" -or
                $_.Publisher -like "*$filterText*"
            }
        }

        $totalCount = $filtered.Count
        if ($selectedIndex -ge $totalCount) {
            $selectedIndex = [Math]::Max(0, $totalCount - 1)
        }
        if ($selectedIndex -lt 0) {
            $selectedIndex = 0
        }

        # Adjust page scroll
        if ($selectedIndex -lt $pageOffset) {
            $pageOffset = $selectedIndex
        } elseif ($selectedIndex -ge ($pageOffset + $pageSize)) {
            $pageOffset = $selectedIndex - $pageSize + 1
        }

        Clear-Host
        # Header TUI
        Write-Host "================================================================================" -ForegroundColor Cyan
        Write-Host "  WINDOWS DEEP UNINSTALLER & ROOT CLEANER (TUI)" -ForegroundColor White -BackgroundColor DarkBlue
        Write-Host "================================================================================" -ForegroundColor Cyan
        Write-Host " [Ketik]: Filter/Cari | [Panah Atas/Bawah]: Pilih | [Enter]: Uninstall & Deep Clean" -ForegroundColor Gray
        Write-Host " [F5/R]: Refresh      | [Backspace]: Hapus Huruf | [Esc/Q]: Keluar" -ForegroundColor Gray
        Write-Host "--------------------------------------------------------------------------------" -ForegroundColor DarkGray
        
        # Search Box
        Write-Host -NoNewline " Cari: " -ForegroundColor Yellow
        if ($filterText) {
            Write-Host "$filterText" -ForegroundColor White -BackgroundColor DarkCyan
        } else {
            Write-Host "(Ketik untuk mencari aplikasi...)" -ForegroundColor DarkGray
        }
        Write-Host " Total Ditemukan: $totalCount software" -ForegroundColor Cyan
        Write-Host "--------------------------------------------------------------------------------" -ForegroundColor DarkGray

        # Item List
        if ($totalCount -eq 0) {
            Write-Host "  (Tidak ada aplikasi yang cocok dengan pencarian)" -ForegroundColor Red
        } else {
            $endIndex = [Math]::Min($totalCount - 1, $pageOffset + $pageSize - 1)
            for ($i = $pageOffset; $i -le $endIndex; $i++) {
                $item = $filtered[$i]
                $isCurrent = ($i -eq $selectedIndex)

                $prefix = if ($isCurrent) { " > " } else { "   " }
                $nameDisplay = if ($item.DisplayName.Length -gt 48) { $item.DisplayName.Substring(0, 45) + "..." } else { $item.DisplayName.PadRight(48) }
                $verDisplay = if ($item.DisplayVersion.Length -gt 12) { $item.DisplayVersion.Substring(0, 9) + "..." } else { $item.DisplayVersion.PadRight(12) }

                $sizeMB = if ($item.EstimatedSizeKB -gt 0) {
                    "{0:N1} MB" -f ($item.EstimatedSizeKB / 1024)
                } else {
                    "-"
                }
                $sizeDisplay = $sizeMB.PadLeft(10)

                $lineText = "$prefix$nameDisplay  $verDisplay  $sizeDisplay"

                if ($isCurrent) {
                    Write-Host $lineText -ForegroundColor Black -BackgroundColor Cyan
                } else {
                    Write-Host $lineText -ForegroundColor White
                }
            }
        }

        # Detail Box di bawah
        Write-Host "--------------------------------------------------------------------------------" -ForegroundColor DarkGray
        if ($totalCount -gt 0 -and $selectedIndex -lt $totalCount) {
            $sel = $filtered[$selectedIndex]
            $pub = if ($sel.Publisher) { $sel.Publisher } else { "-" }
            $loc = if ($sel.InstallLocation) { $sel.InstallLocation } else { "-" }
            Write-Host " Publisher : $pub" -ForegroundColor Gray
            Write-Host " Lokasi    : $loc" -ForegroundColor Gray
        } else {
            Write-Host ""
            Write-Host ""
        }
        Write-Host "================================================================================" -ForegroundColor Cyan

        # Handle Keyboard Input
        $key = [Console]::ReadKey($true)

        switch ($key.Key) {
            "UpArrow" {
                if ($selectedIndex -gt 0) { $selectedIndex-- }
            }
            "DownArrow" {
                if ($selectedIndex -lt ($totalCount - 1)) { $selectedIndex++ }
            }
            "PageUp" {
                $selectedIndex = [Math]::Max(0, $selectedIndex - $pageSize)
            }
            "PageDown" {
                $selectedIndex = [Math]::Min([Math]::Max(0, $totalCount - 1), $selectedIndex + $pageSize)
            }
            "Home" {
                $selectedIndex = 0
            }
            "End" {
                $selectedIndex = [Math]::Max(0, $totalCount - 1)
            }
            "Backspace" {
                if ($filterText.Length -gt 0) {
                    $filterText = $filterText.Substring(0, $filterText.Length - 1)
                    $selectedIndex = 0
                    $pageOffset = 0
                }
            }
            "Escape" {
                [Console]::CursorVisible = $true
                Clear-Host
                return
            }
            "Enter" {
                if ($totalCount -gt 0 -and $selectedIndex -lt $totalCount) {
                    $targetApp = $filtered[$selectedIndex]
                    [Console]::CursorVisible = $true
                    
                    # Konfirmasi eksekusi
                    Clear-Host
                    Write-Host "============================================================" -ForegroundColor Yellow
                    Write-Host " KONFIRMASI PENCABUTAN & DEEP CLEAN" -ForegroundColor White -BackgroundColor DarkRed
                    Write-Host "============================================================" -ForegroundColor Yellow
                    Write-Host " Aplikasi  : $($targetApp.DisplayName)" -ForegroundColor White
                    Write-Host " Publisher : $($targetApp.Publisher)" -ForegroundColor Gray
                    Write-Host " Versi     : $($targetApp.DisplayVersion)" -ForegroundColor Gray
                    Write-Host "------------------------------------------------------------" -ForegroundColor Gray
                    Write-Host " Proses:" -ForegroundColor Cyan
                    Write-Host "  1. Menjalankan uninstaller resmi software." -ForegroundColor White
                    Write-Host "  2. Memindai & menghapus sisa file di AppData, ProgramData, dll." -ForegroundColor White
                    Write-Host "  3. Memindai & menghapus sisa registry key HKCU/HKLM." -ForegroundColor White
                    Write-Host "------------------------------------------------------------" -ForegroundColor Gray
                    $ans = Read-Host "Lanjutkan proses uninstall? (Y/N)"
                    
                    if ($ans -match '^[Yy]') {
                        Invoke-AppUninstall -App $targetApp
                        Clean-Residuals -App $targetApp
                        # Refresh list setelah uninstall
                        $apps = Get-InstalledApps
                        $selectedIndex = 0
                        $pageOffset = 0
                    }
                    [Console]::CursorVisible = $false
                }
            }
            default {
                if ($key.KeyChar -eq 'q' -or $key.KeyChar -eq 'Q') {
                    if ([string]::IsNullOrEmpty($filterText)) {
                        [Console]::CursorVisible = $true
                        Clear-Host
                        return
                    } else {
                        $filterText += $key.KeyChar
                        $selectedIndex = 0
                        $pageOffset = 0
                    }
                } elseif ($key.Key -eq "F5" -or ($key.KeyChar -eq 'r' -and [string]::IsNullOrEmpty($filterText))) {
                    $apps = Get-InstalledApps
                    $selectedIndex = 0
                    $pageOffset = 0
                } elseif (-not [char]::IsControl($key.KeyChar)) {
                    $filterText += $key.KeyChar
                    $selectedIndex = 0
                    $pageOffset = 0
                }
            }
        }
    }
}

# Entry point
if ($MyInvocation.InvocationName -ne '.') {
    Ensure-Admin
    Show-TUI
}

