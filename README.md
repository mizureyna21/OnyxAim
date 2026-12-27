# OnyxAim

Macro presisi untuk game — gratis dan open source. Tampilan gelap onyx dengan aksen amber, navigasi *top command deck*, tanpa license key, tanpa aktivasi, dan tanpa Hardware ID.

![OnyxAim](docs/screenshots/os_main.png)

## Fitur

- 10 halaman: Konfigurasi, Profil, Macro, Mouse, Crosshair, Hotkey, Optimizer, Device, Pengaturan, Info.
- Semua fitur macro terbuka: kategori, senjata, action delay, sens/drag mouse, scope delay, profil, hotkey, crosshair, optimizer, dan device mode.
- Konfigurasi tersimpan di `onyxaim.json` dan folder `Profiles` di samping aplikasi.
- Tanpa key, tanpa ikatan perangkat, tanpa data lisensi.
- Tidak ada koneksi ke server lama: cek update dimatikan dan lapor bug diarahkan ke domain `.invalid`.

| Info | Macro |
| --- | --- |
| ![Info](docs/screenshots/os_info.png) | ![Macro](docs/screenshots/skin_macro.png) |

## Download & cara pakai

1. Unduh `OnyxAim-v1.0.0.zip` dari halaman **Releases**.
2. Ekstrak ke folder permanen, lalu jalankan `OnyxAim.exe` sebagai Administrator (UAC).
3. Aplikasi langsung terbuka. Tidak ada key yang perlu dimasukkan.

## Status open source

Versi ini adalah hasil *rebrand* dan *restyle* dari binary G-Macro v2.5.4. Mesin macro aslinya tidak diubah; yang diubah adalah identitas, tampilan, dan pembersihan sistem lisensi/HWID:

- Startup tidak lagi memanggil gerbang lisensi. `ct(bool)` sekarang hanya menyalakan status "OPEN SOURCE" dan memulai kustomisasi tampilan.
- Kartu Lisensi / Hardware ID / Salin HWID di halaman Info dihapus saat runtime; kartu Bantuan dan Tentang naik mengisi ruangnya.
- Proyek lisensi offline (`OnyxAim.License.Core`, activation form, keygen) tidak lagi dipakai dan tidak ada di repositori ini.
- Teks UI yang menyebut lisensi/HWID diganti; string "Info & lisensi" menjadi "Info & Open Source".
- Nama field internal `hwid` / `expectedHwid` masih ada di metadata DLL karena dipakai kode asli untuk diagnostik, tetapi tidak tampil sebagai menu.

## Struktur repositori

```
src/Patcher/            Tool dnlib yang mem-patch DLL utama dan tabel string runtime
src/OnyxAim.License/    Helper runtime: startup, top command deck, skin kontrol
assets/                 Ikon, logo, dan BACA-SAYA.txt
tools/build.py          Build + patch + assemble dari file dasar
tools/make_icon.py      Generator ikon/logo (butuh Pillow)
docs/screenshots/       Tangkapan layar
```

## Build dari source

Kebutuhan: Windows, .NET SDK 9, Python 3, dan file dasar G-Macro v2.5.4 milikmu sendiri (tidak ikut di repositori ini). Letakkan file dasar tersebut di `vendor/`:

```
vendor/G-Macro v2.5.4.dll
vendor/G-Macro v2.5.4.exe
vendor/G-Macro v2.5.4.deps.json
vendor/G-Macro v2.5.4.runtimeconfig.json
vendor/GSafeObfuscate.Runtime.dll
vendor/<runtime .NET dan folder bahasa lainnya>
```

Lalu jalankan:

```powershell
py -3 tools\build.py
```

Hasilnya ada di `dist/OnyxAim`. Tambahkan `--test` untuk melewati cek Administrator saat menguji UI, atau `--vendor <folder>` untuk memakai folder file dasar lain.

## Cara kerja

- **Patcher** (`src/Patcher/Program.cs`) memakai dnlib untuk mengganti metadata assembly, resource logo, peta warna `Color.FromArgb`, isi `ct(bool)`, cek update `Y()`, `OnPaint` milik `FlatButton`/`Dropdown`/`CardPanel`, dan tabel string terenkripsi di `GSafeObfuscate.Runtime.dll`.
- **OnyxAim.License** dipanggil dari method yang sudah dipatch:
  - `Gate.Boot()` memulai timer yang menerapkan title bar gelap dan layout.
  - `LayoutCustomizer` mengubah sidebar kiri menjadi top command deck 5 x 2.
  - `Skin` menggambar ulang tombol, dropdown, dan kartu; `ControlSkin` menambah tile ringkasan, frame input, dan menghapus kartu Lisensi di halaman Info.
- State animasi asli (hover/press/open) dibaca via reflection, jadi timer dan perilaku lama tetap berjalan.

## Keterbatasan

- `OnyxAim.exe` belum ditandatangani code-signing, jadi SmartScreen bisa menampilkan peringatan saat pertama dijalankan.
- Launch build release tanpa bypass Administrator belum diuji otomatis karena butuh persetujuan UAC; yang diuji adalah build `--test` yang identik kecuali cek admin.
- Fitur macro di dalam game tidak diuji interaktif di repo ini.
- Lapor bug online belum berfungsi karena server belum tersedia.
- Build release resmi juga menjalankan `rcedit` untuk ikon dan version info exe/DLL; `build.py` belum melakukan langkah itu.

## Lisensi & kredit

- Kode sumber di repositori ini (patcher, helper runtime, tools, aset baru): [MIT](LICENSE).
- Binary dasar G-Macro v2.5.4 adalah karya pembuat aslinya. Repositori ini tidak mengklaim hak atas kode asli tersebut; karena itu build dari source membutuhkan file dasar yang kamu sediakan sendiri di `vendor/`.
- Pastikan kamu punya hak untuk memakai dan membagikan binary dasar sebelum mendistribusikan hasil build.
