<#
.SYNOPSIS
    Unit Tests for Windows Deep Uninstaller (cleaner.ps1)
#>

$global:testCount = 0
$global:passCount = 0
$global:failCount = 0

function Assert-True([bool]$condition, [string]$testName) {
    $global:testCount++
    if ($condition) {
        $global:passCount++
        Write-Host "  [PASS] $testName" -ForegroundColor Green
    } else {
        $global:failCount++
        Write-Host "  [FAIL] $testName" -ForegroundColor Red
    }
}

function Assert-Equal($actual, $expected, [string]$testName) {
    $global:testCount++
    if ($actual -eq $expected) {
        $global:passCount++
        Write-Host "  [PASS] $testName" -ForegroundColor Green
    } else {
        $global:failCount++
        Write-Host "  [FAIL] $testName (Expected: '$expected', Got: '$actual')" -ForegroundColor Red
    }
}

Write-Host "============================================================" -ForegroundColor Cyan
Write-Host " RUNNING UNIT TESTS FOR CLEANER.PS1" -ForegroundColor White
Write-Host "============================================================" -ForegroundColor Cyan
Write-Host ""

# 1. Source script functions
. "$PSScriptRoot\..\cleaner.ps1"

# Test 1: Get-InstalledApps returns valid list
Write-Host "Suite 1: Scanner Registry & Apps" -ForegroundColor Yellow
$apps = Get-InstalledApps
Assert-True ($apps.Count -gt 0) "Get-InstalledApps should find installed applications on system"
Assert-True ($null -ne $apps[0].DisplayName) "Installed app must have non-null DisplayName"
Assert-True ($apps[0].DisplayName.Trim().Length -gt 0) "Installed app DisplayName must not be empty"

# Test 2: Safety Check on System Folders
Write-Host "`nSuite 2: Safety & Blacklist Guard" -ForegroundColor Yellow
$fakeDangerousApp = [PSCustomObject]@{
    DisplayName     = "Microsoft Windows System"
    Publisher       = "Microsoft Corporation"
    InstallLocation = "C:\Windows"
    UninstallString = "cmd.exe"
}
$residuals = Find-Residuals -App $fakeDangerousApp
Assert-True ($residuals.Folders -notcontains "C:\Windows") "Must NEVER include C:\Windows as residual folder"
Assert-True ($residuals.Folders -notcontains "C:\Program Files") "Must NEVER include C:\Program Files as residual folder"
Assert-True ($residuals.Folders -notcontains "C:\") "Must NEVER include root drive as residual folder"

# Test 3: Path Normalization
Write-Host "`nSuite 3: Path Normalization & Residual Matching" -ForegroundColor Yellow
$testApp = $apps | Where-Object { $_.DisplayName -match '\w+' } | Select-Object -First 1
if ($testApp) {
    $res = Find-Residuals -App $testApp
    $hasTrailingSlash = ($res.Folders | Where-Object { $_ -match '[\\/]$' }).Count -gt 0
    Assert-True (-not $hasTrailingSlash) "Residual folder paths must be normalized without trailing slashes"
}

# Test 4: Deduplication in Get-InstalledApps
Write-Host "`nSuite 4: Deduplication" -ForegroundColor Yellow
$appKeys = $apps | ForEach-Object { "$($_.DisplayName)|$($_.DisplayVersion)" }
$uniqueKeys = $appKeys | Select-Object -Unique
Assert-Equal $appKeys.Count $uniqueKeys.Count "All discovered apps must be unique (no duplicates)"

# Test 5: NBSP Normalization, MSI /I->/X Conversion, and Vendor Detection
Write-Host "`nSuite 5: FortiClient & Kaspersky Support" -ForegroundColor Yellow
$nbspName = "Kaspersky" + [char]0x00A0 + "Endpoint" + [char]0x00A0 + "Security"
Assert-Equal (Normalize-AppText $nbspName) "Kaspersky Endpoint Security" "Normalize-AppText converts NBSP to regular space"

$msiIn = 'MsiExec.exe /I{BCF4CF24-88AB-45E1-A6E6-40C8278A70C5} /l*v "C:\Temp\test.log"'
$msiExpected = 'MsiExec.exe /X{BCF4CF24-88AB-45E1-A6E6-40C8278A70C5} /l*v "C:\Temp\test.log"'
Assert-Equal (Resolve-UninstallCommand $msiIn) $msiExpected "Resolve-UninstallCommand converts MSI /I to /X"

$nonMsi = '"C:\Program Files\Demo\unins000.exe" /SILENT'
Assert-Equal (Resolve-UninstallCommand $nonMsi) $nonMsi "Resolve-UninstallCommand keeps non-MSI commands intact"

$fortiApp = [PSCustomObject]@{ DisplayName = "FortiClient VPN"; Publisher = "Fortinet Inc."; InstallLocation = "" }
$kAgentApp = [PSCustomObject]@{ DisplayName = "Kaspersky Security Center Network Agent"; Publisher = "Kaspersky"; InstallLocation = "" }
$kesApp = [PSCustomObject]@{ DisplayName = "Kaspersky Endpoint Security for Windows"; Publisher = "AO Kaspersky Lab"; InstallLocation = "" }
$otherApp = [PSCustomObject]@{ DisplayName = "7-Zip"; Publisher = "Igor Pavlov"; InstallLocation = "" }

Assert-Equal (Get-AppVendorKind $fortiApp) "Fortinet" "Get-AppVendorKind detects Fortinet/FortiClient"
Assert-Equal (Get-AppVendorKind $kAgentApp) "KasperskyAgent" "Get-AppVendorKind detects Kaspersky Network Agent"
Assert-Equal (Get-AppVendorKind $kesApp) "Kaspersky" "Get-AppVendorKind detects Kaspersky Endpoint Security"
Assert-Equal (Get-AppVendorKind $otherApp) $null "Get-AppVendorKind returns null for unrelated apps"

# Test 6: Vendor Residual Scoping & Class Filter Safety
Write-Host "`nSuite 6: Vendor Residual Scoping & Class Filter Safety" -ForegroundColor Yellow
$fortiRes = Find-Residuals -App $fortiApp
Assert-True ($null -ne $fortiRes.Services) "Find-Residuals includes Services collection"
Assert-True ($fortiRes.Services -notcontains "FortiRMA") "Must NEVER flag class filter driver FortiRMA"

$agentRes = Find-Residuals -App $kAgentApp
Assert-True ($agentRes.Services -notcontains "AVP.KES.12.12") "Network Agent residual scan must not target KES service"
Assert-True (($agentRes.Folders | Where-Object { $_ -match 'KES\.' }).Count -eq 0) "Network Agent residual scan must not target KES folder"

$kesRes = Find-Residuals -App $kesApp
$classFilters = Get-ClassFilterNames
$hasClassFilter = ($kesRes.Services | Where-Object { $classFilters.Contains($_) }).Count -gt 0
Assert-True (-not $hasClassFilter) "Must NEVER flag drivers referenced by Control\Class UpperFilters/LowerFilters"

# Test 7: Revo-style Deep Registry Scan & Safety Guard
Write-Host "`nSuite 7: Revo-style Deep Registry Scan & Safety" -ForegroundColor Yellow
Assert-True (-not (Test-SafeRegistryKey "HKLM:\Software")) "Must NEVER allow HKLM:\Software"
Assert-True (-not (Test-SafeRegistryKey "HKCU:\Software")) "Must NEVER allow HKCU:\Software"
Assert-True (-not (Test-SafeRegistryKey "HKLM:\Software\Microsoft\Windows\CurrentVersion\Uninstall")) "Must NEVER allow Uninstall root"
Assert-True (-not (Test-SafeRegistryKey "HKLM:\SYSTEM\CurrentControlSet\Services")) "Must NEVER allow Services root"
Assert-True (Test-SafeRegistryKey "HKLM:\Software\Fortinet") "Allows valid app subkey HKLM:\Software\Fortinet"

Assert-Equal (Convert-GuidToPacked "{BCF4CF24-88AB-45E1-A6E6-40C8278A70C5}") "42FC4FCBBA881E546A6E048C72A8075C" "Convert-GuidToPacked converts Network Agent GUID"
Assert-Equal (Convert-GuidToPacked "{C3CCF7FB-0F9D-453C-B061-6A388FEAF6A5}") "BF7FCC3CD9F0C3540B16A683F8AE6F5A" "Convert-GuidToPacked converts KES GUID"

Assert-True ($null -ne $fortiRes.RegistryValues) "Find-Residuals includes RegistryValues collection"
Assert-True (($agentRes.Registry -notcontains "HKLM:\Software\Classes\Installer\Products\BF7FCC3CD9F0C3540B16A683F8AE6F5A")) "Network Agent registry scan must not target KES Installer product"
Assert-True (($kesRes.Registry -notcontains "HKLM:\Software\Classes\Installer\Products\42FC4FCBBA881E546A6E048C72A8075C")) "KES registry scan must not target Network Agent Installer product"
$unsafeReg = @($fortiRes.Registry + $agentRes.Registry + $kesRes.Registry) | Where-Object { -not (Test-SafeRegistryKey $_) }
Assert-Equal $unsafeReg.Count 0 "All discovered residual registry keys must pass Test-SafeRegistryKey"

# Summary
Write-Host ""
Write-Host "============================================================" -ForegroundColor Cyan
Write-Host " TEST SUMMARY: Total: $testCount | Passed: $passCount | Failed: $failCount" -ForegroundColor $(if ($failCount -eq 0) { "Green" } else { "Red" })
Write-Host "============================================================" -ForegroundColor Cyan

if ($failCount -gt 0) {
    Exit 1
} else {
    Exit 0
}
