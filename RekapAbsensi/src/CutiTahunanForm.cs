using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace RekapAbsensi
{
    /// <summary>Jendela rekap cuti tahunan: tabel cuti per bulan + total + sisa jatah per karyawan.</summary>
    public class CutiTahunanForm : Form
    {
        readonly CutiRekapResult res;
        DataGridView grid;
        string lastFolder;

        static readonly string[] BulanShort =
            { "Jan", "Feb", "Mar", "Apr", "Mei", "Jun", "Jul", "Agu", "Sep", "Okt", "Nov", "Des" };

        public CutiTahunanForm(CutiRekapResult result)
        {
            res = result;
            Text = "Rekap Cuti Tahunan " + res.Year;
            Font = new Font("Segoe UI", 9f);
            Width = 1000; Height = 560;
            StartPosition = FormStartPosition.CenterParent;
            MinimumSize = new Size(720, 400);

            var info = new Label
            {
                Dock = DockStyle.Top, Height = 40, Padding = new Padding(10, 8, 10, 0),
                Text = "Jatah cuti " + res.Jatah + " hari/tahun.  Sisa = jatah − Cuti (C) terpakai.  "
                     + "Kolom CK = Cuti Khusus (tidak mengurangi jatah).  Bulan berlatar abu belum ada datanya."
            };

            grid = new DataGridView
            {
                Dock = DockStyle.Fill, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
                ReadOnly = true, RowHeadersVisible = false, BackgroundColor = SystemColors.Window,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None
            };
            grid.Columns.Add(Col("no", "No", 36, true));
            grid.Columns.Add(Col("nama", "Nama", 200, false));
            grid.Columns.Add(Col("nik", "NIK", 80, true));
            for (int m = 1; m <= 12; m++)
            {
                var c = Col("b" + m, BulanShort[m - 1], 42, true);
                if (!res.MonthPresent[m]) c.DefaultCellStyle.BackColor = Color.FromArgb(245, 245, 245);
                grid.Columns.Add(c);
            }
            grid.Columns.Add(Col("tot", "Total C", 60, true));
            grid.Columns.Add(Col("sisa", "Sisa", 55, true));
            grid.Columns.Add(Col("ck", "CK", 45, true));
            foreach (DataGridViewColumn c in grid.Columns) c.SortMode = DataGridViewColumnSortMode.NotSortable;

            int no = 1;
            foreach (var r in res.Rows)
            {
                int sisa = res.Jatah - r.TotalC;
                var vals = new List<object> { no++, r.Nama, r.Nik };
                for (int m = 1; m <= 12; m++) vals.Add(r.C[m] > 0 ? (object)r.C[m] : "");
                vals.Add(r.TotalC);
                vals.Add(sisa);
                vals.Add(r.TotalCK > 0 ? (object)r.TotalCK : "");
                int i = grid.Rows.Add(vals.ToArray());
                if (sisa < 0) grid.Rows[i].Cells["sisa"].Style.ForeColor = Color.FromArgb(200, 30, 30);
            }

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

            Controls.Add(info);
            CancelButton = btnClose;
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
                string html = HtmlReport.CutiYearly(res);
                string folder = ReportExport.SaveAndOpenHtml(this, html, "Rekap_Cuti_" + res.Year, lastFolder);
                if (folder != null) lastFolder = folder;
            }
            catch (Exception ex) { MessageBox.Show(this, "Gagal membuat PDF:\n" + ex.Message, "Rekap Cuti", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        void EksporCsv()
        {
            try
            {
                var sb = new StringBuilder();
                var head = new List<string> { "No", "Nama", "NIK" };
                head.AddRange(BulanShort);
                head.Add("Total C"); head.Add("Sisa"); head.Add("CK");
                sb.AppendLine(string.Join(",", head.Select(Csv)));
                int no = 1;
                foreach (var r in res.Rows)
                {
                    int sisa = res.Jatah - r.TotalC;
                    var row = new List<string> { (no++).ToString(), r.Nama, r.Nik };
                    for (int m = 1; m <= 12; m++) row.Add(r.C[m] > 0 ? r.C[m].ToString() : "");
                    row.Add(r.TotalC.ToString());
                    row.Add(sisa.ToString());
                    row.Add(r.TotalCK > 0 ? r.TotalCK.ToString() : "");
                    sb.AppendLine(string.Join(",", row.Select(Csv)));
                }
                string folder = ReportExport.SaveCsv(this, sb.ToString(), "Rekap_Cuti_" + res.Year, lastFolder);
                if (folder != null) lastFolder = folder;
            }
            catch (Exception ex) { MessageBox.Show(this, "Gagal ekspor CSV:\n" + ex.Message, "Rekap Cuti", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        static string Csv(string s)
        {
            s = s ?? "";
            if (s.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0) return "\"" + s.Replace("\"", "\"\"") + "\"";
            return s;
        }
    }
}
