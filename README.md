# 🚀 Windows Deep Uninstaller & Root Cleaner (TUI)

[![PowerShell](https://img.shields.io/badge/PowerShell-5.1%20%7C%207%2B-blue.svg?logo=powershell&logoColor=white)](https://microsoft.com/powershell)
[![Platform](https://img.shields.io/badge/Platform-Windows%2010%20%7C%2011%20%7C%20Server-0078D6.svg?logo=windows&logoColor=white)](https://www.microsoft.com/windows)
[![Dependencies](https://img.shields.io/badge/Dependencies-0%20(Pure%20Native)-success.svg)](#)
[![License](https://img.shields.io/badge/License-MIT-green.svg)](LICENSE)

Aplikasi Terminal User Interface (TUI) interaktif, ringan, dan **native Windows** untuk mencopot software dan memusnahkan seluruh file residu, cache, shortcut, dan registry leftovers sampai ke akarnya.

```text
┌────────────────────────────────────────────────────────────────────────────┐
│   WINDOWS DEEP UNINSTALLER & ROOT CLEANER                                  │
├────────────────────────────────────────────────────────────────────────────┤
│  Cari: [ Discord ]                                     Total: 1 apps       │
├────────────────────────────────────────────────────────────────────────────┤
│   NAMA SOFTWARE                               VERSI         UKURAN         │
│ > Discord                                     1.0.9254      145.2 MB       │
├────────────────────────────────────────────────────────────────────────────┤
│  Publisher : Discord Inc.                                                  │
│  Lokasi    : C:\Users\Admin\AppData\Local\Discord                          │
├────────────────────────────────────────────────────────────────────────────┤
│  [Up/Down] Navigasi   [Enter] Deep Clean   [F5] Refresh   [Esc/Q] Keluar   │
└────────────────────────────────────────────────────────────────────────────┘
```

---

## ✨ Fitur Unggulan

- **⚡ Zero Dependencies**: 100% menggunakan modul native PowerShell (`.NET / Win32 API`). Tanpa instalasi Node.js, Python, atau runtime tambahan.
- **🖥️ Zero-Glitch TUI**: Rendering berbasis Virtual Terminal Sequences (ANSI) atomik — transisi instan tanpa kedip/flicker.
- **🔍 Comprehensive Registry Scanner**: Memindai Registry 64-bit, 32-bit (WOW6432Node), dan user-level (`HKCU` & `HKLM`).
- **🧹 Deep Root Cleaner (Pembersihan Total)**:
  - **Direktori**: `AppData\Local`, `AppData\Roaming`, `ProgramData`, `Program Files`, dan `~/.config`.
  - **Registry**: Menghapus kunci sisa pada `HKCU:\Software` dan `HKLM:\Software`.
  - **Shortcuts**: Menghapus file `.lnk` sisa di Desktop dan Start Menu.
- **🛡️ Built-in Safety Guard**: Proteksi bawaan terhadap direktori inti sistem Windows (`C:\Windows`, `C:\Program Files`, root disk) agar aman dari kesalahan penghapusan.

---

## ⚡ Cara Menjalankan

### Opsi 1: One-Liner (Paling Cepat - Tanpa Perlu Clone)

Buka **PowerShell (Run as Administrator)** dan jalankan:

```powershell
irm https://raw.githubusercontent.com/23Barajapu/cleaner-windows/main/cleaner.ps1 | iex
```

### Opsi 2: Klik Dua Kali (Pengguna GUI)

1. Unduh / Clone repository ini.
2. Klik dua kali pada file [`start.bat`](file:///c:/laragon/www/cleaner/start.bat).

### Opsi 3: Terminal PowerShell Manual

```powershell
cd cleaner-windows
powershell -ExecutionPolicy Bypass -File .\cleaner.ps1
```

---

## 🎮 Navigasi & Tombol Kontrol (Keybinds)

| Tombol | Fungsi |
| --- | --- |
| **Ketik Karakter** | Filter dan pencarian instan nama / publisher |
| **Backspace** | Menghapus huruf pencarian |
| **Up / Down Arrow** | Memilih aplikasi dalam daftar |
| **PageUp / PageDown** | Scroll cepat 1 halaman penuh |
| **Home / End** | Langsung ke aplikasi teratas / terbawah |
| **Enter** | Memulai proses Uninstall & Deep Clean |
| **F5 / R** | Memuat ulang (Refresh) daftar aplikasi |
| **Esc / Q** | Keluar dari aplikasi |

---

## 🧪 Menjalankan Pengujian (TDD)

Repository ini dilengkapi dengan unit test suite terotomasi untuk memvalidasi engine scanning, normalisasi path, dan mekanisme safety guard:

```powershell
powershell -ExecutionPolicy Bypass -File .\tests\cleaner.tests.ps1
```

---

## 🔒 Keamanan & Izin Sistem

> [!NOTE]
> Karena pembersihan residu menyentuh folder sistem (`ProgramData`, `Program Files`) dan `HKLM Registry`, skrip ini memerlukan hak akses **Administrator**. Skrip akan otomatis meminta konfirmasi UAC saat pertama kali dibuka jika belum berjalan dalam mode elevated.

---

## 📄 Lisensi

Didistribusikan di bawah lisensi [MIT](LICENSE). Bebas digunakan, dimodifikasi, dan didistribusikan.
