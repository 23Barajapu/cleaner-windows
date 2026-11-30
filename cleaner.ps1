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

function Normalize-AppText {
    param([string]$Text)
    if ([string]::IsNullOrWhiteSpace($Text)) { return "" }
    return ($Text -replace '[\u00A0\s]+', ' ').Trim()
}

function Get-AppVendorKind {
    param([Parameter(Mandatory=$true)][PSObject]$App)
    $haystack = "$($App.DisplayName) $($App.Publisher)"
    if ($haystack -match 'FortiClient|Fortinet') { return 'Fortinet' }
    if ($haystack -match 'Kaspersky') {
        if ($haystack -match 'Network\s*Agent|klnagent') { return 'KasperskyAgent' }
        return 'Kaspersky'
    }
    return $null
}

function Resolve-UninstallCommand {
    param([string]$Command)
    if ([string]::IsNullOrWhiteSpace($Command)) { return "" }
    # Some MSI entries (e.g. Kaspersky Network Agent) register /I instead of /X, which launches Repair instead of Uninstall.
    if ($Command -match '(?i)^(.*?\bmsiexec(?:\.exe)?\b[^\r\n]*?)\s+/I\s*(\{[0-9A-Fa-f-]+\})(.*)$') {
        return "$($matches[1]) /X$($matches[2])$($matches[3])"
    }
    return $Command
}

function Get-ClassFilterNames {
    $filters = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
    $classKeys = Get-ItemProperty "HKLM:\SYSTEM\CurrentControlSet\Control\Class\*" -ErrorAction SilentlyContinue
    foreach ($ck in $classKeys) {
        foreach ($prop in @($ck.UpperFilters, $ck.LowerFilters)) {
            foreach ($item in @($prop)) {
                if (-not [string]::IsNullOrWhiteSpace($item)) {
                    $filters.Add($item.Trim()) | Out-Null
                }
            }
        }
    }
    return $filters
}

function Get-VendorServices {
    param([Parameter(Mandatory=$true)][string]$VendorKind)

    $svcRoot = "HKLM:\SYSTEM\CurrentControlSet\Services"
    if (-not (Test-Path $svcRoot)) { return @() }

    $pattern = switch ($VendorKind) {
        'Fortinet'       { '^(FA_Scheduler|FCT_SecSvr|Forti|ftvnic|fortisniff)' }
        'KasperskyAgent' { '^klnagent$' }
        'Kaspersky'      { '^(AVP|avpsus|ksnproxy|klnagent|kl)' }
        default          { return @() }
    }

    $classFilters = Get-ClassFilterNames
    $results = [System.Collections.Generic.List[string]]::new()
    $entries = Get-ChildItem -Path $svcRoot -ErrorAction SilentlyContinue | Where-Object { $_.PSChildName -match $pattern }
    foreach ($entry in $entries) {
        $svcName = $entry.PSChildName
        # Never remove a driver still referenced by device class UpperFilters/LowerFilters (prevents input/boot loss).
        if ($classFilters.Contains($svcName)) { continue }

        $props = Get-ItemProperty -Path $entry.PSPath -ErrorAction SilentlyContinue
        if ($VendorKind -eq 'Kaspersky' -and $svcName -match '^kl' -and $svcName -ne 'klnagent') {
            $img = [string]$props.ImagePath
            if ($img -notmatch 'Kaspersky|KES|KLIF|klbackup|klflt|klhk|klim6|klpd|klpnp|klupd|kltap|klkbd|klmou|kldisk') { continue }
            if ($props.Type -in @(1, 2)) {
                $resolved = ($img -replace '^"([^"]+)".*$', '$1' -replace '^\\SystemRoot\\', "$env:SystemRoot\" -replace '^system32\\', "$env:SystemRoot\System32\").Trim()
                if ($resolved -and (Test-Path $resolved)) { continue }
            }
        }
        if (-not $results.Contains($svcName)) {
            $results.Add($svcName)
        }
    }
    return $results
}

function Get-OrphanVendorApps {
    param([Parameter(Mandatory=$true)]$ExistingApps)

    $orphans = [System.Collections.Generic.List[PSObject]]::new()
    $specs = @(
        @{
            Vendor      = 'Fortinet'
            DisplayName = 'Fortinet / FortiClient [Sisa Terdeteksi]'
            Publisher   = 'Fortinet Inc.'
            Paths       = @("$env:ProgramFiles\Fortinet", "${env:ProgramFiles(x86)}\Fortinet", "$env:ProgramData\Fortinet")
            RegKeys     = @("HKLM:\SOFTWARE\Fortinet", "HKLM:\SOFTWARE\WOW6432Node\Fortinet", "HKCU:\SOFTWARE\Fortinet")
        },
        @{
            Vendor      = 'Kaspersky'
            DisplayName = 'Kaspersky [Sisa Terdeteksi]'
            Publisher   = 'AO Kaspersky Lab'
            Paths       = @("$env:ProgramFiles\Kaspersky Lab", "${env:ProgramFiles(x86)}\Kaspersky Lab", "$env:ProgramData\Kaspersky Lab")
            RegKeys     = @("HKLM:\SOFTWARE\KasperskyLab", "HKLM:\SOFTWARE\WOW6432Node\KasperskyLab", "HKCU:\SOFTWARE\KasperskyLab")
        }
    )

    foreach ($spec in $specs) {
        $hasInstalled = $ExistingApps | Where-Object { (Get-AppVendorKind $_) -match "^$($spec.Vendor)" } | Select-Object -First 1
        if ($hasInstalled) { continue }

        $foundPath = $spec.Paths | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
        $foundReg  = $spec.RegKeys | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
        $foundSvc  = Get-VendorServices -VendorKind $spec.Vendor | Select-Object -First 1

        if ($foundPath -or $foundReg -or $foundSvc) {
            $orphans.Add([PSCustomObject]@{
                DisplayName          = $spec.DisplayName
                DisplayVersion       = "-"
                Publisher            = $spec.Publisher
                InstallLocation      = if ($foundPath) { $foundPath } else { "" }
                UninstallString      = ""
                QuietUninstallString = ""
                EstimatedSizeKB      = [int64]0
                RegistryPath         = ""
                Selected             = $false
                IsOrphan             = $true
            })
        }
    }
    return $orphans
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
            $name = Normalize-AppText $k.DisplayName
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
                DisplayName         = $name
                DisplayVersion      = $ver
                Publisher           = Normalize-AppText $k.Publisher
                InstallLocation     = if ($k.InstallLocation) { $k.InstallLocation.Trim() } else { "" }
                UninstallString     = $uninst
                QuietUninstallString= $quiet
                EstimatedSizeKB     = if ($k.EstimatedSize) { [int64]$k.EstimatedSize } else { 0 }
                RegistryPath        = $k.PSPath
                Selected            = $false
                IsOrphan            = $false
            }
            $apps.Add($appObj)
        }
    }

    foreach ($orphan in (Get-OrphanVendorApps -ExistingApps $apps)) {
        $apps.Add($orphan)
    }

    return ($apps | Sort-Object DisplayName)
}

function Test-SafeRegistryKey {
    param([string]$Path)
    if ([string]::IsNullOrWhiteSpace($Path)) { return $false }
    $norm = $Path -replace '^Microsoft\.PowerShell\.Core\\Registry::HKEY_LOCAL_MACHINE\\', 'HKLM:\' `
                  -replace '^Microsoft\.PowerShell\.Core\\Registry::HKEY_CURRENT_USER\\', 'HKCU:\'
    $norm = $norm.TrimEnd('\')
    if ($norm -notmatch '^HK(LM|CU):\\[^\\]+\\[^\\]+') { return $false }

    $protectedLeaf = '(?i)\\(Microsoft|Windows|CurrentVersion|Classes|Services|Uninstall|Products|Features|Run|RunOnce|App Paths|Applications|EventLog|Application|System|Explorer|StartupApproved|SharedDLLs|FirewallRules|MuiCache|Policies|WOW6432Node|Software)$'
    if ($norm -match $protectedLeaf) { return $false }
    return $true
}

function Convert-GuidToPacked {
    param([string]$Guid)
    if ($Guid -notmatch '\{([0-9A-Fa-f]{8})-([0-9A-Fa-f]{4})-([0-9A-Fa-f]{4})-([0-9A-Fa-f]{4})-([0-9A-Fa-f]{12})\}') {
        return $null
    }
    $rev = {
        param([string]$s)
        $chars = $s.ToCharArray()
        [Array]::Reverse($chars)
        return (-join $chars)
    }
    $swapPairs = {
        param([string]$s)
        $out = ""
        for ($i = 0; $i -lt $s.Length; $i += 2) {
            $out += $s[$i + 1] + $s[$i]
        }
        return $out
    }
    return ((& $rev $matches[1]) + (& $rev $matches[2]) + (& $rev $matches[3]) + (& $swapPairs $matches[4]) + (& $swapPairs $matches[5])).ToUpperInvariant()
}

function Find-DeepRegistryResiduals {
    param(
        [Parameter(Mandatory=$true)][PSObject]$App,
        [string]$VendorKind,
        [string[]]$Keywords,
        [System.Collections.Generic.List[string]]$FoundKeys,
        [System.Collections.Generic.List[PSObject]]$FoundValues
    )

    function Add-SafeRegKey($keyPath) {
        if (-not (Test-SafeRegistryKey $keyPath)) { return }
        if (-not (Test-Path -LiteralPath $keyPath)) { return }
        $cleanPath = $keyPath -replace '^Microsoft\.PowerShell\.Core\\Registry::HKEY_LOCAL_MACHINE\\', 'HKLM:\' `
                              -replace '^Microsoft\.PowerShell\.Core\\Registry::HKEY_CURRENT_USER\\', 'HKCU:\'
        if (-not $FoundKeys.Contains($cleanPath)) {
            $FoundKeys.Add($cleanPath)
        }
    }

    $longKeywords = @($Keywords | Where-Object { $_.Length -ge 5 })
    $escapedKws = @($longKeywords | ForEach-Object { [regex]::Escape($_) })
    $matchRegex = switch ($VendorKind) {
        'Fortinet'       { 'FortiClient|Fortinet|FA_Scheduler|FCT_SecSvr' }
        'KasperskyAgent' { 'Network\s*Agent|klnagent' }
        'Kaspersky'      { 'Kaspersky\s*Endpoint|KasperskyLab|avp\.exe|avpsus|ksnproxy|\bKES\b' }
        default {
            if ($escapedKws.Count -gt 0) { ($escapedKws -join '|') } else { $null }
        }
    }

    # Collect MSI ProductCodes so Installer\Products, Features, and UserData keys are matched precisely.
    $packedGuids = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
    foreach ($src in @($App.UninstallString, $App.QuietUninstallString, $App.RegistryPath)) {
        if ($src -match '(\{[0-9A-Fa-f]{8}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{12}\})') {
            $pk = Convert-GuidToPacked $matches[1]
            if ($pk) { $packedGuids.Add($pk) | Out-Null }
        }
    }

    $uninstallRoots = @(
        "HKLM:\Software\Microsoft\Windows\CurrentVersion\Uninstall",
        "HKLM:\Software\Wow6432Node\Microsoft\Windows\CurrentVersion\Uninstall",
        "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall"
    )
    foreach ($uRoot in $uninstallRoots) {
        if (-not (Test-Path $uRoot)) { continue }
        foreach ($sub in (Get-ChildItem -Path $uRoot -ErrorAction SilentlyContinue)) {
            $props = Get-ItemProperty -LiteralPath $sub.PSPath -ErrorAction SilentlyContinue
            $dName = Normalize-AppText $props.DisplayName
            $isMatch = $false

            if ($App.DisplayName -and -not $App.IsOrphan -and $dName -eq $App.DisplayName) {
                $isMatch = $true
            } elseif ($VendorKind -eq 'Fortinet' -and ($dName -match 'FortiClient|Fortinet' -or $sub.PSChildName -match 'Forti')) {
                $isMatch = $true
            } elseif ($VendorKind -eq 'KasperskyAgent' -and ($dName -match 'Network\s*Agent' -or $sub.PSChildName -match 'BCF4CF24-88AB-45E1-A6E6-40C8278A70C5')) {
                $isMatch = $true
            } elseif ($VendorKind -eq 'Kaspersky' -and ($dName -match 'Kaspersky.*Endpoint' -or $sub.PSChildName -match 'C3CCF7FB-0F9D-453C-B061-6A388FEAF6A|00000001-0F9D-453C-B061-6A388FEAF6A5')) {
                $isMatch = $true
            }

            if ($isMatch) {
                Add-SafeRegKey $sub.PSPath
                if ($sub.PSChildName -match '(\{[0-9A-Fa-f-]{36}\})') {
                    $pk = Convert-GuidToPacked $matches[1]
                    if ($pk) { $packedGuids.Add($pk) | Out-Null }
                }
            }
        }
    }

    $msiRoots = @(
        "HKLM:\Software\Classes\Installer\Products",
        "HKLM:\Software\Classes\Installer\Features",
        "HKLM:\Software\Microsoft\Windows\CurrentVersion\Installer\UserData\S-1-5-18\Products"
    )
    foreach ($mRoot in $msiRoots) {
        if (-not (Test-Path $mRoot)) { continue }
        foreach ($sub in (Get-ChildItem -Path $mRoot -ErrorAction SilentlyContinue)) {
            $isMsiMatch = $packedGuids.Contains($sub.PSChildName)
            if (-not $isMsiMatch -and $matchRegex) {
                $pProps = Get-ItemProperty -LiteralPath $sub.PSPath -ErrorAction SilentlyContinue
                $iProps = Get-ItemProperty -LiteralPath (Join-Path $sub.PSPath "InstallProperties") -ErrorAction SilentlyContinue
                $mText = "$($pProps.ProductName) $($iProps.DisplayName)"
                if ($mText -match $matchRegex) { $isMsiMatch = $true }
            }
            if ($isMsiMatch) {
                Add-SafeRegKey $sub.PSPath
            }
        }
    }

    if ($matchRegex) {
        $subkeyRoots = @(
            "HKCU:\Software",
            "HKLM:\Software",
            "HKLM:\Software\WOW6432Node",
            "HKLM:\Software\Microsoft\Windows\CurrentVersion\App Paths",
            "HKCU:\Software\Microsoft\Windows\CurrentVersion\App Paths",
            "HKLM:\Software\Classes\Applications",
            "HKCU:\Software\Classes\Applications",
            "HKLM:\SYSTEM\CurrentControlSet\Services\EventLog\Application",
            "HKLM:\SYSTEM\CurrentControlSet\Services\EventLog\System"
        )
        foreach ($sRoot in $subkeyRoots) {
            if (-not (Test-Path $sRoot)) { continue }
            foreach ($sub in (Get-ChildItem -Path $sRoot -ErrorAction SilentlyContinue)) {
                if ($VendorKind -eq 'Kaspersky' -and $sub.PSChildName -eq 'KasperskyLab') { continue }
                if ($sub.PSChildName -match $matchRegex) {
                    Add-SafeRegKey $sub.PSPath
                }
            }
        }
    }

    $installLoc = $App.InstallLocation
    $locRegex = if ($installLoc -and $installLoc.Length -ge 6) { [regex]::Escape($installLoc.TrimEnd('\', '/')) } else { $null }
    $valueMatchRegex = if ($matchRegex -and $locRegex) { "$matchRegex|$locRegex" } elseif ($matchRegex) { $matchRegex } else { $locRegex }

    if ($valueMatchRegex) {
        $valueRoots = @(
            "HKLM:\Software\Microsoft\Windows\CurrentVersion\Run",
            "HKLM:\Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run",
            "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run",
            "HKLM:\Software\Microsoft\Windows\CurrentVersion\RunOnce",
            "HKCU:\Software\Microsoft\Windows\CurrentVersion\RunOnce",
            "HKLM:\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run",
            "HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run",
            "HKLM:\Software\Microsoft\Windows\CurrentVersion\SharedDLLs",
            "HKCU:\Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Compatibility Assistant\Store",
            "HKCU:\Software\Classes\Local Settings\Software\Microsoft\Windows\Shell\MuiCache",
            "HKLM:\SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy\FirewallRules"
        )
        $seenValues = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
        foreach ($vRoot in $valueRoots) {
            if (-not (Test-Path $vRoot)) { continue }
            $item = Get-Item -LiteralPath $vRoot -ErrorAction SilentlyContinue
            if (-not $item) { continue }
            foreach ($valName in $item.GetValueNames()) {
                if ([string]::IsNullOrEmpty($valName)) { continue }
                $rawVal = $item.GetValue($valName, "", [Microsoft.Win32.RegistryValueOptions]::DoNotExpandEnvironmentNames)
                $valStr = if ($rawVal -is [byte[]]) { "" } else { [string]$rawVal }
                if ($valName -match $valueMatchRegex -or $valStr -match $valueMatchRegex) {
                    $sig = "$vRoot|$valName"
                    if ($seenValues.Add($sig)) {
                        $FoundValues.Add([PSCustomObject]@{
                            Path = $vRoot
                            Name = $valName
                        })
                    }
                }
            }
        }
    }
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
    $foundRegValues = [System.Collections.Generic.List[PSObject]]::new()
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

    $vendorKind = Get-AppVendorKind -App $App
    $foundServices = [System.Collections.Generic.List[string]]::new()

    if ($vendorKind -eq 'Fortinet') {
        foreach ($base in $targetDirs) {
            Add-UniquePath $foundFolders (Join-Path $base "Fortinet")
            Add-UniquePath $foundFolders (Join-Path $base "FortiClient")
        }
    } elseif ($vendorKind -eq 'KasperskyAgent') {
        foreach ($base in $targetDirs) {
            Add-UniquePath $foundFolders (Join-Path $base "Kaspersky Lab\NetworkAgent")
        }
    } elseif ($vendorKind -eq 'Kaspersky') {
        foreach ($base in $targetDirs) {
            $klRoot = Join-Path $base "Kaspersky Lab"
            if (Test-Path $klRoot) {
                $subDirs = Get-ChildItem -Path $klRoot -Directory -ErrorAction SilentlyContinue
                $hasAgent = $subDirs | Where-Object { $_.Name -eq 'NetworkAgent' }
                if (-not $hasAgent) {
                    Add-UniquePath $foundFolders $klRoot
                } else {
                    foreach ($sd in $subDirs) {
                        if ($sd.Name -ne 'NetworkAgent') {
                            Add-UniquePath $foundFolders $sd.FullName
                        }
                    }
                }
            }
            Add-UniquePath $foundFolders (Join-Path $base "Kaspersky Lab Setup Files")
        }
    }

    if ($vendorKind) {
        foreach ($svc in (Get-VendorServices -VendorKind $vendorKind)) {
            if (-not $foundServices.Contains($svc)) {
                $foundServices.Add($svc)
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

        if ($vendorKind -eq 'Fortinet') {
            foreach ($vk in @("Fortinet", "FortiClient")) {
                $vp = Join-Path $rRoot $vk
                if ((Test-Path $vp) -and (-not $foundRegKeys.Contains($vp))) {
                    $foundRegKeys.Add($vp)
                }
            }
        } elseif ($vendorKind -eq 'KasperskyAgent') {
            $agentKey = Join-Path $rRoot "KasperskyLab\Components\34\1103"
            if ((Test-Path $agentKey) -and (-not $foundRegKeys.Contains($agentKey))) {
                $foundRegKeys.Add($agentKey)
            }
        } elseif ($vendorKind -eq 'Kaspersky') {
            $klReg = Join-Path $rRoot "KasperskyLab"
            if (Test-Path $klReg) {
                $agentStillExists = Test-Path "HKLM:\SYSTEM\CurrentControlSet\Services\klnagent"
                if (-not $agentStillExists) {
                    if (-not $foundRegKeys.Contains($klReg)) {
                        $foundRegKeys.Add($klReg)
                    }
                } else {
                    foreach ($sub in (Get-ChildItem -Path $klReg -ErrorAction SilentlyContinue)) {
                        $subNorm = $sub.PSPath -replace '^Microsoft\.PowerShell\.Core\\Registry::HKEY_LOCAL_MACHINE\\', 'HKLM:\' `
                                               -replace '^Microsoft\.PowerShell\.Core\\Registry::HKEY_CURRENT_USER\\', 'HKCU:\'
                        if ($sub.PSChildName -ne 'Components' -and (Test-SafeRegistryKey $subNorm) -and (-not $foundRegKeys.Contains($subNorm))) {
                            $foundRegKeys.Add($subNorm)
                        }
                    }
                }
            }
        }
    }

    Find-DeepRegistryResiduals -App $App -VendorKind $vendorKind -Keywords $nameKeywords -FoundKeys $foundRegKeys -FoundValues $foundRegValues

    return [PSCustomObject]@{
        Folders        = $foundFolders
        Files          = $foundFiles
        Registry       = $foundRegKeys
        RegistryValues = $foundRegValues
        Shortcuts      = $foundShortcuts
        Services       = $foundServices
    }
}

function Stop-VendorProcesses {
    param([string]$VendorKind)
    if ($VendorKind -ne 'Fortinet') { return }
    # Stop user-mode FortiClient processes that commonly trigger MSI 1603 file-in-use locks.
    $names = @('FortiTray', 'FortiClient', 'FortiSSLVPNdaemon', 'FortiESNAC', 'FCAuth', 'scheduler', 'Fct_SecSvr')
    foreach ($n in $names) {
        Get-Process -Name $n -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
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

    $rawCmd = if ($App.QuietUninstallString) { $App.QuietUninstallString } else { $App.UninstallString }
    if ($App.IsOrphan -or [string]::IsNullOrWhiteSpace($rawCmd)) {
        Write-Host "Tidak ada uninstaller resmi (entri sisa). Lanjut ke pembersihan residual..." -ForegroundColor Yellow
        Start-Sleep -Seconds 1
        return 0
    }

    $vendorKind = Get-AppVendorKind -App $App
    $uninstCmd = Resolve-UninstallCommand -Command $rawCmd

    if ($vendorKind -eq 'Fortinet') {
        Write-Host "Menghentikan proses aktif FortiClient sebelum uninstall..." -ForegroundColor Yellow
        Stop-VendorProcesses -VendorKind $vendorKind
    }

    $extraMsiArgs = ""
    if ($vendorKind -in @('Kaspersky', 'KasperskyAgent') -and $uninstCmd -match '(?i)\bmsiexec') {
        Write-Host "Kaspersky mungkin dilindungi password uninstall dari administrator." -ForegroundColor Yellow
        $klLogin = Read-Host "Masukkan KLLOGIN (kosongkan jika tidak ada)"
        $klPassSec = Read-Host "Masukkan KLPASSWD (kosongkan jika tidak ada)" -AsSecureString
        if ($klPassSec -and $klPassSec.Length -gt 0) {
            $bstr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($klPassSec)
            try {
                $klPass = [Runtime.InteropServices.Marshal]::PtrToStringAuto($bstr)
                $safePass = $klPass.Replace('"', '""')
                if (-not [string]::IsNullOrWhiteSpace($klLogin)) {
                    $safeLogin = $klLogin.Trim().Replace('"', '""')
                    $extraMsiArgs = " KLLOGIN=`"$safeLogin`" KLPASSWD=`"$safePass`" /qn /norestart"
                } else {
                    $extraMsiArgs = " KLPASSWD=`"$safePass`" /qn /norestart"
                }
            } finally {
                [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($bstr)
            }
        }
    }

    $fullCmd = "$uninstCmd$extraMsiArgs".Trim()
    $displayCmd = if ($extraMsiArgs) { "$uninstCmd [dengan kredensial Kaspersky]" } else { $fullCmd }
    Write-Host "Perintah: $displayCmd" -ForegroundColor Gray
    Write-Host "Menunggu proses uninstaller selesai..." -ForegroundColor White

    $exitCode = 0
    try {
        if ($fullCmd -match '^"([^"]+)"\s*(.*)$') {
            $exe = $matches[1]
            $argsStr = $matches[2]
            $proc = Start-Process -FilePath $exe -ArgumentList $argsStr -PassThru -Wait -ErrorAction Stop
        } elseif ($fullCmd -match '^([^\s]+)\s*(.*)$') {
            $exe = $matches[1]
            $argsStr = $matches[2]
            $proc = Start-Process -FilePath $exe -ArgumentList $argsStr -PassThru -Wait -ErrorAction Stop
        } else {
            $proc = Start-Process -FilePath $fullCmd -PassThru -Wait -ErrorAction Stop
        }
        $exitCode = $proc.ExitCode
        if ($exitCode -in @(0, 3010, 1641)) {
            Write-Host "Uninstaller selesai (Exit code: $exitCode)." -ForegroundColor Green
        } else {
            Write-Host "Uninstaller berhenti dengan Exit code: $exitCode." -ForegroundColor Red
            if ($vendorKind -in @('Kaspersky', 'KasperskyAgent') -and $exitCode -eq 1603) {
                Write-Host "Catatan: Error 1603 pada Kaspersky umumnya karena Self-Defense atau password uninstall salah/tidak diisi. Jika password tidak diketahui, gunakan kavremover/cleaner.exe resmi di Safe Mode." -ForegroundColor Yellow
            } elseif ($vendorKind -eq 'Fortinet' -and $exitCode -eq 1603) {
                Write-Host "Catatan: Error 1603 pada FortiClient umumnya karena driver/service masih terkunci. Gunakan FCRemove.exe resmi di Safe Mode jika gagal total." -ForegroundColor Yellow
            }
        }
    } catch {
        Write-Host "Gagal mengeksekusi langsung via Start-Process. Mencoba via cmd..." -ForegroundColor Yellow
        cmd.exe /c "$fullCmd"
        $exitCode = $LASTEXITCODE
    }

    Start-Sleep -Seconds 2
    return $exitCode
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

    $hasResiduals = ($residuals.Folders.Count + $residuals.Files.Count + $residuals.Registry.Count + $residuals.RegistryValues.Count + $residuals.Shortcuts.Count + $residuals.Services.Count) -gt 0

    if (-not $hasResiduals) {
        Write-Host "[OK] Tidak ditemukan sisa folder, registry, service, atau shortcut!" -ForegroundColor Green
        Write-Host ""
        Write-Host "Tekan sembarang tombol untuk kembali..." -ForegroundColor Gray
        [Console]::ReadKey($true) | Out-Null
        return
    }

    Write-Host "Ditemukan sisa komponen berikut:" -ForegroundColor White
    Write-Host ""

    if ($residuals.Services.Count -gt 0) {
        Write-Host "[Service / Driver Sisa]:" -ForegroundColor Cyan
        foreach ($svc in $residuals.Services) {
            Write-Host "  [-] $svc" -ForegroundColor DarkCyan
        }
    }

    if ($residuals.Folders.Count -gt 0) {
        Write-Host "[Direktori Sisa]:" -ForegroundColor Red
        foreach ($f in $residuals.Folders) {
            Write-Host "  [-] $f" -ForegroundColor DarkRed
        }
    }

    if ($residuals.Files.Count -gt 0) {
        Write-Host "[File Sisa]:" -ForegroundColor Red
        foreach ($fl in $residuals.Files) {
            Write-Host "  [-] $fl" -ForegroundColor DarkRed
        }
    }

    if ($residuals.Registry.Count -gt 0) {
        Write-Host "[Registry Key Sisa]:" -ForegroundColor Magenta
        foreach ($r in $residuals.Registry) {
            Write-Host "  [-] $r" -ForegroundColor DarkMagenta
        }
    }

    if ($residuals.RegistryValues.Count -gt 0) {
        Write-Host "[Registry Value Sisa]:" -ForegroundColor Magenta
        foreach ($rv in $residuals.RegistryValues) {
            Write-Host "  [-] $($rv.Path) -> $($rv.Name)" -ForegroundColor DarkMagenta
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

        # Hapus Services sebelum folder/file agar lock proses dilepas
        foreach ($svc in $residuals.Services) {
            try {
                Stop-Service -Name $svc -Force -ErrorAction SilentlyContinue
                $null = sc.exe stop $svc 2>$null
                Start-Sleep -Milliseconds 300
                $delOut = sc.exe delete $svc 2>&1
                if ($LASTEXITCODE -eq 0) {
                    Write-Host "  [TERHAPUS] Service: $svc" -ForegroundColor Green
                } else {
                    Write-Host "  [GAGAL] Service: $svc ($delOut)" -ForegroundColor Red
                }
            } catch {
                Write-Host "  [GAGAL] Service: $svc ($($_.Exception.Message))" -ForegroundColor Red
            }
        }

        # Hapus File
        foreach ($fl in $residuals.Files) {
            try {
                if (Test-Path $fl) {
                    Remove-Item -Path $fl -Force -ErrorAction Stop
                    Write-Host "  [TERHAPUS] File: $fl" -ForegroundColor Green
                }
            } catch {
                Write-Host "  [GAGAL] File: $fl ($($_.Exception.Message))" -ForegroundColor Red
            }
        }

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
                if (Test-Path -LiteralPath $r) {
                    Remove-Item -LiteralPath $r -Recurse -Force -ErrorAction Stop
                    Write-Host "  [TERHAPUS] Registry: $r" -ForegroundColor Green
                }
            } catch {
                Write-Host "  [GAGAL] Registry: $r ($($_.Exception.Message))" -ForegroundColor Red
            }
        }

        # Hapus Registry Values
        foreach ($rv in $residuals.RegistryValues) {
            try {
                if (Test-Path -LiteralPath $rv.Path) {
                    Remove-ItemProperty -LiteralPath $rv.Path -Name $rv.Name -Force -ErrorAction Stop
                    Write-Host "  [TERHAPUS] Registry Value: $($rv.Path) -> $($rv.Name)" -ForegroundColor Green
                }
            } catch {
                Write-Host "  [GAGAL] Registry Value: $($rv.Path) -> $($rv.Name) ($($_.Exception.Message))" -ForegroundColor Red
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

# 6. Terminal UI (TUI) Menu Utama - Atomic Single-Buffer (Zero-Glitch)
function Show-TUI {
    # Aktifkan Virtual Terminal Processing di Windows Console
    try {
        $kernel32 = Add-Type -MemberDefinition @"
            [DllImport("kernel32.dll", SetLastError = true)]
            public static extern IntPtr GetStdHandle(int nStdHandle);

            [DllImport("kernel32.dll", SetLastError = true)]
            public static extern bool GetConsoleMode(IntPtr hConsoleHandle, out uint lpMode);

            [DllImport("kernel32.dll", SetLastError = true)]
            public static extern bool SetConsoleMode(IntPtr hConsoleHandle, uint dwMode);
"@ -Name "Win32Console_$([Guid]::NewGuid().ToString('N'))" -Namespace "Win32" -PassThru
        $hConsole = $kernel32::GetStdHandle(-11)
        $mode = 0
        $kernel32::GetConsoleMode($hConsole, [ref]$mode) | Out-Null
        $kernel32::SetConsoleMode($hConsole, $mode -bor 0x0004) | Out-Null # ENABLE_VIRTUAL_TERMINAL_PROCESSING
    } catch {}

    $apps = Get-InstalledApps
    $filterText = ""
    $selectedIndex = 0
    $pageOffset = 0
    $pageSize = 12
    $w = 80

    # ANSI Color Tokens
    $esc = [char]27
    $cReset   = "$esc[0m"
    $cBorder  = "$esc[36m"        # Cyan
    $cHeader  = "$esc[97;44m"     # White on Dark Blue
    $cSearch  = "$esc[93m"        # Bright Yellow
    $cSearchBg= "$esc[30;43m"     # Black on Yellow
    $cHeadCol = "$esc[90m"        # Gray
    $cSel     = "$esc[30;106m"    # Black on Bright Cyan
    $cNorm    = "$esc[97m"        # White
    $cDim     = "$esc[37m"        # Dim White
    $cRed     = "$esc[91m"        # Red
    $cFooter  = "$esc[90m"        # Dark Gray

    [Console]::OutputEncoding = [System.Text.Encoding]::UTF8
    [Console]::CursorVisible = $false
    [Console]::Clear()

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

        # Pastikan ukuran baris muat dalam tinggi terminal
        $winH = [Math]::Max(20, $Host.UI.RawUI.WindowSize.Height)
        $pageSize = [Math]::Max(4, [Math]::Min(8, $winH - 15))
        $w = [Math]::Min(80, $Host.UI.RawUI.WindowSize.Width)
        if ($w -lt 60) { $w = 80 }

        # Adjust page scroll
        if ($selectedIndex -lt $pageOffset) {
            $pageOffset = $selectedIndex
        } elseif ($selectedIndex -ge ($pageOffset + $pageSize)) {
            $pageOffset = $selectedIndex - $pageSize + 1
        }

        # Reset cursor ke pojok kiri atas secara native
        try {
            [Console]::SetCursorPosition(0, 0)
        } catch {}

    # Box drawing characters (Encoding-safe)
    $bTL = [char]0x250C # ┌
    $bTR = [char]0x2510 # ┐
    $bBL = [char]0x2514 # └
    $bBR = [char]0x2518 # ┘
    $bH  = [char]0x2500 # ─
    $bV  = [char]0x2502 # │
    $bML = [char]0x251C # ├
    $bMR = [char]0x2524 # ┤

    # Single string buffer - atomic render
    $sb = [System.Text.StringBuilder]::new(4096)
    $sb.Append("$esc[H") | Out-Null

    # Header Box
    $sb.AppendLine("$cBorder$bTL" + ([string]$bH * ($w - 2)) + "$bTR$cReset") | Out-Null
    $title = "  WINDOWS DEEP UNINSTALLER & ROOT CLEANER"
    $sb.AppendLine("$cBorder$bV$cHeader" + $title.PadRight($w - 2) + "$cReset$cBorder$bV$cReset") | Out-Null
    $sb.AppendLine("$cBorder$bML" + ([string]$bH * ($w - 2)) + "$bMR$cReset") | Out-Null

    # Search Bar
    $searchTag = if ($filterText) { " $filterText " } else { " (Ketik untuk mencari...) " }
    $searchPrefix = "  Cari: "
    $countSuffix = "Total: $totalCount apps  "
    $innerSpace = $w - 2 - $searchPrefix.Length - $searchTag.Length - $countSuffix.Length
    if ($innerSpace -lt 0) { $innerSpace = 0 }
    
    $sb.Append("$cBorder$bV$cSearch$searchPrefix$cReset") | Out-Null
    if ($filterText) {
        $sb.Append("$cSearchBg$searchTag$cReset") | Out-Null
    } else {
        $sb.Append("$cHeadCol$searchTag$cReset") | Out-Null
    }
    $sb.Append((" " * $innerSpace) + "$cSearch$countSuffix$cBorder$bV$cReset`n") | Out-Null
    $sb.AppendLine("$cBorder$bML" + ([string]$bH * ($w - 2)) + "$bMR$cReset") | Out-Null

    # Column Header
    $colHead = "   " + "NAMA SOFTWARE".PadRight(45) + "VERSI".PadRight(14) + "UKURAN".PadLeft(14) + " "
    $sb.AppendLine("$cBorder$bV$cHeadCol" + $colHead.PadRight($w - 2) + "$cBorder$bV$cReset") | Out-Null

    # Rows
    if ($totalCount -eq 0) {
        $emptyMsg = "  (Tidak ada software yang cocok dengan pencarian)"
        $sb.AppendLine("$cBorder$bV$cRed" + $emptyMsg.PadRight($w - 2) + "$cBorder$bV$cReset") | Out-Null
        for ($k = 1; $k -lt $pageSize; $k++) {
            $sb.AppendLine("$cBorder$bV" + (" " * ($w - 2)) + "$bV$cReset") | Out-Null
        }
    } else {
        $endIndex = [Math]::Min($totalCount - 1, $pageOffset + $pageSize - 1)
        $renderedRows = 0

        for ($i = $pageOffset; $i -le $endIndex; $i++) {
            $item = $filtered[$i]
            $isCurrent = ($i -eq $selectedIndex)

            $pointer = if ($isCurrent) { " > " } else { "   " }
            
            # Format Kolom
            $name = $item.DisplayName
            if ($name.Length -gt 42) { $name = $name.Substring(0, 39) + "..." }
            $nameCol = $name.PadRight(43)

            $ver = $item.DisplayVersion
            if ($ver.Length -gt 12) { $ver = $ver.Substring(0, 9) + "..." }
            $verCol = $ver.PadRight(13)

            $sizeMB = if ($item.EstimatedSizeKB -gt 0) {
                "{0:N1} MB" -f ($item.EstimatedSizeKB / 1024)
            } else {
                "-"
            }
            $sizeCol = $sizeMB.PadLeft(14)

            $rowText = "$pointer$nameCol $verCol $sizeCol "
            if ($rowText.Length -gt ($w - 2)) {
                $rowText = $rowText.Substring(0, $w - 2)
            } else {
                $rowText = $rowText.PadRight($w - 2)
            }

            if ($isCurrent) {
                $sb.AppendLine("$cBorder$bV$cSel$rowText$cReset$cBorder$bV$cReset") | Out-Null
            } else {
                $sb.AppendLine("$cBorder$bV$cNorm$rowText$cReset$cBorder$bV$cReset") | Out-Null
            }
            $renderedRows++
        }

        while ($renderedRows -lt $pageSize) {
            $sb.AppendLine("$cBorder$bV" + (" " * ($w - 2)) + "$bV$cReset") | Out-Null
            $renderedRows++
        }
    }

    # Detail Panel
    $sb.AppendLine("$cBorder$bML" + ([string]$bH * ($w - 2)) + "$bMR$cReset") | Out-Null
    if ($totalCount -gt 0 -and $selectedIndex -lt $totalCount) {
        $sel = $filtered[$selectedIndex]
        $pub = if ($sel.Publisher) { $sel.Publisher } else { "-" }
        if ($pub.Length -gt ($w - 18)) { $pub = $pub.Substring(0, $w - 21) + "..." }
        
        $loc = if ($sel.InstallLocation) { $sel.InstallLocation } else { "-" }
        if ($loc.Length -gt ($w - 18)) { $loc = $loc.Substring(0, $w - 21) + "..." }

        $pLine = "  Publisher : $pub".PadRight($w - 2)
        $lLine = "  Lokasi    : $loc".PadRight($w - 2)
        $sb.AppendLine("$cBorder$bV$cDim$pLine$cBorder$bV$cReset") | Out-Null
        $sb.AppendLine("$cBorder$bV$cDim$lLine$cBorder$bV$cReset") | Out-Null
    } else {
        $sb.AppendLine("$cBorder$bV" + (" " * ($w - 2)) + "$bV$cReset") | Out-Null
        $sb.AppendLine("$cBorder$bV" + (" " * ($w - 2)) + "$bV$cReset") | Out-Null
    }

    # Footer
    $sb.AppendLine("$cBorder$bML" + ([string]$bH * ($w - 2)) + "$bMR$cReset") | Out-Null
    $footer = "  [Up/Down] Navigasi   [Enter] Deep Clean   [F5] Refresh   [Esc/Q] Keluar"
    $sb.AppendLine("$cBorder$bV$cFooter" + $footer.PadRight($w - 2) + "$cBorder$bV$cReset") | Out-Null
    $sb.Append("$cBorder$bBL" + ([string]$bH * ($w - 2)) + "$bBR$cReset") | Out-Null

        # Cetak frame utuh dalam 1 operasi atomik
        [Console]::Write($sb.ToString())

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
                [Console]::Clear()
                return
            }
            "Enter" {
                if ($totalCount -gt 0 -and $selectedIndex -lt $totalCount) {
                    $targetApp = $filtered[$selectedIndex]
                    [Console]::CursorVisible = $true
                    
                    # Konfirmasi eksekusi
                    [Console]::Clear()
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
                    Write-Host "  4. Memindai & menghapus sisa service/driver vendor terkait." -ForegroundColor White
                    Write-Host "------------------------------------------------------------" -ForegroundColor Gray
                    $ans = Read-Host "Lanjutkan proses uninstall? (Y/N)"
                    
                    if ($ans -match '^[Yy]') {
                        $exitCode = Invoke-AppUninstall -App $targetApp
                        $proceedClean = $true
                        if ($exitCode -notin @(0, 3010, 1641)) {
                            Write-Host ""
                            $forceRes = Read-Host "Uninstaller gagal (kode $exitCode). Tetap pindai sisa residual? (Y/N)"
                            $proceedClean = ($forceRes -match '^[Yy]')
                        }
                        if ($proceedClean) {
                            Clean-Residuals -App $targetApp
                        }
                        # Refresh list setelah uninstall
                        $apps = Get-InstalledApps
                        $selectedIndex = 0
                        $pageOffset = 0
                    }
                    [Console]::Clear()
                    [Console]::CursorVisible = $false
                }
            }
            default {
                if ($key.KeyChar -eq 'q' -or $key.KeyChar -eq 'Q') {
                    if ([string]::IsNullOrEmpty($filterText)) {
                        [Console]::CursorVisible = $true
                        [Console]::Clear()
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

