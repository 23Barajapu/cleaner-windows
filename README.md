# Windows Deep Uninstaller & Root Cleaner

[![.NET Framework](https://img.shields.io/badge/.NET%20Framework-4.x%20(Built--in)-512BD4.svg?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![PowerShell](https://img.shields.io/badge/PowerShell-5.1%20%7C%207%2B-blue.svg?logo=powershell&logoColor=white)](https://microsoft.com/powershell)
[![Platform](https://img.shields.io/badge/Platform-Windows%2010%20%7C%2011%20%7C%20Server-0078D6.svg?logo=windows&logoColor=white)](https://www.microsoft.com/windows)
[![Dependencies](https://img.shields.io/badge/Dependencies-0%20(Pure%20Native)-success.svg)](#)
[![License](https://img.shields.io/badge/License-MIT-green.svg)](LICENSE)

Aplikasi pencopot software dan pembersih sisa instalasi native Windows tanpa dependensi pihak ketiga. Repository ini menyediakan dua antarmuka: **Portable Desktop GUI** (`CleanerWindows.exe` berbasis .NET Framework 4.x Windows Forms) dan **PowerShell TUI** (`cleaner.ps1`).

---

## Fitur Utama

- **Zero External Dependencies**:
  - **Desktop GUI (`CleanerWindows.exe`)**: Dikompilasi langsung menggunakan compiler C# bawaan Windows (`csc.exe` dari .NET Framework 4.x) menjadi executable portabel tunggal tanpa memerlukan instalasi Visual Studio, SDK, atau runtime tambahan.
  - **PowerShell TUI (`cleaner.ps1`)**: Menggunakan modul native PowerShell (.NET / Win32 API) dengan rendering ANSI buffer tunggal tanpa kedip.
- **Registry & Orphan Scanner**: Memindai entri Uninstall 64-bit, 32-bit (`WOW6432Node`), serta level pengguna (`HKCU` & `HKLM`), termasuk mendeteksi sisa instalasi tanpa uninstaller resmi (`Sisa Terdeteksi`) untuk Fortinet/FortiClient dan Kaspersky.
- **Deep Root Cleaner & Pratinjau Interaktif**:
  - Memindai sisa pada kategori **Services**, **Folders** (`AppData\Local`, `AppData\Roaming`, `ProgramData`, `Program Files`, dan direktori terkait), **Files**, **Registry Keys**, **Registry Values**, dan **Shortcuts** (`.lnk` di Desktop dan Start Menu).
  - Pada mode GUI, seluruh item sisa ditampilkan dalam dialog pratinjau berbasis checkbox sebelum penghapusan dijalankan.
- **Dukungan Khusus FortiClient & Kaspersky**:
  - **FortiClient**: Menghentikan proses user-mode (`FortiTray`, `FortiClient`, `FortiSSLVPNdaemon`, `FortiESNAC`) sebelum menjalankan uninstaller untuk mencegah error file terkunci (MSI 1603).
  - **Kaspersky**: Menyediakan dialog kredensial administrator opsional (`KLLOGIN` / `KLPASSWD`), mendukung konversi perintah MSI `/I` ke `/X`, serta memisahkan pemindaian Kaspersky Network Agent dari produk endpoint.

---

## Mekanisme Keamanan (Safety Guards)

Setiap proses pembersihan di `CleanerWindows.exe` dilindungi oleh lapisan pengaman berikut:

1. **Backup Registry Otomatis (`.reg`)**: Sebelum menghapus registry key atau value yang dipilih, salinan cadangan diekspor dalam format `Windows Registry Editor Version 5.00` ke:
   ```text
   %LOCALAPPDATA%\CleanerWindows\Backups\<timestamp>_<NamaAplikasi>\backup.reg
   ```
2. **Recycle Bin sebagai Default**: Direktori, file, dan shortcut yang dihapus dikirim ke Recycle Bin secara default agar dapat dipulihkan. Penghapusan permanen hanya berjalan jika opsi **Hapus permanen tanpa Recycle Bin** dicentang secara eksplisit pada dialog pratinjau.
3. **Proteksi Path Sistem Windows**: Menolak penghapusan root drive, UNC root, direktori utama (`Windows`, `Program Files`, `Program Files (x86)`, `ProgramData`, `Users`), pohon sistem (`System32`, `SysWOW64`, `drivers`, `WinSxS`), special folder (`UserProfile`, `AppData`, `LocalAppData`, `Desktop`, `StartMenu`), serta folder temp root.
4. **Proteksi Registry Key**: Membatasi penghapusan hanya pada `HKLM` dan `HKCU` dengan kedalaman minimal 2 subkey, serta memblokir leaf key inti seperti `Microsoft`, `Windows`, `CurrentVersion`, `Classes`, `Services`, `Uninstall`, `Run`, `RunOnce`, `Policies`, `WOW6432Node`, dan `Software`.
5. **Class-Filter Driver Guard**: Membaca nilai `UpperFilters` dan `LowerFilters` di `HKLM\SYSTEM\CurrentControlSet\Control\Class` dan memblokir penghentian atau penghapusan service yang terdaftar sebagai class filter perangkat.
6. **Active Kernel Driver Guard**: Memblokir penghentian atau penghapusan service driver kernel/file-system Kaspersky (`kl*` dengan `Type` 1 atau 2) selama file binary driver masih ada di disk atau key service dilindungi oleh Self-Defense.

---

## Portable Desktop GUI (`CleanerWindows.exe`)

### Unduh Rilis Siap Pakai (GitHub Releases)

1. Buka halaman [GitHub Releases](https://github.com/23Barajapu/cleaner-windows/releases) dan unduh `CleanerWindows.exe` serta `CleanerWindows.exe.sha256`.
2. Opsional, verifikasi integritas file di PowerShell sebelum dijalankan lalu cocokan dengan isi `CleanerWindows.exe.sha256`:
   ```powershell
   Get-FileHash .\CleanerWindows.exe -Algorithm SHA256
   Get-Content .\CleanerWindows.exe.sha256
   ```

### Cara Build dari Source

Pastikan menggunakan Windows dengan .NET Framework 4.x bawaan (`C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`). Clone repository lalu jalankan `build.bat` dari root repository:

```bat
git clone https://github.com/23Barajapu/cleaner-windows.git
cd cleaner-windows
.\build.bat
```

Skrip [`build.bat`](build.bat) akan:
1. Mengompilasi `dist\CleanerWindows.exe` beserta manifest UAC (`src\app.manifest`).
2. Mengompilasi `dist\CleanerGui.Tests.exe`.
3. Menjalankan suite unit test GUI secara otomatis.

Workflow GitHub Actions pada [`.github/workflows/release.yml`](.github/workflows/release.yml) juga membangun dan mengunggah `CleanerWindows.exe` beserta `CleanerWindows.exe.sha256` secara otomatis setiap kali tag versi `v*` (misalnya `v1.2.0`) di-push ke GitHub.

### Cara Menjalankan GUI

1. Jalankan `CleanerWindows.exe` hasil unduhan GitHub Releases (atau `dist\CleanerWindows.exe` jika build dari source; file portabel tunggal yang dapat disalin ke mesin Windows lain).
2. Setujui prompt UAC Administrator (diperlukan untuk memodifikasi `ProgramData`, `Program Files`, service, dan `HKLM`).
3. Pilih aplikasi dari daftar atau gunakan kotak pencarian, lalu klik **Uninstall & Clean** (atau tekan `Enter` / klik ganda).
4. Setelah uninstaller resmi selesai, tinjau item pada jendela **Pratinjau Sisa Aplikasi**, pilih item yang ingin dibersihkan, lalu klik **Bersihkan Item Terpilih**.
5. Setelah selesai, jendela **Ringkasan Pembersihan** menampilkan status setiap item dan tombol **Buka Folder Backup** untuk melihat file `backup.reg`.

### Kontrol Keyboard (Desktop GUI)

| Pintasan | Fungsi |
| --- | --- |
| **Ctrl+F** | Fokus ke kotak pencarian aplikasi / publisher |
| **Up / Down Arrow** | Navigasi daftar aplikasi |
| **Enter** | Memulai **Uninstall & Clean** pada aplikasi terpilih |
| **F5** | Memuat ulang daftar aplikasi terpasang |

Untuk mengganti tema tampilan antara terang dan gelap, gunakan tombol **Mode Gelap** / **Mode Terang** di sudut kanan atas header.

---

## PowerShell TUI (`cleaner.ps1`)

Repository ini juga tetap menyediakan mode Terminal User Interface (TUI) berbasis PowerShell:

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

### Opsi 1: One-Liner (PowerShell)

Buka PowerShell sebagai Administrator dan jalankan:

```powershell
irm https://raw.githubusercontent.com/23Barajapu/cleaner-windows/main/cleaner.ps1 | iex
```

### Opsi 2: Batch Launcher

1. Clone atau unduh repository ini.
2. Jalankan file [`start.bat`](start.bat).

### Opsi 3: PowerShell Manual

```powershell
cd cleaner-windows
powershell -ExecutionPolicy Bypass -File .\cleaner.ps1
```

### Navigasi dan Kontrol (PowerShell TUI)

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

## Pengujian (Unit Tests)

Repository ini menyediakan dua suite pengujian otomatis:

1. **Suite GUI & Safety Guards (C#)**:
   ```bat
   .\build.bat
   ```
   (Mengompilasi dan menjalankan `dist\CleanerGui.Tests.exe`).

2. **Suite PowerShell TUI (`cleaner.ps1`)**:
   ```powershell
   powershell -ExecutionPolicy Bypass -File .\tests\cleaner.tests.ps1
   ```

---

## Izin Akses Sistem

Pembersihan residu pada direktori sistem (`ProgramData`, `Program Files`), service Windows, dan registry level mesin (`HKLM`) memerlukan hak akses Administrator. Baik `CleanerWindows.exe` (melalui `src\app.manifest`) maupun `cleaner.ps1` akan meminta elevasi UAC secara otomatis jika dijalankan dari sesi non-elevated.

---

## Lisensi

Didistribusikan di bawah lisensi [MIT](LICENSE).
