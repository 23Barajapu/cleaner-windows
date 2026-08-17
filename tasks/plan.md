# Implementation Plan: Windows Deep Uninstaller TUI

## Overview

Aplikasi terminal UI native PowerShell untuk uninstall software di Windows + deep clean sisa file, folder, dan registry.

## Architecture Decisions

- PowerShell 5.1/7+ native (tanpa modul eksternal/bloatware).
- ANSI escapes / raw console rendering untuk TUI responsif & cepat.
- Registry + Filesystem + AppData comprehensive deep scanning.

## Task List

### Phase 1: Foundation & Scanner

- [ ] Task 1: Registry Scanner (`Get-InstalledApps`)
- [ ] Task 2: Terminal UI Component (List, Search filter, Keyboard nav)

### Checkpoint: Foundation

- [ ] Scanner mendeteksi software terinstall dengan akurat
- [ ] TUI dapat dinavigasi dengan keyboard dan pencarian berfungsi

### Phase 2: Uninstaller & Deep Cleaner

- [ ] Task 3: Uninstaller Runner (eksekusi UninstallString)
- [ ] Task 4: Residual Deep Scanner (folder + registry leftover scan)
- [ ] Task 5: Deep Cleaner Execution (konfirmasi, safe deletion)

### Checkpoint: Complete

- [ ] Uninstall dan deep cleaning teruji aman dan tuntas.
