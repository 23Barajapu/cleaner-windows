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
1. **Opsi 1 (Paling Mudah)**: Klik dua kali file `start.bat` di folder project.
2. **Opsi 2 (PowerShell dari mana saja)**:
   ```powershell
   powershell -ExecutionPolicy Bypass -File C:\laragon\www\cleaner\cleaner.ps1
   ```
3. **Opsi 3 (Masuk ke folder dulu)**:
   ```powershell
   cd C:\laragon\www\cleaner
   powershell -ExecutionPolicy Bypass -File .\cleaner.ps1
   ```

## Tombol Kontrol (Keybinds)
| Tombol | Fungsi |
|---|---|
| **Ketik Karakter** | Filter / Cari aplikasi |
| **Backspace** | Hapus karakter pencarian |
| **Panah Atas / Bawah** | Pilih aplikasi |
| **Page Up / Page Down** | Scroll cepat |
| **Enter** | Mulai Uninstall & Deep Clean |
| **F5 / R** | Refresh daftar aplikasi |
| **Esc / Q** | Keluar |
