using System;
using System.Collections.Generic;

namespace RekapAbsensi
{
    public class HolidayPreset
    {
        public List<Holiday> Items = new List<Holiday>();
        /// <summary>true bila libur keagamaan (Islam/Imlek/Nyepi/Waisak) tersedia untuk tahun ini.</summary>
        public bool Complete;
    }

    /// <summary>
    /// Daftar hari libur nasional Indonesia bawaan (mengikuti SKB 3 Menteri) untuk mengisi master libur otomatis.
    /// Hanya libur nasional, bukan cuti bersama. Tanggal hari besar keagamaan tetap perlu diperiksa dengan SKB resmi.
    /// </summary>
    public static class HolidayPresets
    {
        public static HolidayPreset For(int year)
        {
            var p = new HolidayPreset();
            List<Holiday> curated;
            if (Curated.TryGetValue(year, out curated)) { p.Items = curated; p.Complete = true; }
            else { p.Items = Deterministic(year); p.Complete = false; }
            return p;
        }

        static Holiday H(int y, int m, int d, string name)
        {
            return new Holiday { Date = new DateTime(y, m, d).ToString("yyyy-MM-dd"), Name = name };
        }

        static readonly Dictionary<int, List<Holiday>> Curated = new Dictionary<int, List<Holiday>>
        {
            { 2025, new List<Holiday> {
                H(2025,1,1,"Tahun Baru Masehi"),
                H(2025,1,27,"Isra Mikraj Nabi Muhammad SAW"),
                H(2025,1,29,"Tahun Baru Imlek 2576"),
                H(2025,3,29,"Hari Suci Nyepi (Tahun Baru Saka 1947)"),
                H(2025,3,31,"Idul Fitri 1446 H"),
                H(2025,4,1,"Idul Fitri 1446 H (hari kedua)"),
                H(2025,4,18,"Wafat Yesus Kristus"),
                H(2025,4,20,"Hari Paskah"),
                H(2025,5,1,"Hari Buruh Internasional"),
                H(2025,5,12,"Hari Raya Waisak 2569 BE"),
                H(2025,5,29,"Kenaikan Yesus Kristus"),
                H(2025,6,1,"Hari Lahir Pancasila"),
                H(2025,6,6,"Idul Adha 1446 H"),
                H(2025,6,27,"Tahun Baru Islam 1447 H"),
                H(2025,8,17,"Hari Kemerdekaan RI"),
                H(2025,9,5,"Maulid Nabi Muhammad SAW"),
                H(2025,12,25,"Hari Raya Natal"),
            } },
            { 2026, new List<Holiday> {
                H(2026,1,1,"Tahun Baru Masehi"),
                H(2026,1,16,"Isra Mikraj Nabi Muhammad SAW"),
                H(2026,2,17,"Tahun Baru Imlek 2577"),
                H(2026,3,19,"Hari Suci Nyepi (Tahun Baru Saka 1948)"),
                H(2026,3,21,"Idul Fitri 1447 H"),
                H(2026,3,22,"Idul Fitri 1447 H (hari kedua)"),
                H(2026,4,3,"Wafat Yesus Kristus"),
                H(2026,4,5,"Hari Paskah"),
                H(2026,5,1,"Hari Buruh Internasional"),
                H(2026,5,14,"Kenaikan Yesus Kristus"),
                H(2026,5,27,"Idul Adha 1447 H"),
                H(2026,5,31,"Hari Raya Waisak 2570 BE"),
                H(2026,6,1,"Hari Lahir Pancasila"),
                H(2026,6,16,"Tahun Baru Islam 1448 H"),
                H(2026,8,17,"Hari Kemerdekaan RI"),
                H(2026,8,25,"Maulid Nabi Muhammad SAW"),
                H(2026,12,25,"Hari Raya Natal"),
            } },
        };

        /// <summary>Untuk tahun tanpa data kurasi: hanya libur tetap + hari besar Kristen (bisa dihitung pasti).</summary>
        static List<Holiday> Deterministic(int y)
        {
            DateTime easter = Easter(y);
            var list = new List<Holiday>
            {
                H(y, 1, 1, "Tahun Baru Masehi"),
                new Holiday { Date = easter.AddDays(-2).ToString("yyyy-MM-dd"), Name = "Wafat Yesus Kristus" },
                new Holiday { Date = easter.ToString("yyyy-MM-dd"), Name = "Hari Paskah" },
                H(y, 5, 1, "Hari Buruh Internasional"),
                new Holiday { Date = easter.AddDays(39).ToString("yyyy-MM-dd"), Name = "Kenaikan Yesus Kristus" },
                H(y, 6, 1, "Hari Lahir Pancasila"),
                H(y, 8, 17, "Hari Kemerdekaan RI"),
                H(y, 12, 25, "Hari Raya Natal"),
            };
            list.Sort((a, b) => string.CompareOrdinal(a.Date, b.Date));
            return list;
        }

        /// <summary>Tanggal Minggu Paskah (algoritma Gregorian / Computus).</summary>
        static DateTime Easter(int y)
        {
            int a = y % 19, b = y / 100, c = y % 100, d = b / 4, e = b % 4;
            int f = (b + 8) / 25, g = (b - f + 1) / 3;
            int h = (19 * a + b - d - g + 15) % 30;
            int i = c / 4, k = c % 4;
            int l = (32 + 2 * e + 2 * i - h - k) % 7;
            int m = (a + 11 * h + 22 * l) / 451;
            int month = (h + l - 7 * m + 114) / 31;
            int day = ((h + l - 7 * m + 114) % 31) + 1;
            return new DateTime(y, month, day);
        }
    }
}
