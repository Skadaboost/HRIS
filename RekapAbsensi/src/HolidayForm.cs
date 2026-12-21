using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace RekapAbsensi
{
    /// <summary>Dialog edit master hari libur nasional. Tanggal diketik dd/MM/yyyy.</summary>
    public class HolidayForm : Form
    {
        DataGridView grid;
        public Dictionary<DateTime, string> Result;

        static readonly string[] DateFormats = { "dd/MM/yyyy", "d/M/yyyy", "yyyy-MM-dd", "dd-MM-yyyy" };

        public HolidayForm(Dictionary<DateTime, string> current, int focusYear)
        {
            Text = "Master Hari Libur Nasional";
            Font = new Font("Segoe UI", 9f);
            Width = 520; Height = 580;
            StartPosition = FormStartPosition.CenterParent;
            MinimumSize = new Size(380, 360);

            var info = new Label
            {
                Dock = DockStyle.Top, Height = 46, Padding = new Padding(10, 8, 10, 0),
                Text = "Isi tanggal libur nasional (format dd/mm/tahun) dan keterangannya.\n"
                     + "Pada tanggal ini, karyawan tanpa absen dihitung LIBUR, bukan mangkir."
            };

            grid = new DataGridView
            {
                Dock = DockStyle.Fill, AllowUserToAddRows = true, RowHeadersVisible = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None, BackgroundColor = SystemColors.Window
            };
            var cDate = new DataGridViewTextBoxColumn { HeaderText = "Tanggal", Width = 110, Name = "tgl" };
            var cName = new DataGridViewTextBoxColumn { HeaderText = "Keterangan", Name = "nama", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill };
            grid.Columns.Add(cDate);
            grid.Columns.Add(cName);
            grid.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Delete && !grid.CurrentCell.IsInEditMode)
                {
                    foreach (var r in grid.SelectedCells.Cast<DataGridViewCell>().Select(c => c.OwningRow).Distinct().ToList())
                        if (!r.IsNewRow) grid.Rows.Remove(r);
                    e.Handled = true;
                }
            };

            foreach (var kv in current.OrderBy(k => k.Key))
                grid.Rows.Add(kv.Key.ToString("dd/MM/yyyy"), kv.Value);

            // --- Isi otomatis libur nasional ---
            var lblAuto = new Label
            {
                Dock = DockStyle.Top, Height = 38, ForeColor = Color.FromArgb(180, 60, 0),
                Padding = new Padding(10, 2, 10, 0), Text = ""
            };
            var auto = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 36, Padding = new Padding(10, 5, 0, 0), WrapContents = false };
            auto.Controls.Add(new Label { Text = "Isi otomatis tahun:", AutoSize = true, Margin = new Padding(0, 6, 4, 0) });
            var numYear = new NumericUpDown
            {
                Minimum = 2020, Maximum = 2100, Width = 70,
                Value = Math.Min(2100, Math.Max(2020, focusYear > 0 ? focusYear : DateTime.Today.Year))
            };
            auto.Controls.Add(numYear);
            var btnFill = new Button { Text = "Isi Libur Nasional", Width = 150, Height = 26, Margin = new Padding(10, 1, 0, 0) };
            auto.Controls.Add(btnFill);

            // Enter di kotak tahun = isi libur, bukan Simpan/tutup dialog.
            numYear.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    btnFill.PerformClick();
                }
            };

            btnFill.Click += (s, e) =>
            {
                int year = (int)numYear.Value;
                var existing = new HashSet<string>();
                foreach (DataGridViewRow r in grid.Rows)
                {
                    if (r.IsNewRow) continue;
                    DateTime dd;
                    if (DateTime.TryParseExact(Convert.ToString(r.Cells["tgl"].Value).Trim(), DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out dd))
                        existing.Add(dd.ToString("yyyy-MM-dd"));
                }
                var preset = HolidayPresets.For(year);
                int added = 0;
                foreach (var h in preset.Items)
                {
                    DateTime dd;
                    if (!DateTime.TryParseExact(h.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out dd)) continue;
                    if (existing.Contains(h.Date)) continue;
                    grid.Rows.Add(dd.ToString("dd/MM/yyyy"), h.Name);
                    existing.Add(h.Date);
                    added++;
                }
                lblAuto.Text = "Ditambahkan " + added + " tanggal untuk " + year + " (yang sudah ada dilewati). "
                    + "PERIKSA tanggal hari besar keagamaan dengan SKB resmi sebelum Simpan."
                    + (preset.Complete ? "" : "\nHari besar keagamaan (Islam/Imlek/Nyepi/Waisak) belum tersedia untuk tahun ini — tambahkan manual.");
            };

            var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 46, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8) };
            var btnOk = new Button { Text = "Simpan", Width = 100, Height = 30, DialogResult = DialogResult.OK };
            var btnCancel = new Button { Text = "Batal", Width = 90, Height = 30, DialogResult = DialogResult.Cancel };
            var lblHint = new Label { Text = "Hapus baris: pilih lalu tekan Delete", AutoSize = true, ForeColor = Color.DimGray, Margin = new Padding(12, 8, 0, 0) };
            bottom.Controls.Add(btnOk);
            bottom.Controls.Add(btnCancel);
            bottom.Controls.Add(lblHint);

            btnOk.Click += (s, e) =>
            {
                var map = new Dictionary<DateTime, string>();
                foreach (DataGridViewRow r in grid.Rows)
                {
                    if (r.IsNewRow) continue;
                    string ds = Convert.ToString(r.Cells["tgl"].Value).Trim();
                    string nm = Convert.ToString(r.Cells["nama"].Value).Trim();
                    if (ds.Length == 0 && nm.Length == 0) continue;
                    DateTime d;
                    if (!DateTime.TryParseExact(ds, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out d))
                    {
                        MessageBox.Show(this, "Tanggal tidak valid: \"" + ds + "\". Pakai format dd/mm/tahun, contoh 25/12/2026.",
                            "Master Hari Libur", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        DialogResult = DialogResult.None;
                        return;
                    }
                    map[d.Date] = nm;
                }
                try { HolidayStore.Save(map); Result = map; }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "Gagal menyimpan: " + ex.Message, "Master Hari Libur", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    DialogResult = DialogResult.None;
                }
            };

            Controls.Add(grid);
            Controls.Add(bottom);
            Controls.Add(lblAuto);
            Controls.Add(auto);
            Controls.Add(info);
            AcceptButton = btnOk;
            CancelButton = btnCancel;
        }
    }
}
