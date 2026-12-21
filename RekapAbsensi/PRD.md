# PRD — Rekap Absensi Karyawan (RekapAbsensi)

Dokumen ini menjelaskan *kebutuhan produk* aplikasi: untuk siapa, masalah apa yang
diselesaikan, dan apa saja yang harus bisa dilakukan. Untuk cara pakai langkah demi langkah
lihat `README.md`; untuk detail teknis lihat kode di `src/`.

| | |
|---|---|
| **Produk** | Rekap Absensi Karyawan (aplikasi desktop Windows) |
| **Status** | Dipakai produksi; pengembangan fitur masih berjalan |
| **Platform** | Windows, aplikasi desktop WinForms .NET Framework 4.x, 32-bit |
| **Pengguna** | Staf HR/payroll yang menyusun rekap absensi bulanan |
| **Dokumen terkait** | `README.md` (panduan pakai), kode `src/` (sumber kebenaran aturan) |

---

## 1. Latar belakang & masalah

Setiap bulan, staf HR harus mengubah **PDF rekap presensi** (keluaran aplikasi absensi)
menjadi **file MDB (Access 97)** yang dibaca oleh **sistem penggajian**. Dikerjakan manual,
proses ini:

- **Lama & rawan salah ketik** — ratusan baris jam masuk/keluar per proyek, disalin tangan.
- **Mudah terlewat** — hari kerja kosong, karyawan baru, pengajuan masih *pending*, atau
  tanggal libur nasional gampang lolos dari pemeriksaan.
- **Berulang untuk banyak proyek** — satu periode bisa mencakup beberapa proyek, masing-masing
  dengan template dan file keluaran sendiri, padahal PDF-nya tercampur.
- **Sulit direkap setahun** — melihat total cuti/mangkir/sakit per karyawan sepanjang tahun
  berarti membuka belasan file satu per satu.

Aplikasi ini mengotomatiskan penyalinan, **menandai** data yang perlu diperiksa manusia, dan
menulis MDB keluaran dengan struktur yang sama persis seperti template, sehingga langsung bisa
dipakai sistem penggajian.

## 2. Tujuan & bukan-tujuan

**Tujuan**
- Memangkas waktu menyusun rekap bulanan dan menekan kesalahan salin.
- Memunculkan secara otomatis setiap data yang meragukan agar diperiksa manusia sebelum ekspor.
- Mendukung banyak proyek dalam satu periode dari satu PDF campuran.
- Menghasilkan MDB keluaran yang **kompatibel penuh** dengan template (skema tidak berubah).
- Menyediakan laporan cetak per karyawan dan rekap tahunan.

**Bukan-tujuan**
- Bukan menghitung gaji/lembur — angka Lembur/Cepat/Lambat sengaja ditulis 0 dan dihitung
  oleh sistem penggajian.
- Bukan sumber data absensi — data presensi tetap berasal dari aplikasi absensi (PDF).
- Bukan aplikasi multi-user/berbasis server — ini alat desktop satu operator.
- Tidak mengubah tabel lain di MDB selain yang direkap.

## 3. Pengguna & lingkungan

- **Pengguna utama:** operator HR/payroll di Windows, bukan programmer.
- **Lingkungan:** Windows dengan .NET Framework 4.x bawaan; tidak perlu Visual Studio untuk
  menjalankan. Aplikasi 32-bit karena driver Access (Jet 4.0) hanya tersedia 32-bit.
- **Data masuk:** PDF presensi + file MDB template (Access 97, ber-password).
- **Data keluar:** file MDB per proyek untuk sistem penggajian; opsional PDF laporan & CSV.

## 4. Lingkup fitur (saat ini)

### 4.1 Impor & proses
- Baca **PDF presensi** (parsing mandiri, tanpa library eksternal); boleh beberapa PDF sekaligus.
- Baca **MDB template bulan lalu**: daftar karyawan (NIK, Shift, Max Lembur), kode/nama proyek,
  jadwal shift satpam, dan **struktur tabel** sebagai acuan keluaran.
- Cocokkan tiap baris PDF ke karyawan berdasarkan **NIK**.
- Periode (bulan/tahun) terdeteksi otomatis.

### 4.2 Banyak proyek sekaligus
- Pilih **beberapa MDB template** (satu per proyek); PDF boleh tercampur antar proyek.
- Karyawan dipilah ke proyeknya berdasarkan NIK di tiap template.
- Karyawan yang NIK-nya tak dikenal masuk ke proyek khusus **"(Tanpa Proyek)"** dan harus
  dipindahkan sebelum ekspor. (Jika hanya satu template dipilih, mereka masuk sebagai karyawan baru.)

### 4.3 Validasi & penandaan ("Perlu dicek")
Aplikasi menandai baris yang perlu diperhatikan, antara lain:
- Hari kerja kosong / "belum aktif di aplikasi absensi".
- Jam masuk atau jam keluar kosong.
- Durasi kerja tidak wajar; untuk satpam, jam/durasi tidak cocok dengan shift.
- Pengajuan di aplikasi absensi masih **Pending**.
- Ada centang (SK/C/…) tapi jam juga terisi.
- **Karyawan baru** (NIK tak ada di template): periksa NIK, Shift, Max Lembur.
- Shift satpam (P/M/PP) belum diisi.
- Tombol **Masalah berikutnya ▶** melompat antar baris bertanda.

### 4.4 Koreksi manual
- Ketik jam (`0745` atau `07:45`), kosongkan dengan Delete.
- **Klik kanan** beberapa baris: centang massal (BM/SK/STK/I/M/C/CK), ubah K/L, set shift satpam.
- Edit NIK/Nama/Shift/Max Lembur per karyawan.
- **Tambah/Hapus** karyawan dari rekap (master MDB tidak diubah); **Pindah proyek**.

### 4.5 Hari libur nasional
- Master tanggal libur (tanggal + keterangan) di `%APPDATA%\RekapAbsensi\libur-nasional.json`,
  berlaku lintas bulan/proyek.
- **Preload otomatis:** tombol mengisi daftar libur nasional suatu tahun (data bawaan 2025 & 2026
  mengikuti SKB 3 Menteri; tahun lain mengisi libur tetap + hari besar yang bisa dihitung pasti),
  non-destruktif (tanggal yang sudah ada dilewati), dengan peringatan agar diperiksa SKB resmi.
- Pada tanggal libur: karyawan **tanpa absen** otomatis jadi **Libur (L)** (bukan mangkir);
  karyawan yang **masuk** tetap tercatat jamnya; baris diberi warna & keterangan.

### 4.6 Aturan pengisian (ringkas)
- Ada jam → `Stat=K`, jam disimpan tanpa detik.
- `OFFDAY PROYEK` → `Stat=L`.
- Satpam (Shift S) → kode shift ditebak dari jam; `InR/OutR` diisi dari jadwal shift.
- Lembur/Cepat/Lambat → selalu **0** (dihitung sistem penggajian).
- **Max Lembur** default per jenis: **Shift C = 56 jam**, **Shift S = 96 jam**; dibawa per-orang
  dari template bila ada, bisa diubah manual.

### 4.7 Simpan pekerjaan bertahap
- **Simpan/Buka Progres** (`.rkp`, Ctrl+S): menyimpan seluruh keadaan kerja (data harian, centang,
  shift satpam, keterangan PDF, baris kuning, karyawan belum dicentang). **Bukan** hasil akhir.
- `.rkp` mengingat lokasi template tapi **tidak** menyimpan password (keamanan).
- Saat menutup dengan perubahan belum disimpan, aplikasi menawarkan simpan dulu.

### 4.8 Ekspor ke MDB
- **Ekspor Proyek Ini** atau **Ekspor Semua** (`KODE_Periode.mdb` per proyek dalam satu folder).
- Hanya menulis ulang tabel `Attendance`, `Absensi`, `ShiftSatpam`; tabel lain dipertahankan.
- Kolom yang tidak dikenali dipertahankan nilainya dari template (bulan lalu).

### 4.9 Laporan
- **Cetak PDF per nama:** lembar absensi bulanan, satu halaman A4 per karyawan, satu file
  (HTML A4 → buka di browser → Ctrl+P → Simpan sebagai PDF; tanpa library PDF).
- **Rekap Tahunan:** gabungkan sampai 12 bulan (boleh beberapa file MDB per bulan untuk banyak
  proyek) jadi tabel per karyawan: Cuti/CK/Mangkir/Sakit/Izin per bulan, total setahun, dan
  **sisa jatah cuti** (jatah 12 hari/tahun). Pemilih metrik bulanan; ekspor CSV & PDF.
  Digabung per NIK; bila orang yang sama ada di >1 file untuk bulan sama, nilainya dijumlahkan.

## 5. Kebutuhan fungsional (ringkas, dapat diuji)

| # | Kebutuhan |
|---|---|
| FR-1 | Sistem membaca PDF presensi dan mencocokkan tiap baris ke karyawan berdasarkan NIK. |
| FR-2 | Sistem membaca MDB template ber-password dan memakai strukturnya sebagai acuan keluaran. |
| FR-3 | Sistem mendukung >1 template (banyak proyek) dan memilah karyawan per NIK. |
| FR-4 | Sistem menandai tiap baris yang perlu diperiksa dengan alasannya. |
| FR-5 | Operator dapat mengoreksi jam, status, centang, dan data karyawan sebelum ekspor. |
| FR-6 | Sistem menerapkan master libur nasional; hari libur tanpa absen menjadi Libur, bukan mangkir. |
| FR-7 | Sistem dapat preload libur nasional suatu tahun secara non-destruktif. |
| FR-8 | Sistem menyimpan/memuat progres kerja (`.rkp`) tanpa menyimpan password. |
| FR-9 | Sistem mengekspor MDB per proyek dengan skema identik template; Lembur/Cepat/Lambat = 0. |
| FR-10 | Sistem mencetak lembar absensi bulanan per karyawan (A4, satu file). |
| FR-11 | Sistem menghasilkan rekap tahunan per karyawan (C/CK/M/Sakit/Izin + sisa jatah cuti). |

## 6. Kebutuhan non-fungsional

- **Kompatibilitas data:** MDB keluaran harus dapat dibuka sistem penggajian tanpa penyesuaian
  skema; nama/urutan/tipe kolom mengikuti template.
- **Keandalan:** kegagalan membuka satu file tidak boleh merusak data lain; simpan setelan bersifat
  atomik; menutup aplikasi menawarkan simpan progres.
- **Keamanan & privasi:** password MDB tidak disimpan dalam `.rkp`; bila "Ingat password" dipakai,
  password disimpan terenkripsi (DPAPI) di setelan lokal. Data karyawan tidak dikirim ke mana pun
  (aplikasi sepenuhnya luring).
- **Kemudahan pakai:** operator non-teknis; alur jelas, data meragukan diberi warna, ukuran jendela
  menyesuaikan layar (toolbar melipat agar tombol tidak terpotong di layar kecil).
- **Ketergantungan minimal:** tanpa library PDF/Excel eksternal; parsing PDF & laporan dibuat sendiri;
  laporan PDF via cetak browser.
- **Portabilitas:** satu folder berisi `.exe` + aset; bisa dijalankan dari folder tetap; ada pembuat
  shortcut desktop.

## 7. Asumsi & batasan

- Template MDB adalah Access 97 (Jet), ber-password, dengan tabel `Attendance`, `Absensi`,
  `ShiftSatpam`.
- Semua MDB dalam satu sesi memakai password yang sama.
- Driver Jet 4.0 (32-bit) terpasang di Windows operator.
- Jadwal shift satpam, Max Lembur default, dan jatah cuti dapat berubah mengikuti kebijakan; nilainya
  terpusat di `src/Models.cs` (`ShiftRules`) dan alur rekap tahunan.
- Tanggal hari besar keagamaan harus selalu diverifikasi dengan SKB resmi sebelum dipakai.

## 8. Di luar lingkup / rencana lanjutan

- Perhitungan gaji/lembur (tetap di sistem penggajian).
- Konfigurasi jatah cuti & jadwal shift lewat UI (saat ini di kode).
- Dukungan format database selain Access 97.
- Mode multi-user / berbasis server.

## 9. Metrik keberhasilan

- Waktu menyusun rekap bulanan turun signifikan dibanding manual.
- Jumlah koreksi pasca-ekspor (kesalahan yang lolos) mendekati nol.
- MDB keluaran diterima sistem penggajian tanpa penyesuaian manual.

## 10. Glosarium

- **Template MDB** — MDB rekap bulan lalu; sumber daftar karyawan & struktur keluaran.
- **Stat K/L** — status hari: K = kerja, L = libur.
- **InR/OutR** — jam masuk/keluar *rencana* (jadwal), khusus satpam.
- **Shift C / S** — C = karyawan biasa, S = satpam.
- **Kode shift satpam** — P (pagi), M (malam), PP (lanjut/24 jam), OFF (libur).
- **`.rkp`** — berkas progres kerja aplikasi (bukan hasil akhir).
- **Cuti (C) / CK** — cuti tahunan (mengurangi jatah) / cuti khusus (tidak mengurangi jatah).
