using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace RekapAbsensi
{
    /// <summary>
    /// Membuat laporan HTML ukuran A4 yang siap dicetak jadi PDF lewat browser
    /// (buka file -> Ctrl+P -> "Simpan sebagai PDF" / "Microsoft Print to PDF").
    /// Tidak butuh library PDF apa pun.
    /// </summary>
    public static class HtmlReport
    {
        static readonly string[] BulanShort =
            { "Jan", "Feb", "Mar", "Apr", "Mei", "Jun", "Jul", "Agu", "Sep", "Okt", "Nov", "Des" };

        static string Enc(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
        }

        /// <summary>Nama bulan Indonesia + tahun, contoh "Juli 2026".</summary>
        public static string PeriodeIndo(int year, int month)
        {
            string b = Dates.BulanIndo[month - 1];
            return b.Substring(0, 1) + b.Substring(1).ToLowerInvariant() + " " + year;
        }

        const string Style =
            "body{font-family:'Segoe UI',Arial,sans-serif;font-size:12px;color:#000;margin:0;}" +
            ".page{padding:14px 18px;page-break-after:always;}" +
            ".page:last-child{page-break-after:auto;}" +
            "h2{text-align:center;margin:0 0 4px;font-size:16px;}" +
            ".sub{text-align:center;margin:0 0 10px;color:#444;font-size:11px;}" +
            "table{border-collapse:collapse;width:100%;}" +
            ".hdr td{padding:1px 4px;font-size:12px;border:none;}" +
            ".hdr td.k{width:78px;font-weight:bold;}" +
            ".grid{margin-top:8px;}" +
            ".grid th,.grid td{border:1px solid #999;padding:2px 5px;font-size:11px;}" +
            ".grid th{background:#eaeaea;}" +
            ".grid td.c{text-align:center;}" +
            ".grid tr.lib{background:#fbe6e6;color:#a01010;}" +
            ".sum{margin-top:8px;width:auto;}" +
            ".sum td{border:1px solid #999;text-align:center;padding:3px 8px;font-size:11px;}" +
            ".ttd{margin-top:26px;}" +
            ".ttd td{text-align:center;width:50%;padding:2px;border:none;font-size:12px;}" +
            ".warn{color:#a01010;}" +
            "@media print{thead{display:table-header-group;}" +
            " .grid th,.grid tr.lib{-webkit-print-color-adjust:exact;print-color-adjust:exact;}}" +
            "@page{size:A4;margin:12mm;}";

        // ---------------------------------------------------------------- Lembar absensi bulanan per karyawan

        public static string MonthlySheets(Project p)
        {
            var emps = p.Employees.Where(e => e.Include).ToList();
            var sb = new StringBuilder();
            sb.Append("<!DOCTYPE html><html lang='id'><head><meta charset='utf-8'><title>Rekap Absensi ");
            sb.Append(Enc(p.KodeProyek)).Append(" ").Append(Enc(PeriodeIndo(p.Year, p.Month)));
            sb.Append("</title><style>").Append(Style).Append("</style></head><body>");
            if (emps.Count == 0) sb.Append("<p>Tidak ada karyawan tercentang.</p>");
            foreach (var e in emps) AppendEmployee(sb, p, e);
            sb.Append("</body></html>");
            return sb.ToString();
        }

        static void AppendEmployee(StringBuilder sb, Project p, Employee e)
        {
            bool satpam = e.Shift == "S";
            sb.Append("<div class='page'>");
            sb.Append("<h2>REKAP ABSENSI KARYAWAN</h2>");
            sb.Append("<div class='sub'>").Append(Enc(p.KodeProyek)).Append(" &middot; ").Append(Enc(p.NmProyek)).Append("</div>");

            sb.Append("<table class='hdr'>");
            sb.Append("<tr><td class='k'>Nama</td><td>: ").Append(Enc(e.Nama)).Append("</td>");
            sb.Append("<td class='k'>Periode</td><td>: ").Append(Enc(PeriodeIndo(p.Year, p.Month))).Append("</td></tr>");
            sb.Append("<tr><td class='k'>NIK</td><td>: ").Append(Enc(e.Nik)).Append("</td>");
            sb.Append("<td class='k'>Jenis</td><td>: ").Append(satpam ? "Satpam" : "Karyawan").Append("</td></tr>");
            sb.Append("<tr><td class='k'>Max Lembur</td><td>: ").Append(e.MaxLbr).Append(" jam</td>");
            sb.Append("<td class='k'>Jml Hari</td><td>: ").Append(p.DaysInMonth).Append("</td></tr>");
            sb.Append("</table>");

            sb.Append("<table class='grid'><thead><tr><th>No</th><th>Hari</th><th>Tanggal</th><th>Masuk</th><th>Keluar</th>");
            if (satpam) sb.Append("<th>Shift</th>");
            sb.Append("<th>K/L</th><th>Keterangan</th></tr></thead><tbody>");
            foreach (var d in e.Days)
            {
                bool libur = d.Stat == "L" || d.IsHoliday;
                sb.Append("<tr class='").Append(libur ? "lib" : "").Append("'>");
                sb.Append("<td class='c'>").Append(d.Day).Append("</td>");
                sb.Append("<td>").Append(Enc(d.HariIndo)).Append("</td>");
                sb.Append("<td class='c'>").Append(d.Date.ToString("dd/MM/yyyy")).Append("</td>");
                sb.Append("<td class='c'>").Append(Dates.Fmt(d.In)).Append("</td>");
                sb.Append("<td class='c'>").Append(Dates.Fmt(d.Out)).Append("</td>");
                if (satpam) sb.Append("<td class='c'>").Append(Enc(d.ShiftCode)).Append("</td>");
                sb.Append("<td class='c'>").Append(d.Stat).Append("</td>");
                sb.Append("<td>").Append(Enc(Ket(d))).Append("</td>");
                sb.Append("</tr>");
            }
            sb.Append("</tbody></table>");

            sb.Append("<table class='sum'><tr>");
            sb.Append(SumCell("Hadir", e.Days.Count(x => x.In.HasValue)));
            sb.Append(SumCell("Libur", e.Days.Count(x => x.Stat == "L")));
            sb.Append(SumCell("Cuti (C)", e.Days.Count(x => x.HasFlag("C"))));
            sb.Append(SumCell("Cuti Khusus", e.Days.Count(x => x.HasFlag("CK"))));
            sb.Append(SumCell("Izin", e.Days.Count(x => x.HasFlag("I"))));
            sb.Append(SumCell("Sakit", e.Days.Count(x => x.HasFlag("SK") || x.HasFlag("STK"))));
            sb.Append(SumCell("Mangkir", e.Days.Count(x => x.HasFlag("M"))));
            sb.Append("</tr></table>");

            sb.Append("<table class='ttd'><tr><td>Karyawan,<br><br><br>( ___________________ )</td>");
            sb.Append("<td>Mengetahui,<br><br><br>( ___________________ )</td></tr></table>");
            sb.Append("</div>");
        }

        static string SumCell(string label, int n)
        {
            return "<td><b>" + Enc(label) + "</b><br>" + n + "</td>";
        }

        static string Ket(DayRecord d)
        {
            var parts = new List<string>();
            if (d.IsHoliday) parts.Add("Libur Nasional" + (d.HolidayName.Length > 0 ? ": " + d.HolidayName : ""));
            foreach (var f in Flags.All) if (d.HasFlag(f)) parts.Add(Flags.Describe(f));
            if (d.PdfNote.Length > 0) parts.Add(d.PdfNote);
            return string.Join(" · ", parts);
        }

        // ---------------------------------------------------------------- Rekap cuti tahunan

        /// <param name="metric">Metrik yang ditampilkan per bulan: "C","CK","M","SK","I".</param>
        /// <param name="metricLabel">Label metrik untuk judul kolom bulanan, mis. "Cuti (C)".</param>
        public static string CutiYearly(CutiRekapResult res, string metric, string metricLabel)
        {
            var sb = new StringBuilder();
            sb.Append("<!DOCTYPE html><html lang='id'><head><meta charset='utf-8'><title>Rekap Tahunan ");
            sb.Append(res.Year).Append("</title><style>").Append(Style);
            sb.Append(".grid td.n{text-align:left;}").Append("</style></head><body><div class='page'>");
            sb.Append("<h2>REKAP TAHUNAN ").Append(res.Year).Append("</h2>");
            sb.Append("<div class='sub'>Angka per bulan: <b>").Append(Enc(metricLabel)).Append("</b>");
            sb.Append(" &middot; Jatah cuti ").Append(res.Jatah).Append(" hari/tahun, Sisa = Jatah &minus; Cuti (C) terpakai");
            sb.Append(" &middot; C=Cuti, CK=Cuti Khusus, S=Sakit, I=Izin, M=Mangkir</div>");

            sb.Append("<table class='grid'><thead><tr><th>No</th><th>Nama</th><th>NIK</th>");
            for (int m = 1; m <= 12; m++) sb.Append("<th>").Append(BulanShort[m - 1]).Append("</th>");
            sb.Append("<th>Total C</th><th>Sisa</th><th>CK</th><th>Sakit</th><th>Izin</th><th>Mangkir</th>");
            sb.Append("</tr></thead><tbody>");
            int no = 1;
            foreach (var r in res.Rows)
            {
                int sisa = res.Jatah - r.TotalC;
                int[] mv = r.ByMetric(metric);
                sb.Append("<tr>");
                sb.Append("<td class='c'>").Append(no++).Append("</td>");
                sb.Append("<td class='n'>").Append(Enc(r.Nama)).Append("</td>");
                sb.Append("<td class='c'>").Append(Enc(r.Nik)).Append("</td>");
                for (int m = 1; m <= 12; m++)
                    sb.Append("<td class='c'>").Append(mv[m] > 0 ? mv[m].ToString() : "").Append("</td>");
                sb.Append("<td class='c'><b>").Append(r.TotalC).Append("</b></td>");
                sb.Append("<td class='c'>").Append(sisa < 0 ? "<span class='warn'>" + sisa + "</span>" : sisa.ToString()).Append("</td>");
                sb.Append("<td class='c'>").Append(r.TotalCK > 0 ? r.TotalCK.ToString() : "").Append("</td>");
                sb.Append("<td class='c'>").Append(r.TotalSakit > 0 ? r.TotalSakit.ToString() : "").Append("</td>");
                sb.Append("<td class='c'>").Append(r.TotalIzin > 0 ? r.TotalIzin.ToString() : "").Append("</td>");
                sb.Append("<td class='c'>").Append(r.TotalMangkir > 0 ? "<span class='warn'>" + r.TotalMangkir + "</span>" : "").Append("</td>");
                sb.Append("</tr>");
            }
            sb.Append("</tbody></table>");
            if (res.Warnings.Count > 0)
            {
                sb.Append("<p class='warn' style='font-size:11px'>Catatan:<br>");
                sb.Append(string.Join("<br>", res.Warnings.Select(Enc)));
                sb.Append("</p>");
            }
            sb.Append("</div></body></html>");
            return sb.ToString();
        }
    }
}
