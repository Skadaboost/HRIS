using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace RekapAbsensi
{
    /// <summary>Satu baris rekap cuti tahunan untuk satu karyawan.</summary>
    public class CutiRow
    {
        public string Nik = "";
        public string Nama = "";
        public string Proyek = "";
        public int[] C = new int[13];        // cuti (C) per bulan, index 1..12
        public int[] CK = new int[13];       // cuti khusus (CK) per bulan
        public int[] Mangkir = new int[13];  // mangkir (M) per bulan
        public int[] Sakit = new int[13];    // sakit (SK + STK) per bulan
        public int[] Izin = new int[13];     // izin (I) per bulan

        public int TotalC { get { return C.Skip(1).Sum(); } }
        public int TotalCK { get { return CK.Skip(1).Sum(); } }
        public int TotalMangkir { get { return Mangkir.Skip(1).Sum(); } }
        public int TotalSakit { get { return Sakit.Skip(1).Sum(); } }
        public int TotalIzin { get { return Izin.Skip(1).Sum(); } }

        /// <summary>Nilai bulanan untuk metrik terpilih: "C","CK","M","SK","I".</summary>
        public int[] ByMetric(string m)
        {
            switch (m)
            {
                case "CK": return CK;
                case "M": return Mangkir;
                case "SK": return Sakit;
                case "I": return Izin;
                default: return C;
            }
        }

        public int TotalByMetric(string m)
        {
            switch (m)
            {
                case "CK": return TotalCK;
                case "M": return TotalMangkir;
                case "SK": return TotalSakit;
                case "I": return TotalIzin;
                default: return TotalC;
            }
        }
    }

    public class CutiRekapResult
    {
        public int Year;
        public int Jatah = 12;
        public List<CutiRow> Rows = new List<CutiRow>();
        public bool[] MonthPresent = new bool[13];
        public List<string> Warnings = new List<string>();
    }

    /// <summary>Menggabungkan beberapa MDB bulanan menjadi rekap cuti satu tahun per karyawan.</summary>
    public static class CutiRekap
    {
        /// <summary>Ambil bulan/tahun dari kolom Bulan di tabel Attendance MDB.</summary>
        public static DateTime? MonthOf(TemplateData tpl)
        {
            Dictionary<string, Dictionary<string, object>> att;
            if (!tpl.Rows.TryGetValue("Attendance", out att)) return null;
            foreach (var row in att.Values)
            {
                object v;
                if (row.TryGetValue("Bulan", out v) && v is DateTime) return (DateTime)v;
            }
            return null;
        }

        public static CutiRekapResult Build(IList<TemplateData> tpls, int jatah)
        {
            var res = new CutiRekapResult { Jatah = jatah };
            var byNik = new Dictionary<string, CutiRow>();
            var years = new List<int>();
            var filled = new HashSet<string>();     // "nik|bulan" yang sudah terisi (deteksi orang ganda per bulan)
            var dupWarned = new HashSet<string>();

            foreach (var tpl in tpls)
            {
                string fname = Path.GetFileName(tpl.Path);
                var dt = MonthOf(tpl);
                if (dt == null) { res.Warnings.Add(fname + ": kolom Bulan tidak terbaca, file dilewati."); continue; }
                int month = dt.Value.Month, year = dt.Value.Year;
                years.Add(year);
                res.MonthPresent[month] = true;   // beberapa file (proyek) untuk bulan yang sama itu normal

                Dictionary<string, Dictionary<string, object>> abs;
                if (!tpl.Rows.TryGetValue("Absensi", out abs))
                { res.Warnings.Add(fname + ": tabel Absensi tidak ada, cuti bulan ini dianggap 0."); continue; }

                foreach (var e in tpl.Employees)
                {
                    string key = e.NikKey;
                    if (key.Length == 0) continue;
                    CutiRow row;
                    if (!byNik.TryGetValue(key, out row))
                    {
                        row = new CutiRow { Nik = e.Nik, Nama = e.Nama, Proyek = e.KodeProyek };
                        byNik[key] = row;
                    }
                    if (row.Nama.Length == 0 && e.Nama.Length > 0) row.Nama = e.Nama;

                    Dictionary<string, object> arow;
                    if (!abs.TryGetValue(key, out arow)) continue;

                    // Normalnya tiap NIK hanya ada di satu file per bulan (satu proyek). Kalau orang yang
                    // sama muncul di >1 file untuk bulan yang sama, nilainya DIJUMLAHKAN (mis. pindah proyek
                    // di tengah bulan), bukan ditimpa.
                    if (!filled.Add(key + "|" + month) && dupWarned.Add(key + "|" + month) && res.Warnings.Count < 200)
                        res.Warnings.Add(row.Nama + " (" + row.Nik + ") ada di lebih dari satu file untuk bulan "
                            + Dates.BulanIndo[month - 1] + "; nilainya dijumlahkan.");
                    row.C[month] += CountDays(arow, "C");
                    row.CK[month] += CountDays(arow, "CK");
                    row.Mangkir[month] += CountDays(arow, "M");
                    row.Sakit[month] += CountDays(arow, "SK") + CountDays(arow, "STK");
                    row.Izin[month] += CountDays(arow, "I");
                }
            }

            res.Year = years.Count > 0
                ? years.GroupBy(y => y).OrderByDescending(g => g.Count()).ThenByDescending(g => g.Key).First().Key
                : DateTime.Today.Year;
            if (years.Distinct().Count() > 1)
                res.Warnings.Add("File mencakup lebih dari satu tahun (" + string.Join(", ", years.Distinct().OrderBy(y => y))
                    + "). Rekap ditampilkan jadi satu; sebaiknya pilih MDB satu tahun saja.");

            res.Rows = byNik.Values.OrderBy(r => r.Nama, StringComparer.OrdinalIgnoreCase).ToList();
            return res;
        }

        /// <summary>Hitung jumlah hari bertanda pada kolom harian (mis. "C1".."C31"); nilai bukan 0 dihitung 1 hari.</summary>
        static int CountDays(Dictionary<string, object> row, string prefix)
        {
            int n = 0;
            for (int d = 1; d <= 31; d++)
            {
                object v;
                if (row.TryGetValue(prefix + d, out v) && v != null && !(v is DBNull))
                {
                    try { if (Convert.ToInt32(v) != 0) n++; }
                    catch { }
                }
            }
            return n;
        }
    }
}
