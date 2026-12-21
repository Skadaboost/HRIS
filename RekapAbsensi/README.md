# Rekap Absensi Karyawan

Aplikasi desktop Windows untuk mengubah PDF rekap presensi (dari aplikasi absensi) menjadi
file MDB rekap bulanan (format Access 97), dengan pemeriksaan otomatis data yang perlu dicek.

## Cara pakai

1. **Template MDB**: pilih file MDB rekap **bulan lalu** (mis. `P.0002_September 2026.mdb`),
   isi password MDB. Dari file ini aplikasi mengambil daftar karyawan (NIK, Shift, Max Lembur),
   kode/nama proyek, jadwal shift satpam, dan struktur tabel.
2. **PDF absensi**: pilih PDF rekap presensi (boleh lebih dari satu). Periode terisi otomatis.
3. Klik **Proses**.
4. Periksa baris **kuning** (kolom *Perlu dicek* menjelaskan alasannya).
   - Ketik jam: `0745` atau `07:45`. Tombol Delete mengosongkan jam.
   - **Klik kanan** pada beberapa baris untuk centang massal (BM, SK, C, ...) atau ubah K/L.
   - **Masalah berikutnya ▶** melompat ke masalah berikutnya.
   - Karyawan yang tidak ada di PDF disembunyikan; centang *Tampilkan karyawan yang tidak diekspor*
     lalu centang namanya bila masih aktif.
5. Klik **Ekspor ke MDB...**

## Banyak proyek sekaligus

Tiap proyek punya MDB template sendiri dan diekspor ke MDB sendiri, tapi PDF-nya boleh tercampur.

1. Di **Template MDB**, klik **Pilih...** lalu pilih **beberapa** file MDB sekaligus (satu per proyek).
2. Pilih PDF (boleh berisi karyawan dari banyak proyek), klik **Proses**.
3. Aplikasi memilah tiap karyawan ke proyeknya berdasarkan NIK di tiap template. Pilih proyek yang
   dikerjakan lewat dropdown **Proyek** di kiri atas.
4. Ekspor:
   - **Ekspor Proyek Ini...** → simpan MDB untuk proyek yang sedang aktif.
   - **Ekspor Semua...** → pilih satu folder; tiap proyek disimpan sebagai `KODE_Periode.mdb`.

Karyawan yang NIK-nya tidak ada di template mana pun masuk ke proyek khusus **"(Tanpa Proyek)"**.
Pindahkan mereka ke proyek yang benar dengan tombol **Pindah proyek...** sebelum ekspor
(proyek "(Tanpa Proyek)" sendiri tidak bisa diekspor). Kalau hanya satu template yang dipilih,
karyawan tak dikenal otomatis masuk ke proyek itu sebagai karyawan baru.

## Edit daftar karyawan

Di bawah daftar karyawan ada tombol:
- **+ Tambah** — tambah karyawan baru ke proyek aktif, lalu isi NIK/Nama/Shift.
- **Hapus** — buang karyawan terpilih dari rekap (master di MDB tidak diubah). Bisa pilih beberapa sekaligus.
- **Pindah proyek...** — pindahkan karyawan terpilih ke proyek lain (Max Lembur menyesuaikan jenis di proyek tujuan).

NIK, Nama, Shift, dan Max Lembur tiap karyawan juga bisa diubah langsung di kolom atas grid.

## Menyimpan pekerjaan bertahap

Belum selesai dan ingin dilanjutkan nanti? Pakai **💾 Simpan Progres** (atau **Ctrl+S**). Ini membuat file
`.rkp` yang menyimpan *seluruh* keadaan kerja: data harian, centang, kode shift satpam, keterangan dari PDF,
baris yang masih bertanda kuning, serta karyawan yang belum dicentang. Lanjutkan lain waktu dengan
**📂 Buka Progres** — tampilan kembali persis seperti saat ditinggalkan.

- File `.rkp` **bukan** hasil akhir. MDB tetap dibuat lewat **Ekspor ke MDB...** saat rekap sudah beres.
- File `.rkp` mengingat lokasi template MDB, tapi **tidak** menyimpan password (demi keamanan). Saat Ekspor,
  pastikan password MDB terisi dan file template masih ada.
- Saat menutup aplikasi dengan perubahan yang belum disimpan, aplikasi menawarkan simpan progres dulu.

Alternatif lama: **Buka hasil rekap (lanjutkan)...** membaca kembali file MDB yang sudah diekspor
(tanpa keterangan PDF). Untuk pekerjaan bertahap, **Simpan/Buka Progres** lebih lengkap.

## Aturan pengisian

| Dari PDF | Ke MDB |
|---|---|
| Ada jam masuk/keluar | `Stat=K`, jam disimpan tanpa detik |
| `OFFDAY PROYEK` | `Stat=L` |
| Hari kerja kosong / `BELUM AKTIF DI APLIKASI` | `Stat=K`, ditandai untuk dicek |
| Satpam (Shift S) | Kode shift ditebak dari jam absen, `InR/OutR` diisi jadwal shift (lihat di bawah) |
| Lembur / Cepat / Lambat | Selalu 0 (dihitung sistem penggajian) |

### Hari libur nasional

Klik **Hari Libur Nasional...** di baris atas untuk mengisi master tanggal libur (tanggal + keterangan).
Master ini tersimpan di `%APPDATA%\RekapAbsensi\libur-nasional.json` dan berlaku lintas bulan/proyek.

Pada tanggal libur nasional:
- Karyawan yang **tidak** ada absen → otomatis jadi **Libur (L)**, jadi tidak muncul "hari kerja kosong"
  dan tidak perlu ditandai mangkir.
- Karyawan yang **masuk** di tanggal itu → jam absennya tetap tercatat seperti biasa (lembur dihitung sistem penggajian).
- Baris tanggal libur diberi warna merah muda dan keterangan "Libur Nasional: ...".

Mengubah master akan langsung diterapkan ke data yang sedang dibuka (hanya hari yang masih kosong yang dijadikan L;
hari yang sudah Anda isi tidak diubah).

### Max Lembur

Terisi otomatis dari jenis karyawan: **Shift C (karyawan biasa) = 56 jam**, **Shift S (satpam) = 96 jam**.
Nilai ikut berubah saat Shift diganti. Untuk pengecualian, ubah angkanya manual di kotak Max Lembur
(nilai manual akan ter-reset bila Shift diganti lagi). Angka bawaan ada di `ShiftRules.DefaultMaxLbr` di `src/Models.cs`.
Membuka kembali hasil rekap yang sudah disimpan tidak menimpa nilai ini.

### Shift satpam

| Kode | Shift | Jadwal (`InR`-`OutR`) | Ditebak bila |
|---|---|---|---|
| `P` | Pagi | 07:00 - 16:00 | masuk pagi, pulang sore/malam |
| `M` | Malam | 19:00 - 04:00 (esok hari) | masuk sore/malam |
| `PP` | Lanjut | 24 jam, `InR/OutR` dikosongkan (diisi manual) | masuk pagi, pulang pagi esok hari |
| `OFF` | Libur | - | hari libur (`Stat=L`) |

Standar `P`/`M` = 8 jam kerja + 1 jam istirahat (≈ 9 jam di tempat). Shift `PP` tidak punya jam
rencana otomatis, jadi `InR/OutR`-nya dikosongkan dan diisi manual bila perlu.
Jadwal ada di `src/Models.cs` (kelas `ShiftRules`) bila suatu saat berubah.

Tabel yang ditulis ulang: `Attendance`, `Absensi`, `ShiftSatpam`. Tabel lain di MDB tidak disentuh.

## Ikon & shortcut desktop

Aplikasi sudah memakai ikon sendiri (tertanam di `RekapAbsensi.exe`, sumbernya `app.ico`).

Untuk membuat shortcut di Desktop: **salin dulu seluruh folder `RekapAbsensi` ke lokasi tetap**
(mis. `C:\RekapAbsensi`), lalu klik dua kali **`Buat Shortcut Desktop.bat`**. Shortcut akan menunjuk ke
`bin\RekapAbsensi.exe` di folder itu. (Kalau dibuat saat folder masih di lokasi sementara, shortcut-nya
akan rusak begitu folder pindah.)

## Build ulang dari kode

```powershell
.\build.ps1
```

Tidak perlu Visual Studio: memakai compiler .NET Framework 4.x bawaan Windows. Hasil: `bin\RekapAbsensi.exe` (32-bit).
