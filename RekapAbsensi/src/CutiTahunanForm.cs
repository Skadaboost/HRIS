using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace RekapAbsensi
{
    /// <summary>Jendela rekap tahunan: cuti/mangkir/sakit/izin per bulan + total + sisa jatah per karyawan.</summary>
    public class CutiTahunanForm : Form
    {
        readonly CutiRekapResult res;
        DataGridView grid;
        ComboBox cboMetric;
        string lastFolder;

        static readonly string[] BulanShort =
            { "Jan", "Feb", "Mar", "Apr", "Mei", "Jun", "Jul", "Agu", "Sep", "Okt", "Nov", "Des" };

        // (kunci metrik, label tampil)
        static readonly string[][] Metrics =
        {
            new[] { "C",  "Cuti (C)" },
            new[] { "M",  "Mangkir (M)" },
            new[] { "SK", "Sakit (SK+STK)" },
            new[] { "I",  "Izin (I)" },
            new[] { "CK", "Cuti Khusus (CK)" },
        };

        string MetricKey { get { return Metrics[Math.Max(0, cboMetric.SelectedIndex)][0]; } }
        string MetricLabel { get { return Metrics[Math.Max(0, cboMetric.SelectedIndex)][1]; } }

        public CutiTahunanForm(CutiRekapResult result)
        {
            res = result;
            Text = "Rekap Tahunan " + res.Year;
            Font = new Font("Segoe UI", 9f);
            Width = 1100; Height = 560;
            StartPosition = FormStartPosition.CenterParent;
            MinimumSize = new Size(820, 400);

            var info = new Label
            {
                Dock = DockStyle.Top, Height = 40, Padding = new Padding(10, 8, 10, 0),
                Text = "Jatah cuti " + res.Jatah + " hari/tahun.  Sisa = jatah − Cuti (C) terpakai.  "
                     + "Kolom Total C/CK/Sakit/Izin/Mangkir selalu setahun penuh; angka bulanan mengikuti pilihan di atas.  "
                     + "Bulan berlatar abu belum ada datanya."
            };

            var toolbar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 34, Padding = new Padding(10, 4, 0, 0), WrapContents = false };
            toolbar.Controls.Add(new Label { Text = "Tampilkan per bulan:", AutoSize = true, Margin = new Padding(0, 6, 4, 0) });
            cboMetric = new ComboBox { Width = 170, DropDownStyle = ComboBoxStyle.DropDownList };
            foreach (var m in Metrics) cboMetric.Items.Add(m[1]);
            cboMetric.SelectedIndex = 0;
            cboMetric.SelectedIndexChanged += (s, e) => FillMonthCells();
            toolbar.Controls.Add(cboMetric);

            grid = new DataGridView
            {
                Dock = DockStyle.Fill, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
                ReadOnly = true, RowHeadersVisible = false, BackgroundColor = SystemColors.Window,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None
            };
            grid.Columns.Add(Col("no", "No", 36, true));
            grid.Columns.Add(Col("nama", "Nama", 190, false));
            grid.Columns.Add(Col("nik", "NIK", 78, true));
            for (int m = 1; m <= 12; m++)
            {
                var c = Col("b" + m, BulanShort[m - 1], 40, true);
                if (!res.MonthPresent[m]) c.DefaultCellStyle.BackColor = Color.FromArgb(245, 245, 245);
                grid.Columns.Add(c);
            }
            grid.Columns.Add(Col("tot", "Total C", 58, true));
            grid.Columns.Add(Col("sisa", "Sisa", 48, true));
            grid.Columns.Add(Col("ck", "CK", 42, true));
            grid.Columns.Add(Col("sk", "Sakit", 48, true));
            grid.Columns.Add(Col("iz", "Izin", 42, true));
            grid.Columns.Add(Col("mk", "Mangkir", 60, true));
            foreach (DataGridViewColumn c in grid.Columns) c.SortMode = DataGridViewColumnSortMode.NotSortable;

            int no = 1;
            foreach (var r in res.Rows)
            {
                int sisa = res.Jatah - r.TotalC;
                var vals = new List<object> { no++, r.Nama, r.Nik };
                for (int m = 1; m <= 12; m++) vals.Add("");           // diisi oleh FillMonthCells
                vals.Add(r.TotalC);
                vals.Add(sisa);
                vals.Add(r.TotalCK > 0 ? (object)r.TotalCK : "");
                vals.Add(r.TotalSakit > 0 ? (object)r.TotalSakit : "");
                vals.Add(r.TotalIzin > 0 ? (object)r.TotalIzin : "");
                vals.Add(r.TotalMangkir > 0 ? (object)r.TotalMangkir : "");
                int i = grid.Rows.Add(vals.ToArray());
                if (sisa < 0) grid.Rows[i].Cells["sisa"].Style.ForeColor = Color.FromArgb(200, 30, 30);
                if (r.TotalMangkir > 0) grid.Rows[i].Cells["mk"].Style.ForeColor = Color.FromArgb(200, 30, 30);
            }
            FillMonthCells();

            var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 46, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8) };
            var btnClose = new Button { Text = "Tutup", Width = 90, Height = 30, DialogResult = DialogResult.Cancel };
            var btnPdf = new Button { Text = "🖨 Cetak PDF", Width = 120, Height = 30 };
            btnPdf.Click += (s, e) => CetakPdf();
            var btnCsv = new Button { Text = "Ekspor Excel (CSV)", Width = 150, Height = 30 };
            btnCsv.Click += (s, e) => EksporCsv();
            bottom.Controls.Add(btnClose);
            bottom.Controls.Add(btnPdf);
            bottom.Controls.Add(btnCsv);

            Controls.Add(grid);
            Controls.Add(bottom);

            if (res.Warnings.Count > 0)
            {
                var w = new Label
                {
                    Dock = DockStyle.Bottom, AutoSize = false, Height = 18 + 14 * Math.Min(4, res.Warnings.Count),
                    ForeColor = Color.FromArgb(200, 30, 30), Padding = new Padding(10, 2, 10, 2),
                    Text = "Catatan:  " + string.Join("   •   ", res.Warnings.Take(4))
                };
                Controls.Add(w);
            }

            Controls.Add(toolbar);
            Controls.Add(info);
            CancelButton = btnClose;
        }

        void FillMonthCells()
        {
            string key = MetricKey;
            for (int i = 0; i < res.Rows.Count && i < grid.Rows.Count; i++)
            {
                int[] mv = res.Rows[i].ByMetric(key);
                for (int m = 1; m <= 12; m++)
                    grid.Rows[i].Cells["b" + m].Value = mv[m] > 0 ? (object)mv[m] : "";
            }
        }

        static DataGridViewTextBoxColumn Col(string name, string header, int width, bool center)
        {
            var c = new DataGridViewTextBoxColumn { Name = name, HeaderText = header, Width = width };
            if (center) c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            return c;
        }

        void CetakPdf()
        {
            try
            {
                string html = HtmlReport.CutiYearly(res, MetricKey, MetricLabel);
                string folder = ReportExport.SaveAndOpenHtml(this, html, "Rekap_Tahunan_" + res.Year, lastFolder);
                if (folder != null) lastFolder = folder;
            }
            catch (Exception ex) { MessageBox.Show(this, "Gagal membuat PDF:\n" + ex.Message, "Rekap Tahunan", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        void EksporCsv()
        {
            try
            {
                string key = MetricKey;
                var sb = new StringBuilder();
                var head = new List<string> { "No", "Nama", "NIK" };
                head.AddRange(BulanShort);
                head.Add("Total C"); head.Add("Sisa"); head.Add("CK");
                head.Add("Sakit"); head.Add("Izin"); head.Add("Mangkir");
                sb.AppendLine(string.Join(",", head.Select(Csv)));
                int no = 1;
                foreach (var r in res.Rows)
                {
                    int sisa = res.Jatah - r.TotalC;
                    int[] mv = r.ByMetric(key);
                    var row = new List<string> { (no++).ToString(), r.Nama, r.Nik };
                    for (int m = 1; m <= 12; m++) row.Add(mv[m] > 0 ? mv[m].ToString() : "");
                    row.Add(r.TotalC.ToString());
                    row.Add(sisa.ToString());
                    row.Add(r.TotalCK > 0 ? r.TotalCK.ToString() : "");
                    row.Add(r.TotalSakit > 0 ? r.TotalSakit.ToString() : "");
                    row.Add(r.TotalIzin > 0 ? r.TotalIzin.ToString() : "");
                    row.Add(r.TotalMangkir > 0 ? r.TotalMangkir.ToString() : "");
                    sb.AppendLine(string.Join(",", row.Select(Csv)));
                }
                string folder = ReportExport.SaveCsv(this, sb.ToString(), "Rekap_Tahunan_" + res.Year, lastFolder);
                if (folder != null) lastFolder = folder;
            }
            catch (Exception ex) { MessageBox.Show(this, "Gagal ekspor CSV:\n" + ex.Message, "Rekap Tahunan", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        static string Csv(string s)
        {
            s = s ?? "";
            if (s.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0) return "\"" + s.Replace("\"", "\"\"") + "\"";
            return s;
        }
    }
}
