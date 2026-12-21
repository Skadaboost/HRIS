using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace RekapAbsensi
{
    public class PdfRow
    {
        public DateTime Date;
        public TimeSpan? In;
        public TimeSpan? Out;
        public string Note = "";
        public bool Offday;
        public bool NotActive;
        public bool ForgotOut;
        public bool HasData;
    }

    public class PdfEmployee
    {
        public string Nama = "";
        public string Nik = "";
        public List<PdfRow> Rows = new List<PdfRow>();
    }

    public class PdfResult
    {
        public int Year;
        public int Month;
        public List<PdfEmployee> Employees = new List<PdfEmployee>();
        public List<string> Warnings = new List<string>();
    }

    /// <summary>
    /// Membaca PDF "rekap presensi" dari aplikasi absensi (dibuat dengan dompdf).
    /// Satu karyawan per halaman; halaman tanpa "NIK :" dianggap lanjutan karyawan sebelumnya.
    /// Tidak butuh library luar: stream FlateDecode dibuka dengan DeflateStream bawaan .NET.
    /// </summary>
    public static class PdfAbsensiReader
    {
        class TextItem
        {
            public double X, Y;
            public string Text;
            public override string ToString() { return X.ToString("0") + "," + Y.ToString("0") + " " + Text; }
        }

        static readonly Regex DateRx = new Regex(@"^(\d{2})-(\d{2})-(\d{4})$");
        static readonly Regex TimeRx = new Regex(@"^(\d{1,2}):(\d{2})(?::(\d{2}))?$");
        static readonly Regex PeriodRx = new Regex(@"PERIODE\s*:\s*([A-Z]+)\s*/\s*(\d{4})", RegexOptions.IgnoreCase);
        static readonly string[] HariNames = { "SENIN", "SELASA", "RABU", "KAMIS", "JUM'AT", "JUMAT", "SABTU", "MINGGU" };
        static readonly string[] FooterPrefixes = { "PENERIMA TUGAS", "DOKUMEN DIGITAL", "DIBUAT SISTEM" };

        public static PdfResult Read(string path)
        {
            byte[] bytes = File.ReadAllBytes(path);
            var pages = ExtractPages(bytes);
            if (pages.Count == 0)
                throw new InvalidDataException("Tidak ada teks yang bisa dibaca di PDF ini. Apakah PDF hasil scan?");

            var result = new PdfResult();
            PdfEmployee current = null;
            double colKeluarX = 191, colKetX = 462; // batas kolom default, diperbarui dari header tabel

            foreach (var items in pages)
            {
                // Periode
                foreach (var it in items)
                {
                    var m = PeriodRx.Match(it.Text);
                    if (m.Success && result.Year == 0)
                    {
                        int idx = Array.IndexOf(Dates.BulanIndo, m.Groups[1].Value.ToUpperInvariant());
                        if (idx >= 0) { result.Month = idx + 1; result.Year = int.Parse(m.Groups[2].Value); }
                    }
                }

                // Identitas karyawan
                var nikItem = items.FirstOrDefault(i => i.Text.StartsWith("NIK", StringComparison.OrdinalIgnoreCase) && i.Text.Contains(":"));
                if (nikItem != null)
                {
                    current = new PdfEmployee();
                    current.Nik = nikItem.Text.Substring(nikItem.Text.IndexOf(':') + 1).Trim();
                    var nameItem = items.Where(i => i.Y > nikItem.Y && i.Y - nikItem.Y < 25 && Math.Abs(i.X - nikItem.X) < 5)
                                        .OrderBy(i => i.Y).FirstOrDefault();
                    current.Nama = nameItem != null ? nameItem.Text.Trim() : "(tanpa nama)";
                    result.Employees.Add(current);
                }
                if (current == null) continue;

                // Header tabel -> batas kolom
                double headerY = double.MaxValue;
                var hMasuk = items.FirstOrDefault(i => i.Text == "ABSEN MASUK");
                var hKeluar = items.FirstOrDefault(i => i.Text == "ABSEN KELUAR");
                var hLokKeluar = items.FirstOrDefault(i => i.Text == "LOKASI KELUAR");
                var hKet = items.FirstOrDefault(i => i.Text == "KETERANGAN");
                if (hMasuk != null && hKeluar != null) { colKeluarX = (hMasuk.X + hKeluar.X) / 2 + 20; headerY = hMasuk.Y; }
                if (hLokKeluar != null && hKet != null) colKetX = (hLokKeluar.X + hKet.X) / 2;

                // Baris tanggal
                var dateItems = new List<KeyValuePair<TextItem, PdfRow>>();
                foreach (var it in items.Where(i => i.Y < headerY))
                {
                    var m = DateRx.Match(it.Text);
                    if (!m.Success) continue;
                    var row = new PdfRow();
                    row.Date = new DateTime(int.Parse(m.Groups[3].Value), int.Parse(m.Groups[2].Value), int.Parse(m.Groups[1].Value));
                    dateItems.Add(new KeyValuePair<TextItem, PdfRow>(it, row));
                }
                if (dateItems.Count == 0) continue;

                // Setiap potongan teks lain ditempelkan ke baris tanggal terdekat (secara vertikal)
                var cells = dateItems.ToDictionary(p => p.Value, p => new List<TextItem>());
                foreach (var it in items.Where(i => i.Y < headerY))
                {
                    if (DateRx.IsMatch(it.Text)) continue;
                    string up = it.Text.ToUpperInvariant();
                    if (FooterPrefixes.Any(f => up.StartsWith(f))) continue;
                    // Cari baris tanggal terdekat secara vertikal (satu lintasan, tanpa mengurutkan).
                    int best = 0;
                    double bestDist = double.MaxValue;
                    for (int k = 0; k < dateItems.Count; k++)
                    {
                        double dist = Math.Abs(dateItems[k].Key.Y - it.Y);
                        if (dist < bestDist) { bestDist = dist; best = k; }
                    }
                    if (bestDist > 12) continue;
                    cells[dateItems[best].Value].Add(it);
                }

                foreach (var p in dateItems)
                {
                    var row = p.Value;
                    var parts = cells[row];
                    var notes = new List<string>();
                    foreach (var it in parts.OrderByDescending(i => Math.Round(i.Y)).ThenBy(i => i.X))
                    {
                        string t = it.Text.Trim().TrimEnd('|').Trim();
                        if (t.Length == 0) continue;
                        if (HariNames.Contains(t.ToUpperInvariant())) continue;
                        var tm = TimeRx.Match(t);
                        if (tm.Success)
                        {
                            var ts = new TimeSpan(int.Parse(tm.Groups[1].Value), int.Parse(tm.Groups[2].Value), 0);
                            if (it.X < colKeluarX) row.In = ts; else row.Out = ts;
                            continue;
                        }
                        if (it.X >= colKetX) notes.Add(t); // kolom lokasi diabaikan
                    }
                    row.Note = string.Join(" ", notes).Replace(" | ", " · ").Replace("|", "·").Trim();
                    string up = row.Note.ToUpperInvariant();
                    row.Offday = up.Contains("OFFDAY");
                    row.NotActive = up.Contains("BELUM AKTIF");
                    row.ForgotOut = up.Contains("LUPA ABSEN PULANG");
                    row.HasData = row.In.HasValue || row.Out.HasValue;
                    current.Rows.Add(row);
                }
            }

            foreach (var e in result.Employees)
            {
                var dups = e.Rows.GroupBy(r => r.Date).Where(g => g.Count() > 1).Select(g => g.Key.ToString("dd-MM"));
                if (dups.Any()) result.Warnings.Add(e.Nama + ": tanggal ganda di PDF (" + string.Join(", ", dups) + ")");
            }
            if (result.Year == 0 && result.Employees.Any(e => e.Rows.Count > 0))
            {
                var d = result.Employees.First(e => e.Rows.Count > 0).Rows[0].Date;
                result.Year = d.Year; result.Month = d.Month;
            }
            return result;
        }

        // ---------------------------------------------------------------- PDF level

        static List<List<TextItem>> ExtractPages(byte[] b)
        {
            var pages = new List<List<TextItem>>();
            string s = Encoding.GetEncoding(28591).GetString(b);
            int pos = 0;
            while (true)
            {
                int st = s.IndexOf("stream", pos, StringComparison.Ordinal);
                if (st < 0) break;
                if (st >= 3 && s.Substring(st - 3, 3) == "end") { pos = st + 6; continue; }
                int dataStart = st + 6;
                if (dataStart < s.Length && s[dataStart] == '\r') dataStart++;
                if (dataStart < s.Length && s[dataStart] == '\n') dataStart++;
                int end = s.IndexOf("endstream", dataStart, StringComparison.Ordinal);
                if (end < 0) break;
                pos = end + 9;

                int dictStart = s.LastIndexOf("obj", st, StringComparison.Ordinal);
                string dict = dictStart >= 0 ? s.Substring(dictStart, st - dictStart) : "";
                byte[] raw = new byte[end - dataStart];
                Array.Copy(b, dataStart, raw, 0, raw.Length);

                string content;
                if (dict.Contains("/FlateDecode"))
                {
                    content = Inflate(raw);
                    if (content == null) continue;
                }
                else if (dict.Contains("/Filter")) continue;
                else content = Encoding.GetEncoding(28591).GetString(raw);

                if (!content.Contains("BT") || !content.Contains(" Td")) continue;
                var items = ParseContent(content);
                if (items.Count > 0) pages.Add(items);
            }
            return pages;
        }

        static string Inflate(byte[] raw)
        {
            if (raw.Length < 3) return null;
            try
            {
                using (var ms = new MemoryStream(raw, 2, raw.Length - 2)) // lewati header zlib 2 byte
                using (var ds = new DeflateStream(ms, CompressionMode.Decompress))
                using (var outMs = new MemoryStream())
                {
                    ds.CopyTo(outMs);
                    return Encoding.GetEncoding(28591).GetString(outMs.ToArray());
                }
            }
            catch (InvalidDataException) { return null; }
        }

        static readonly Regex BtRx = new Regex(@"BT\s+(-?[\d.]+)\s+(-?[\d.]+)\s+Td(.*?)ET", RegexOptions.Singleline | RegexOptions.Compiled);
        static readonly Regex WsRx = new Regex(@"\s+", RegexOptions.Compiled);

        static List<TextItem> ParseContent(string c)
        {
            var list = new List<TextItem>();
            foreach (Match m in BtRx.Matches(c))
            {
                string body = m.Groups[3].Value;
                var sb = new StringBuilder();
                int i = 0;
                while (i < body.Length)
                {
                    if (body[i] == '(') sb.Append(ReadLiteral(body, ref i));
                    else i++;
                }
                string text = sb.ToString().Trim();
                if (text.Length == 0) continue;
                list.Add(new TextItem
                {
                    X = double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture),
                    Y = double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture),
                    Text = WsRx.Replace(text, " ")
                });
            }
            return list;
        }

        /// <summary>Baca string literal PDF mulai dari '(' termasuk escape dan kurung bersarang.</summary>
        static string ReadLiteral(string s, ref int i)
        {
            var bytes = new List<byte>();
            int depth = 0;
            i++; // lewati '('
            while (i < s.Length)
            {
                char ch = s[i];
                if (ch == '\\' && i + 1 < s.Length)
                {
                    char n = s[i + 1];
                    if (n >= '0' && n <= '7')
                    {
                        int j = i + 1, val = 0, k = 0;
                        while (k < 3 && j < s.Length && s[j] >= '0' && s[j] <= '7') { val = val * 8 + (s[j] - '0'); j++; k++; }
                        bytes.Add((byte)val); i = j; continue;
                    }
                    switch (n)
                    {
                        case 'n': bytes.Add(10); break;
                        case 'r': bytes.Add(13); break;
                        case 't': bytes.Add(9); break;
                        case '\r': case '\n': break;
                        default: bytes.Add((byte)n); break;
                    }
                    i += 2; continue;
                }
                if (ch == '(') depth++;
                if (ch == ')') { if (depth == 0) { i++; break; } depth--; }
                bytes.Add((byte)ch);
                i++;
            }
            // dompdf menulis teks 2 byte per huruf (byte pertama 0) -> ambil byte keduanya saja
            var sb = new StringBuilder();
            bool twoByte = bytes.Count >= 2 && bytes.Count % 2 == 0 && bytes.Where((x, idx) => idx % 2 == 0).All(x => x == 0);
            if (twoByte) for (int k = 1; k < bytes.Count; k += 2) sb.Append((char)bytes[k]);
            else foreach (var x in bytes) if (x != 0) sb.Append((char)x);
            return sb.ToString();
        }
    }
}
