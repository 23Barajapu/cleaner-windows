# Windows Deep Uninstaller (TUI)

Aplikasi terminal interaktif native Windows (PowerShell) untuk mencopot (uninstall) software dan membersihkan seluruh file, folder sisa (`AppData`, `ProgramData`, `Program Files`), dan Registry sampai ke akarnya.

## Fitur

- **0 Dependensi**: Menggunakan PowerShell murni bawaan Windows.
- **TUI Responsif**: Navigasi keyboard cepat (Arrow Keys, PageUp/PageDown, Home/End).
- **Pencarian Instan**: Cukup ketik langsung untuk memfilter daftar software.
- **Deep Root Cleaner**:
  - Membersihkan folder sisa di `AppData\Local`, `AppData\Roaming`, `ProgramData`, dan `Program Files`.
  - Membersihkan kunci Registry terkait di `HKCU:\Software` dan `HKLM:\Software`.
  - Membersihkan shortcut sisa di Desktop dan Start Menu.
- **Safety Protection**: Proteksi terhadap direktori sistem dan konfirmasi sebelum penghapusan.

## Cara Menjalankan

### Opsi 1 (Langsung 1 Baris di PowerShell - Tanpa Download File)

Orang lain cukup buka PowerShell (Run as Administrator) dan jalankan:

```powershell
irm https://raw.githubusercontent.com/23Barajapu/cleaner-windows/main/cleaner.ps1 | iex
```

### Opsi 2 (Klik Dua Kali)

Klik dua kali file [`start.bat`](file:///c:/laragon/www/cleaner/start.bat) di folder project.

### Opsi 3 (PowerShell Lokal)

```powershell
cd C:\laragon\www\cleaner
powershell -ExecutionPolicy Bypass -File .\cleaner.ps1
```

## Tombol Kontrol (Keybinds)

| Tombol | Fungsi |
| --- | --- |
| **Ketik Karakter** | Filter / Cari aplikasi |
| **Backspace** | Hapus karakter pencarian |
| **Panah Atas / Bawah** | Pilih aplikasi |
| **Page Up / Page Down** | Scroll cepat |
| **Enter** | Mulai Uninstall & Deep Clean |
| **F5 / R** | Refresh daftar aplikasi |
| **Esc / Q** | Keluar |
