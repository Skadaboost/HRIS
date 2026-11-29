using System;
using System.Collections.Generic;
using System.Linq;

namespace RekapAbsensi
{
    /// <summary>Menggabungkan master karyawan dari template dengan data PDF, lalu memvalidasi.</summary>
    public static class ProjectBuilder
    {
        /// <summary>Master hari libur nasional (tanggal 00:00 -> nama). Diisi oleh MainForm saat mulai / sesudah diedit.</summary>
        public static Dictionary<DateTime, string> Holidays = new Dictionary<DateTime, string>();

        /// <summary>Tandai hari libur nasional pada tiap tanggal. applyStat=true menjadikan L bila belum ada absen.</summary>
        public static void MarkHolidays(Employee e, bool applyStat)
        {
            foreach (var d in e.Days)
            {
                string name;
                d.IsHoliday = Holidays.TryGetValue(d.Date.Date, out name);
                d.HolidayName = d.IsHoliday ? name : "";
                if (d.IsHoliday && applyStat && d.Stat == "K" && !d.In.HasValue && !d.Out.HasValue && d.FlagSet.Count == 0)
                {
                    d.Stat = "L"; // libur nasional tanpa absen: bukan hari kerja kosong / mangkir
                    if (e.Shift == "S") d.ShiftCode = "OFF";
                }
            }
        }

        public static Project Build(TemplateData tpl, IList<PdfResult> pdfs, int year, int month, List<string> log)
        {
            var p = new Project { Year = year, Month = month };
            if (tpl != null)
            {
                p.KodeProyek = tpl.KodeProyek;
                p.NmProyek = tpl.NmProyek;
                foreach (var t in tpl.Employees)
                {
                    var e = new Employee
                    {
                        Nik = t.Nik, Nama = t.Nama, Shift = t.Shift, MaxLbr = t.MaxLbr > 0 ? t.MaxLbr : ShiftRules.DefaultMaxLbr(t.Shift),
                        KodeProyek = t.KodeProyek, NmProyek = t.NmProyek, InTemplate = true, Include = false
                    };
                    e.InitMonth(year, month);
                    p.Employees.Add(e);
                }
            }

            foreach (var pdf in pdfs)
            {
                if (pdf.Year != year || pdf.Month != month)
                    log.Add("Periode PDF " + pdf.Month + "/" + pdf.Year + " berbeda dengan periode rekap " + month + "/" + year + ".");
                foreach (var pe in pdf.Employees)
                {
                    var e = p.FindByNik(pe.Nik);
                    if (e == null)
                    {
                        e = p.FindByName(pe.Nama);
                        if (e != null) log.Add(pe.Nama + ": NIK di PDF (" + pe.Nik + ") beda dengan master (" + e.Nik + "), dicocokkan lewat nama.");
                    }
                    if (e == null)
                    {
                        e = new Employee { Nik = pe.Nik.FormatNik(), Nama = pe.Nama, MaxLbr = ShiftRules.DefaultMaxLbr("C"), KodeProyek = p.KodeProyek, NmProyek = p.NmProyek };
                        e.InitMonth(year, month);
                        p.Employees.Add(e);
                        log.Add(pe.Nama + ": karyawan baru (tidak ada di template).");
                    }
                    else if (e.Nama.NormalizeName() != pe.Nama.NormalizeName())
                    {
                        log.Add(e.Nik + ": nama di PDF \"" + pe.Nama + "\", di master \"" + e.Nama + "\". Dipakai nama master.");
                    }
                    e.InPdf = true;
                    e.Include = true;
                    e.PdfNik = pe.Nik;
                    e.PdfNama = pe.Nama;
                    ApplyPdf(e, pe);
                }
            }

            p.Employees = p.Employees
                .OrderBy(e => e.Include ? 0 : 1)
                .ThenBy(e => e.Nama, StringComparer.OrdinalIgnoreCase)
                .ToList();
            foreach (var e in p.Employees) { MarkHolidays(e, true); Validate(e); }
            return p;
        }

        public const string NoProjectKode = "(Tanpa Proyek)";

        /// <summary>
        /// Satu PDF (atau beberapa) berisi karyawan banyak proyek. Tiap template = satu proyek.
        /// Karyawan PDF dipilah ke proyek yang master NIK-nya memuatnya. Yang tak cocok:
        /// kalau hanya ada 1 proyek, masuk ke proyek itu sebagai karyawan baru; kalau lebih dari satu,
        /// masuk ke proyek khusus "(Tanpa Proyek)" untuk dipindahkan manual.
        /// </summary>
        public static List<Project> BuildMulti(IList<TemplateData> tpls, IList<PdfResult> pdfs, int year, int month, List<string> log)
        {
            var projects = new List<Project>();
            foreach (var tpl in tpls)
            {
                var p = new Project { Year = year, Month = month, KodeProyek = tpl.KodeProyek, NmProyek = tpl.NmProyek };
                foreach (var t in tpl.Employees)
                {
                    var e = new Employee
                    {
                        Nik = t.Nik, Nama = t.Nama, Shift = t.Shift, MaxLbr = t.MaxLbr > 0 ? t.MaxLbr : ShiftRules.DefaultMaxLbr(t.Shift),
                        KodeProyek = t.KodeProyek, NmProyek = t.NmProyek, InTemplate = true, Include = false
                    };
                    e.InitMonth(year, month);
                    p.Employees.Add(e);
                }
                projects.Add(p);
            }

            Project bucket = null; // (Tanpa Proyek), dibuat bila perlu

            foreach (var pdf in pdfs)
            {
                if (pdf.Year != year || pdf.Month != month)
                    log.Add("Periode PDF " + pdf.Month + "/" + pdf.Year + " berbeda dengan periode rekap " + month + "/" + year + ".");
                foreach (var pe in pdf.Employees)
                {
                    Project owner = null;
                    Employee e = null;
                    foreach (var p in projects) { e = p.FindByNik(pe.Nik); if (e != null) { owner = p; break; } }
                    if (e == null)
                        foreach (var p in projects)
                        {
                            e = p.FindByName(pe.Nama);
                            if (e != null) { owner = p; log.Add(pe.Nama + ": NIK di PDF (" + pe.Nik + ") beda dengan master " + p.KodeProyek + " (" + e.Nik + "), dicocokkan lewat nama."); break; }
                        }
                    if (e == null)
                    {
                        if (projects.Count == 1) owner = projects[0];
                        else { if (bucket == null) { bucket = new Project { Year = year, Month = month, KodeProyek = NoProjectKode, NmProyek = "" }; projects.Add(bucket); } owner = bucket; }
                        e = new Employee { Nik = pe.Nik.FormatNik(), Nama = pe.Nama, MaxLbr = ShiftRules.DefaultMaxLbr("C"), KodeProyek = owner.KodeProyek, NmProyek = owner.NmProyek };
                        e.InitMonth(year, month);
                        owner.Employees.Add(e);
                        log.Add(pe.Nama + " (" + pe.Nik + "): tidak ada di template" + (owner == bucket ? " mana pun → masuk " + NoProjectKode : "") + ".");
                    }
                    else if (e.Nama.NormalizeName() != pe.Nama.NormalizeName())
                        log.Add(e.Nik + ": nama di PDF \"" + pe.Nama + "\", di master \"" + e.Nama + "\". Dipakai nama master.");

                    e.InPdf = true; e.Include = true; e.PdfNik = pe.Nik; e.PdfNama = pe.Nama;
                    ApplyPdf(e, pe);
                }
            }

            foreach (var p in projects)
            {
                p.Employees = p.Employees.OrderBy(e => e.Include ? 0 : 1).ThenBy(e => e.Nama, StringComparer.OrdinalIgnoreCase).ToList();
                foreach (var e in p.Employees) { MarkHolidays(e, true); Validate(e); }
            }
            return projects;
        }

        /// <summary>Buka MDB hasil rekap (bulan berjalan) untuk melanjutkan pekerjaan.</summary>
        public static Project FromSavedMdb(TemplateData tpl)
        {
            var att = tpl.Rows["Attendance"];
            var first = att.Values.FirstOrDefault();
            if (first == null) throw new InvalidOperationException("Tabel Attendance di MDB ini kosong.");
            object bulan;
            if (!first.TryGetValue("Bulan", out bulan) || !(bulan is DateTime))
                throw new InvalidOperationException("Kolom Bulan di tabel Attendance tidak terbaca.");
            var month = (DateTime)bulan;

            var p = new Project { Year = month.Year, Month = month.Month, KodeProyek = tpl.KodeProyek, NmProyek = tpl.NmProyek };
            foreach (var t in tpl.Employees)
            {
                var e = new Employee
                {
                    Nik = t.Nik, Nama = t.Nama, Shift = t.Shift, MaxLbr = t.MaxLbr,
                    KodeProyek = t.KodeProyek, NmProyek = t.NmProyek, InTemplate = true, FromSavedMdb = true
                };
                e.InitMonth(p.Year, p.Month);
                var a = tpl.RowFor("Attendance", e.NikKey);
                e.Include = a != null;
                var ab = tpl.RowFor("Absensi", e.NikKey);
                var ss = tpl.RowFor("ShiftSatpam", e.NikKey);
                foreach (var d in e.Days)
                {
                    if (a != null)
                    {
                        string st = Get(a, "Stat" + d.Day) as string;
                        if (!string.IsNullOrEmpty(st)) d.Stat = st.Trim().ToUpperInvariant();
                        d.In = TimeOf(Get(a, "In" + d.Day));
                        d.Out = TimeOf(Get(a, "Out" + d.Day));
                    }
                    if (ab != null)
                        foreach (var f in Flags.All)
                        {
                            object v = Get(ab, f + d.Day);
                            if (v != null && !(v is DBNull) && Convert.ToInt32(v) != 0) d.FlagSet.Add(f);
                        }
                    if (ss != null && e.Shift == "S")
                        d.ShiftCode = (Convert.ToString(Get(ss, "Shift" + d.Day)) ?? "").Trim().ToUpperInvariant();
                }
                p.Employees.Add(e);
            }
            p.Employees = p.Employees.OrderBy(e => e.Include ? 0 : 1).ThenBy(e => e.Nama, StringComparer.OrdinalIgnoreCase).ToList();
            foreach (var e in p.Employees) { MarkHolidays(e, false); Validate(e); }
            return p;
        }

        static object Get(Dictionary<string, object> row, string col)
        {
            object v;
            return row.TryGetValue(col, out v) ? v : null;
        }

        static TimeSpan? TimeOf(object v)
        {
            if (!(v is DateTime)) return null;
            var t = ((DateTime)v).TimeOfDay;
            return new TimeSpan(t.Hours, t.Minutes, 0);
        }

        static void ApplyPdf(Employee e, PdfEmployee pe)
        {
            foreach (var r in pe.Rows)
            {
                var day = e.Days.FirstOrDefault(d => d.Date == r.Date);
                if (day == null) continue;
                day.PdfFound = true;
                day.PdfNote = r.Note;
                day.PdfOffday = r.Offday;
                day.PdfNotActive = r.NotActive;
                day.PdfForgotOut = r.ForgotOut;
                if (r.Offday)
                {
                    day.Stat = "L";
                    day.In = r.In; day.Out = r.Out; // biasanya kosong; kalau ada berarti masuk di hari libur
                }
                else
                {
                    day.Stat = "K";
                    day.In = r.In; day.Out = r.Out;
                }
                day.ShiftCode = GuessShift(day);
            }
        }

        /// <summary>
        /// Tebak shift satpam dari jam absen:
        /// masuk pagi + pulang sore/malam = P, masuk pagi + pulang pagi esoknya = PP, masuk sore/malam = M.
        /// </summary>
        public static string GuessShift(DayRecord d)
        {
            if (d.Stat == "L") return "OFF";
            if (!d.In.HasValue) return "";
            var h = d.In.Value.TotalHours;
            if (h >= 4 && h < 12)
            {
                if (d.Out.HasValue && Duration(d.In.Value, d.Out.Value) < 6) return "PP"; // pulang pagi keesokan harinya
                return "P";
            }
            if (h >= 15 || h < 2) return "M";
            return "";
        }

        /// <summary>Lama kerja satpam; untuk PP jam keluar dianggap keesokan harinya (+24 jam).</summary>
        public static double SatpamHours(string code, TimeSpan i, TimeSpan o)
        {
            double h = Duration(i, o);
            if (code == "PP" && h < 6) h += 24;
            return h;
        }

        /// <summary>Selisih dua jam secara melingkar (23:00 vs 01:00 = 2 jam).</summary>
        static double ClockDiff(TimeSpan a, TimeSpan b)
        {
            double x = Math.Abs((a - b).TotalHours) % 24;
            return Math.Min(x, 24 - x);
        }

        public static void Validate(Employee e)
        {
            e.EmployeeIssues.Clear();
            foreach (var d in e.Days) d.Issues.Clear();
            if (!e.Include) return;

            if (!e.InTemplate) e.EmployeeIssues.Add("Karyawan baru: periksa NIK, Shift dan Max Lembur");
            if (e.Nik.NormalizeNik().Length == 0) e.EmployeeIssues.Add("NIK kosong");
            if (e.MaxLbr <= 0) e.EmployeeIssues.Add("Max Lembur belum diisi");
            if (!e.InPdf && !e.FromSavedMdb) e.EmployeeIssues.Add("Tidak ada di PDF: semua hari diisi manual");
            if (e.InPdf && e.PdfNik.NormalizeNik().Length > 0 && e.PdfNik.NormalizeNik() != e.NikKey)
                e.EmployeeIssues.Add("NIK di PDF " + e.PdfNik.FormatNik() + " beda dengan master " + e.Nik + " (dicocokkan lewat nama)");

            foreach (var d in e.Days) ValidateDay(e, d);
        }

        public static void ValidateDay(Employee e, DayRecord d)
        {
            d.Issues.Clear();
            if (!e.Include) return;
            int flags = d.FlagSet.Count;
            bool hasTime = d.In.HasValue || d.Out.HasValue;

            if (flags > 1) d.Issues.Add("Lebih dari satu centang");
            if (d.Stat == "K")
            {
                if (flags == 0)
                {
                    if (!hasTime)
                        d.Issues.Add(d.PdfNotActive ? "Belum aktif di aplikasi absensi" : "Hari kerja kosong");
                    else if (!d.In.HasValue) d.Issues.Add("Jam masuk kosong");
                    else if (!d.Out.HasValue) d.Issues.Add("Jam keluar kosong");
                    else if (e.Shift == "S" && ShiftRules.ExpectedHours(d.ShiftCode) > 0)
                    {
                        double expected = ShiftRules.ExpectedHours(d.ShiftCode);
                        double hours = SatpamHours(d.ShiftCode, d.In.Value, d.Out.Value);
                        var start = ShiftRules.Standard()[d.ShiftCode][0];
                        if (ClockDiff(d.In.Value, start) > 3)
                            d.Issues.Add("Jam masuk " + Dates.Fmt(d.In) + " tidak cocok dengan shift " + d.ShiftCode + " (" + ShiftRules.Describe(d.ShiftCode) + ")");
                        else if (Math.Abs(hours - expected) > 4)
                            d.Issues.Add("Durasi " + hours.ToString("0.#") + " jam, shift " + d.ShiftCode + " seharusnya " + expected + " jam");
                    }
                    else if (e.Shift != "S")
                    {
                        double hours = Duration(d.In.Value, d.Out.Value);
                        if (hours < 4 || hours > 16)
                            d.Issues.Add("Durasi kerja tidak wajar (" + hours.ToString("0.#") + " jam)");
                    }
                }
                else if (hasTime && !d.HasFlag("BM"))
                {
                    d.Issues.Add("Ada centang " + string.Join("/", d.FlagSet) + " tapi jam terisi");
                }
                if (d.PdfNote.IndexOf("PENDING", StringComparison.OrdinalIgnoreCase) >= 0)
                    d.Issues.Add("Pengajuan di aplikasi absensi masih Pending");
                if (e.Shift == "S" && d.ShiftCode.Length == 0 && flags == 0)
                    d.Issues.Add("Shift satpam (P/M/PP) belum diisi");
            }
            else if (hasTime)
            {
                d.Issues.Add("Hari libur tapi ada jam absen");
            }
        }

        /// <summary>Durasi kerja dalam jam; jam keluar lebih kecil dianggap lewat tengah malam.</summary>
        public static double Duration(TimeSpan i, TimeSpan o)
        {
            var diff = o - i;
            if (diff < TimeSpan.Zero) diff += TimeSpan.FromHours(24);
            return diff.TotalHours;
        }
    }
}
