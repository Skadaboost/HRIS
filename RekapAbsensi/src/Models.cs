using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace RekapAbsensi
{
    /// <summary>Kode checkbox absensi, sama dengan nama kolom di tabel Absensi.</summary>
    public static class Flags
    {
        public static readonly string[] All = { "BM", "SK", "STK", "I", "M", "C", "CK" };

        public static string Describe(string code)
        {
            switch (code)
            {
                case "BM": return "Belum masuk (karyawan baru)";
                case "SK": return "Sakit dengan surat";
                case "STK": return "Sakit tanpa surat";
                case "I": return "Izin";
                case "M": return "Mangkir";
                case "C": return "Cuti";
                case "CK": return "Cuti khusus";
                default: return code;
            }
        }
    }

    /// <summary>Jadwal shift satpam (Shift S). Jam keluar lebih kecil dari jam masuk = keesokan harinya.</summary>
    public static class ShiftRules
    {
        public static readonly string[] Codes = { "", "P", "M", "PP", "OFF" };

        /// <summary>Max Lembur (jam) bawaan menurut jenis: karyawan biasa (C) = 56, satpam (S) = 96.</summary>
        public static int DefaultMaxLbr(string shift)
        {
            return string.Equals(shift, "S", StringComparison.OrdinalIgnoreCase) ? 96 : 56;
        }

        public static string Describe(string code)
        {
            switch (code)
            {
                case "P": return "Pagi 07:00-16:00";
                case "M": return "Malam 19:00-04:00";
                case "PP": return "Lanjut 24 jam (jam diisi manual)";
                case "OFF": return "Libur";
                default: return "";
            }
        }

        static Dictionary<string, TimeSpan[]> _standard;

        /// <summary>
        /// Jadwal rencana jam masuk/keluar (kolom InR/OutR) per shift. [0] = jam masuk, [1] = jam keluar.
        /// Standar 8 jam kerja + 1 jam istirahat: P 07:00-16:00, M 19:00-04:00 (keesokan hari).
        /// PP tetap tercantum (dipakai validasi jam masuk) tapi tidak menghasilkan InR/OutR.
        /// </summary>
        public static Dictionary<string, TimeSpan[]> Standard()
        {
            if (_standard == null)
            {
                var d = new Dictionary<string, TimeSpan[]>(StringComparer.OrdinalIgnoreCase);
                d["P"] = new[] { new TimeSpan(7, 0, 0), new TimeSpan(16, 0, 0) };
                d["M"] = new[] { new TimeSpan(19, 0, 0), new TimeSpan(4, 0, 0) };
                d["PP"] = new[] { new TimeSpan(7, 0, 0), new TimeSpan(7, 0, 0) };
                _standard = d;
            }
            return _standard;
        }

        /// <summary>Lama di tempat (jam masuk s/d keluar) sesuai jadwal: P/M = 9 (07-16 / 19-04), PP = 24.</summary>
        public static double ExpectedHours(string code)
        {
            switch (code)
            {
                case "P": case "M": return 9;
                case "PP": return 24;
                default: return 0;
            }
        }
    }

    public class DayRecord
    {
        public int Day;
        public DateTime Date;
        public string Stat = "K";          // K = kerja, L = libur
        public TimeSpan? In;
        public TimeSpan? Out;
        public string ShiftCode = "";      // P / M / PP / OFF, hanya untuk satpam (Shift S)
        public HashSet<string> FlagSet = new HashSet<string>();

        public bool IsHoliday;              // tanggal ini libur nasional (dari master)
        public string HolidayName = "";

        // Informasi asli dari PDF, untuk ditampilkan dan validasi
        public string PdfNote = "";
        public bool PdfFound;
        public bool PdfOffday;
        public bool PdfNotActive;
        public bool PdfForgotOut;

        public List<string> Issues = new List<string>();

        public string HariIndo { get { return Dates.HariIndo(Date); } }

        public bool HasFlag(string f) { return FlagSet.Contains(f); }

        public void SetFlag(string f, bool on)
        {
            if (on) FlagSet.Add(f); else FlagSet.Remove(f);
        }
    }

    public class Employee
    {
        public string Nik = "";
        public string Nama = "";
        public string Shift = "C";         // C = karyawan biasa, S = satpam
        public int MaxLbr = 56;
        public string KodeProyek = "";
        public string NmProyek = "";

        public bool InTemplate;
        public bool InPdf;
        public bool FromSavedMdb;          // dibuka dari MDB hasil rekap sebelumnya
        public bool Include = true;
        public string PdfNik = "";
        public string PdfNama = "";

        public DayRecord[] Days = new DayRecord[0];
        public List<string> EmployeeIssues = new List<string>();

        public string NikKey { get { return Nik.NormalizeNik(); } }

        public int IssueCount
        {
            get { return EmployeeIssues.Count + Days.Sum(d => d.Issues.Count); }
        }

        public void InitMonth(int year, int month)
        {
            int n = DateTime.DaysInMonth(year, month);
            Days = new DayRecord[n];
            for (int i = 0; i < n; i++)
            {
                var d = new DayRecord();
                d.Day = i + 1;
                d.Date = new DateTime(year, month, i + 1);
                d.Stat = d.Date.DayOfWeek == DayOfWeek.Sunday ? "L" : "K";
                Days[i] = d;
            }
        }
    }

    public class Project
    {
        public int Year;
        public int Month;
        public string KodeProyek = "";
        public string NmProyek = "";
        public List<Employee> Employees = new List<Employee>();

        public int DaysInMonth { get { return DateTime.DaysInMonth(Year, Month); } }

        /// <summary>Format kolom Periode di MDB, contoh "October 2026".</summary>
        public string Periode
        {
            get { return new DateTime(Year, Month, 1).ToString("MMMM yyyy", CultureInfo.InvariantCulture); }
        }

        public Employee FindByNik(string nik)
        {
            string key = nik.NormalizeNik();
            if (key.Length == 0) return null;
            return Employees.FirstOrDefault(e => e.NikKey == key);
        }

        public Employee FindByName(string nama)
        {
            string key = nama.NormalizeName();
            if (key.Length == 0) return null;
            return Employees.FirstOrDefault(e => e.Nama.NormalizeName() == key);
        }
    }

    public static class Dates
    {
        static readonly string[] Hari = { "Minggu", "Senin", "Selasa", "Rabu", "Kamis", "Jumat", "Sabtu" };

        public static string HariIndo(DateTime d) { return Hari[(int)d.DayOfWeek]; }

        public static readonly string[] BulanIndo =
        {
            "JANUARI", "FEBRUARI", "MARET", "APRIL", "MEI", "JUNI",
            "JULI", "AGUSTUS", "SEPTEMBER", "OKTOBER", "NOVEMBER", "DESEMBER"
        };

        /// <summary>Access menyimpan jam saja sebagai tanggal 30-12-1899 + jam.</summary>
        public static readonly DateTime AccessZero = new DateTime(1899, 12, 30);

        public static string Fmt(TimeSpan? t)
        {
            return t.HasValue ? t.Value.ToString(@"hh\:mm") : "";
        }

        public static string FmtOrNull(TimeSpan? t)
        {
            return t.HasValue ? t.Value.ToString(@"hh\:mm") : null;
        }

        public static TimeSpan? ParseOrNull(string s)
        {
            TimeSpan? t;
            return TryParseTime(s, out t) ? t : null;
        }

        /// <summary>Terima "8:05", "08:05", "0805", "08.05", "08:05:33". Detik dibuang.</summary>
        public static bool TryParseTime(string s, out TimeSpan? result)
        {
            result = null;
            s = (s ?? "").Trim().Replace('.', ':');
            if (s.Length == 0) return true;
            if (s.Length == 4 && s.All(char.IsDigit)) s = s.Substring(0, 2) + ":" + s.Substring(2);
            string[] p = s.Split(':');
            int h, m;
            if (p.Length < 2 || !int.TryParse(p[0], out h) || !int.TryParse(p[1], out m)) return false;
            if (h < 0 || h > 23 || m < 0 || m > 59) return false;
            result = new TimeSpan(h, m, 0);
            return true;
        }
    }

    public static class TextExt
    {
        /// <summary>NIK di PDF kadang "39902210", di MDB "3990.2210". Bandingkan angkanya saja.</summary>
        public static string NormalizeNik(this string nik)
        {
            var sb = new StringBuilder();
            foreach (char c in nik ?? "") if (char.IsDigit(c)) sb.Append(c);
            return sb.ToString();
        }

        /// <summary>Format NIK 8 digit menjadi "1234.5678" seperti di MDB.</summary>
        public static string FormatNik(this string nik)
        {
            string d = nik.NormalizeNik();
            return d.Length == 8 ? d.Substring(0, 4) + "." + d.Substring(4) : (nik ?? "").Trim();
        }

        public static string NormalizeName(this string s)
        {
            var sb = new StringBuilder();
            foreach (char c in (s ?? "").ToUpperInvariant()) if (char.IsLetter(c)) sb.Append(c);
            return sb.ToString();
        }
    }
}
