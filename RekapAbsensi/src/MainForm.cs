using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace RekapAbsensi
{
    public class MainForm : Form
    {
        // ---- state
        readonly AppSettings settings = AppSettings.Load();
        readonly List<ProjectSession> sessions = new List<ProjectSession>();
        ProjectSession active;
        readonly List<string> templatePaths = new List<string>();
        readonly List<string> pdfPaths = new List<string>();
        readonly List<PdfResult> pdfs = new List<PdfResult>();
        Employee current;
        bool loading;
        bool dirty;

        // Pintasan ke proyek aktif, supaya metode lama tetap jalan.
        Project project { get { return active != null ? active.Project : null; } }
        TemplateData tpl { get { return active != null ? active.Tpl : null; } set { if (active != null) active.Tpl = value; } }
        string lastExportPath
        {
            get { return active != null ? active.LastExportPath : ""; }
            set { if (active != null) active.LastExportPath = value; }
        }

        // ---- warna
        static readonly Color IssueBack = Color.FromArgb(255, 244, 206);
        static readonly Color HolidayBack = Color.FromArgb(255, 235, 235);
        static readonly Color HolidayFore = Color.FromArgb(200, 30, 30);
        static readonly Color ExcludedFore = Color.Gray;

        // ---- kontrol
        TextBox txtTpl, txtPwd, txtPdf, txtNik, txtNama;
        CheckBox chkRemember, chkShowInactive, chkOnlyIssues;
        ComboBox cboMonth, cboShift;
        NumericUpDown numYear, numMaxLbr;
        ListView lvEmp;
        DataGridView grid;
        Label lblEmpIssues, lblSummary, lblProyek;
        ToolStripStatusLabel status;
        Button btnExport, btnExportAll, btnSaveProgress;
        Panel empPanel;
        ComboBox cboProject;
        string progressPath = "";   // file .rkp yang sedang dikerjakan

        const int ColNo = 0, ColHari = 1, ColTgl = 2, ColStat = 3, ColIn = 4, ColOut = 5, ColShift = 6, ColFlag0 = 7;
        int ColKet { get { return ColFlag0 + Flags.All.Length; } }
        int ColIssue { get { return ColKet + 1; } }

        public MainForm()
        {
            Text = "Rekap Absensi Karyawan";
            Font = new Font("Segoe UI", 9f);
            Width = 1180; Height = 780;
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(1000, 560);
            // Jangan melebihi layar (laptop kecil): kecilkan agar seluruh jendela kelihatan.
            try
            {
                var wa = Screen.PrimaryScreen.WorkingArea;
                if (Width > wa.Width) Width = wa.Width;
                if (Height > wa.Height) Height = wa.Height;
            }
            catch { }
            try { Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            ProjectBuilder.Holidays = HolidayStore.Load();
            BuildUi();
            if (settings.TemplatePath.Length > 0)
                SetTemplatePaths(settings.TemplatePath.Split('|').Where(p => p.Length > 0));
            txtPwd.Text = settings.Password;
            chkRemember.Checked = settings.RememberPassword;
            var prev = DateTime.Today.AddMonths(-1);
            cboMonth.SelectedIndex = prev.Month - 1;
            numYear.Value = prev.Year;
            UpdateSummary();
        }

        // =====================================================================  UI

        void BuildUi()
        {
            var top = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1, Padding = new Padding(8, 8, 8, 4) };

            var row1 = Flow(true);
            row1.Controls.Add(Lbl("Template MDB (rekap bulan lalu):", 205));
            txtTpl = new TextBox { Width = 430, ReadOnly = true };
            new ToolTip().SetToolTip(txtTpl, "Boleh pilih lebih dari satu MDB — satu per proyek. PDF campuran dipilah otomatis berdasarkan NIK.");
            row1.Controls.Add(txtTpl);
            row1.Controls.Add(Btn("Pilih...", 70, (s, e) => PickTemplate()));
            row1.Controls.Add(Lbl("Password MDB:", 95));
            txtPwd = new TextBox { Width = 112, UseSystemPasswordChar = true };
            row1.Controls.Add(txtPwd);
            var btnPeek = new Button { Text = "👁", Width = 28, Height = 24, Margin = new Padding(0, 3, 3, 3), TabStop = false };
            btnPeek.FlatStyle = FlatStyle.System;
            var tip = new ToolTip();
            tip.SetToolTip(btnPeek, "Tahan untuk melihat password");
            // Tampilkan password hanya selama tombol ditekan, lalu sembunyikan lagi.
            btnPeek.MouseDown += (s, e) => txtPwd.UseSystemPasswordChar = false;
            btnPeek.MouseUp += (s, e) => txtPwd.UseSystemPasswordChar = true;
            btnPeek.MouseLeave += (s, e) => txtPwd.UseSystemPasswordChar = true;
            row1.Controls.Add(btnPeek);
            chkRemember = new CheckBox { Text = "Ingat password", AutoSize = true, Margin = new Padding(6, 6, 3, 3) };
            row1.Controls.Add(chkRemember);
            row1.Controls.Add(Btn("Hari Libur Nasional...", 160, (s, e) => EditHolidays()));
            top.Controls.Add(row1);

            var row2 = Flow(true);
            row2.Controls.Add(Lbl("PDF absensi:", 205));
            txtPdf = new TextBox { Width = 430, ReadOnly = true };
            row2.Controls.Add(txtPdf);
            row2.Controls.Add(Btn("Pilih...", 70, (s, e) => PickPdf()));
            row2.Controls.Add(Lbl("Periode:", 95));
            cboMonth = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 100 };
            foreach (var b in Dates.BulanIndo) cboMonth.Items.Add(b.Substring(0, 1) + b.Substring(1).ToLowerInvariant());
            row2.Controls.Add(cboMonth);
            numYear = new NumericUpDown { Minimum = 2000, Maximum = 2100, Width = 65 };
            row2.Controls.Add(numYear);
            var btnProcess = Btn("Proses ▶", 90, (s, e) => Process());
            btnProcess.Font = new Font(Font, FontStyle.Bold);
            row2.Controls.Add(btnProcess);
            row2.Controls.Add(Btn("Buka hasil rekap (lanjutkan)...", 200, (s, e) => OpenSaved()));
            row2.Controls.Add(Btn("Rekap Tahunan...", 150, (s, e) => RekapCutiTahunan()));
            top.Controls.Add(row2);

            lblProyek = new Label { AutoSize = true, Margin = new Padding(3, 4, 3, 0), ForeColor = Color.DimGray };
            top.Controls.Add(lblProyek);

            // ---- kiri: pemilih proyek + daftar karyawan
            var split = new SplitContainer { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel1 };

            var projPanel = new Panel { Dock = DockStyle.Top, Height = 30 };
            projPanel.Controls.Add(new Label { Text = "Proyek:", Dock = DockStyle.Left, Width = 52, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(4, 0, 0, 0) });
            cboProject = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, Font = new Font(Font, FontStyle.Bold) };
            cboProject.SelectedIndexChanged += (s, e) => { if (!loading && cboProject.SelectedIndex >= 0 && cboProject.SelectedIndex < sessions.Count) SwitchProject(sessions[cboProject.SelectedIndex]); };
            projPanel.Controls.Add(cboProject);
            projPanel.Controls.SetChildIndex(cboProject, 0);

            var empBtns = new Panel { Dock = DockStyle.Bottom, Height = 34, Padding = new Padding(2) };
            var btnAddEmp = new Button { Text = "+ Tambah", Width = 85, Height = 28, Left = 2, Top = 3 };
            btnAddEmp.Click += (s, e) => AddEmployee();
            var btnDelEmp = new Button { Text = "Hapus", Width = 70, Height = 28, Left = 90, Top = 3 };
            btnDelEmp.Click += (s, e) => DeleteEmployee();
            var btnMoveEmp = new Button { Text = "Pindah proyek...", Width = 130, Height = 28, Left = 163, Top = 3 };
            btnMoveEmp.Click += (s, e) => MoveEmployee();
            empBtns.Controls.AddRange(new Control[] { btnAddEmp, btnDelEmp, btnMoveEmp });

            chkShowInactive = new CheckBox { Text = "Tampilkan karyawan yang tidak diekspor", Dock = DockStyle.Top, Height = 24, Padding = new Padding(4, 0, 0, 0) };
            chkShowInactive.CheckedChanged += (s, e) => FillEmployeeList();
            lvEmp = new ListView
            {
                Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, CheckBoxes = true,
                HideSelection = false, MultiSelect = true
            };
            EnableDoubleBuffer(lvEmp);
            lvEmp.Columns.Add("Nama", 175);
            lvEmp.Columns.Add("NIK", 80);
            lvEmp.Columns.Add("Shift", 40);
            lvEmp.Columns.Add("Masalah", 60, HorizontalAlignment.Right);
            lvEmp.SelectedIndexChanged += (s, e) => { if (lvEmp.SelectedItems.Count > 0) ShowEmployee((Employee)lvEmp.SelectedItems[0].Tag); };
            lvEmp.ItemChecked += LvEmp_ItemChecked;
            split.Panel1.Controls.Add(lvEmp);
            split.Panel1.Controls.Add(chkShowInactive);
            split.Panel1.Controls.Add(empBtns);
            split.Panel1.Controls.Add(projPanel);

            // ---- kanan: detail karyawan
            empPanel = new Panel { Dock = DockStyle.Top, Height = 64, Padding = new Padding(4) };
            var hdr = Flow();
            hdr.Dock = DockStyle.Top;
            hdr.Controls.Add(Lbl("NIK:", 30));
            txtNik = new TextBox { Width = 90 };
            txtNik.Leave += (s, e) => { if (current != null && txtNik.Text.Trim() != current.Nik) { current.Nik = txtNik.Text.Trim().FormatNik(); txtNik.Text = current.Nik; EmployeeChanged(); } };
            hdr.Controls.Add(txtNik);
            hdr.Controls.Add(Lbl("Nama:", 40));
            txtNama = new TextBox { Width = 220 };
            txtNama.Leave += (s, e) => { if (current != null && txtNama.Text.Trim() != current.Nama) { current.Nama = txtNama.Text.Trim().ToUpperInvariant(); txtNama.Text = current.Nama; EmployeeChanged(); } };
            hdr.Controls.Add(txtNama);
            hdr.Controls.Add(Lbl("Shift:", 38));
            cboShift = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 120 };
            cboShift.Items.AddRange(new object[] { "C - Karyawan", "S - Satpam" });
            cboShift.SelectedIndexChanged += (s, e) =>
            {
                if (loading || current == null) return;
                current.Shift = cboShift.SelectedIndex == 1 ? "S" : "C";
                current.MaxLbr = ShiftRules.DefaultMaxLbr(current.Shift); // Max Lembur ikut jenis; bisa diubah manual lagi
                if (current.Shift == "S")
                    foreach (var d in current.Days) if (d.ShiftCode.Length == 0) d.ShiftCode = ProjectBuilder.GuessShift(d);
                EmployeeChanged();
                ShowEmployee(current);
            };
            hdr.Controls.Add(cboShift);
            hdr.Controls.Add(Lbl("Max Lembur (jam):", 115));
            numMaxLbr = new NumericUpDown { Minimum = 0, Maximum = 999, Width = 60 };
            new ToolTip().SetToolTip(numMaxLbr, "Terisi otomatis dari Shift: C = 56 jam, S = 96 jam. Bisa diubah manual untuk pengecualian.");
            numMaxLbr.ValueChanged += (s, e) => { if (!loading && current != null) { current.MaxLbr = (int)numMaxLbr.Value; EmployeeChanged(); } };
            hdr.Controls.Add(numMaxLbr);
            lblEmpIssues = new Label { Dock = DockStyle.Bottom, Height = 22, ForeColor = HolidayFore, Padding = new Padding(4, 3, 0, 0) };
            empPanel.Controls.Add(hdr);
            empPanel.Controls.Add(lblEmpIssues);

            grid = BuildGrid();

            var bottom = new Panel { Dock = DockStyle.Bottom, Height = 46, Padding = new Padding(6) };
            var leftFlow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Location = new Point(6, 6) };
            chkOnlyIssues = new CheckBox { Text = "Hanya baris bermasalah", AutoSize = true, Margin = new Padding(3, 8, 10, 3) };
            chkOnlyIssues.CheckedChanged += (s, e) => ApplyRowFilter();
            var btnNext = new Button { Text = "Masalah berikutnya ▶", Width = 150, Height = 30, Margin = new Padding(3, 2, 14, 3) };
            btnNext.Click += (s, e) => GoToNextIssue();
            btnSaveProgress = new Button { Text = "💾 Simpan Progres", Width = 140, Height = 30, Margin = new Padding(3, 2, 3, 3) };
            btnSaveProgress.Click += (s, e) => SaveProgress(false);
            var tipSave = new ToolTip(); tipSave.SetToolTip(btnSaveProgress, "Simpan pekerjaan yang belum selesai ke file .rkp (Ctrl+S). Bukan file MDB final.");
            var btnOpenProgress = new Button { Text = "📂 Buka Progres", Width = 130, Height = 30, Margin = new Padding(3, 2, 3, 3) };
            btnOpenProgress.Click += (s, e) => OpenProgress();
            var btnPrint = new Button { Text = "🖨 Cetak PDF", Width = 115, Height = 30, Margin = new Padding(3, 2, 3, 3) };
            btnPrint.Click += (s, e) => CetakAbsensiPdf();
            new ToolTip().SetToolTip(btnPrint, "Cetak lembar absensi bulanan (1 halaman per karyawan) ke PDF lewat browser.");
            leftFlow.Controls.AddRange(new Control[] { chkOnlyIssues, btnNext, btnPrint, btnSaveProgress, btnOpenProgress });

            lblSummary = new Label { AutoSize = true, Anchor = AnchorStyles.Right | AnchorStyles.Top };
            btnExport = new Button { Text = "Ekspor Proyek Ini...", Width = 150, Height = 32, Anchor = AnchorStyles.Right | AnchorStyles.Top, Font = new Font(Font, FontStyle.Bold) };
            btnExport.Click += (s, e) => Export();
            btnExportAll = new Button { Text = "Ekspor Semua...", Width = 130, Height = 32, Anchor = AnchorStyles.Right | AnchorStyles.Top };
            btnExportAll.Click += (s, e) => ExportAll();
            bottom.Controls.AddRange(new Control[] { leftFlow, lblSummary, btnExportAll, btnExport });
            bottom.Resize += (s, e) => LayoutBottom(bottom);

            split.Panel2.Controls.Add(grid);
            split.Panel2.Controls.Add(empPanel);
            split.Panel2.Controls.Add(bottom);

            var ss = new StatusStrip();
            status = new ToolStripStatusLabel("Pilih template MDB dan PDF absensi, lalu klik Proses.");
            ss.Items.Add(status);

            Controls.Add(split);
            Controls.Add(top);
            Controls.Add(ss);
            Load += (s, e) => { split.SplitterDistance = 340; bottom.PerformLayout(); LayoutBottom(bottom); };
            FormClosing += MainForm_FormClosing;
            KeyPreview = true;
            KeyDown += (s, e) => { if (e.Control && e.KeyCode == Keys.S) { e.Handled = true; SaveProgress(false); } };
        }

        void LayoutBottom(Panel bottom)
        {
            btnExport.Location = new Point(bottom.Width - btnExport.Width - 10, 7);
            btnExportAll.Location = new Point(btnExport.Left - btnExportAll.Width - 6, 7);
            int leftOfButtons = btnExportAll.Visible ? btnExportAll.Left : btnExport.Left;
            lblSummary.Location = new Point(leftOfButtons - lblSummary.Width - 18, 14);
        }

        DataGridView BuildGrid()
        {
            var g = new DataGridView
            {
                Dock = DockStyle.Fill, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
                RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.CellSelect, BackgroundColor = SystemColors.Window,
                EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2, AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None
            };
            g.RowTemplate.Height = 22;
            EnableDoubleBuffer(g);
            g.Columns.Add(TextCol("No", 32, true));
            g.Columns.Add(TextCol("Hari", 62, true));
            g.Columns.Add(TextCol("Tanggal", 80, true));
            var stat = new DataGridViewComboBoxColumn { HeaderText = "K/L", Width = 45, FlatStyle = FlatStyle.Flat };
            stat.Items.AddRange("K", "L");
            g.Columns.Add(stat);
            g.Columns.Add(TextCol("Jam Masuk", 75, false));
            g.Columns.Add(TextCol("Jam Keluar", 75, false));
            var sh = new DataGridViewComboBoxColumn { HeaderText = "Shift", Width = 55, FlatStyle = FlatStyle.Flat,
                ToolTipText = "P = Pagi 07-16, M = Malam 19-04, PP = Lanjut 24 jam (manual), OFF = Libur" };
            sh.Items.AddRange(ShiftRules.Codes);
            g.Columns.Add(sh);
            foreach (var f in Flags.All)
            {
                var c = new DataGridViewCheckBoxColumn { HeaderText = f, Width = 34, ToolTipText = Flags.Describe(f) };
                g.Columns.Add(c);
            }
            g.Columns.Add(TextCol("Keterangan PDF", 180, true));
            var issue = TextCol("Perlu dicek", 230, true);
            issue.DefaultCellStyle.ForeColor = HolidayFore;
            issue.MinimumWidth = 230;
            issue.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            g.ShowCellToolTips = true;
            g.Columns.Add(issue);
            foreach (DataGridViewColumn c in g.Columns) c.SortMode = DataGridViewColumnSortMode.NotSortable;

            g.CurrentCellDirtyStateChanged += (s, e) =>
            {
                if (g.IsCurrentCellDirty && !(g.CurrentCell is DataGridViewTextBoxCell)) g.CommitEdit(DataGridViewDataErrorContexts.Commit);
            };
            g.CellValidating += Grid_CellValidating;
            g.CellValueChanged += Grid_CellValueChanged;
            g.DataError += (s, e) => { e.ThrowException = false; };
            g.KeyDown += Grid_KeyDown;

            var menu = new ContextMenuStrip();
            foreach (var f in Flags.All)
            {
                string flag = f;
                menu.Items.Add("Centang " + f + " (" + Flags.Describe(f) + ")", null, (s, e) => BulkApply(d => { d.FlagSet.Clear(); d.FlagSet.Add(flag); d.Stat = "K"; d.In = null; d.Out = null; }));
            }
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Hapus semua centang", null, (s, e) => BulkApply(d => d.FlagSet.Clear()));
            menu.Items.Add("Jadikan hari libur (L)", null, (s, e) => BulkApply(d => { d.Stat = "L"; d.FlagSet.Clear(); if (current.Shift == "S") d.ShiftCode = "OFF"; }));
            menu.Items.Add("Jadikan hari kerja (K)", null, (s, e) => BulkApply(d => { d.Stat = "K"; if (d.ShiftCode == "OFF") d.ShiftCode = ""; }));
            menu.Items.Add("Kosongkan jam masuk/keluar", null, (s, e) => BulkApply(d => { d.In = null; d.Out = null; }));
            var satpamSep = new ToolStripSeparator();
            menu.Items.Add(satpamSep);
            var satpamItems = new List<ToolStripItem> { satpamSep };
            foreach (var code in new[] { "P", "M", "PP" })
            {
                string c = code;
                satpamItems.Add(menu.Items.Add("Shift satpam " + c + " (" + ShiftRules.Describe(c) + ")", null,
                    (s, e) => BulkApply(d => { d.ShiftCode = c; d.Stat = "K"; })));
            }
            menu.Opening += (s, e) => { foreach (var it in satpamItems) it.Visible = current != null && current.Shift == "S"; };
            g.ContextMenuStrip = menu;
            return g;
        }

        // =====================================================================  aksi

        void PickTemplate()
        {
            using (var dlg = new OpenFileDialog { Filter = "Database Access (*.mdb)|*.mdb", Multiselect = true,
                Title = "Pilih MDB rekap bulan lalu (boleh beberapa — satu per proyek)" })
            {
                if (templatePaths.Count > 0 && File.Exists(templatePaths[0])) dlg.InitialDirectory = Path.GetDirectoryName(templatePaths[0]);
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                SetTemplatePaths(dlg.FileNames);
            }
        }

        void SetTemplatePaths(IEnumerable<string> paths)
        {
            templatePaths.Clear();
            templatePaths.AddRange(paths.Distinct(StringComparer.OrdinalIgnoreCase));
            txtTpl.Text = templatePaths.Count == 1
                ? templatePaths[0]
                : templatePaths.Count + " template: " + string.Join("; ", templatePaths.Select(Path.GetFileName));
        }

        public void AutoLoad(IList<string> templatePathsIn, string password, IList<string> pdfFiles)
        {
            SetTemplatePaths(templatePathsIn);
            if (password != null) txtPwd.Text = password;
            pdfs.Clear(); pdfPaths.Clear();
            foreach (var f in pdfFiles) { pdfs.Add(PdfAbsensiReader.Read(f)); pdfPaths.Add(f); }
            txtPdf.Text = string.Join("; ", pdfPaths.Select(Path.GetFileName));
            var withPeriod = pdfs.FirstOrDefault(r => r.Year > 0);
            if (withPeriod != null) { cboMonth.SelectedIndex = withPeriod.Month - 1; numYear.Value = withPeriod.Year; }
            if (pdfs.Count > 0) Process();
        }

        void PickPdf()
        {
            using (var dlg = new OpenFileDialog { Filter = "PDF (*.pdf)|*.pdf", Multiselect = true, Title = "Pilih PDF rekap presensi (boleh lebih dari satu)" })
            {
                if (Directory.Exists(settings.LastFolder)) dlg.InitialDirectory = settings.LastFolder;
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                var results = new List<PdfResult>();
                foreach (var f in dlg.FileNames)
                {
                    try { results.Add(PdfAbsensiReader.Read(f)); }
                    catch (Exception ex) { Error("Gagal membaca " + Path.GetFileName(f) + ":\n" + ex.Message); return; }
                }
                pdfPaths.Clear(); pdfPaths.AddRange(dlg.FileNames);
                pdfs.Clear(); pdfs.AddRange(results);
                txtPdf.Text = string.Join("; ", pdfPaths.Select(Path.GetFileName));
                settings.LastFolder = Path.GetDirectoryName(dlg.FileNames[0]);
                var withPeriod = pdfs.FirstOrDefault(r => r.Year > 0);
                if (withPeriod != null) { cboMonth.SelectedIndex = withPeriod.Month - 1; numYear.Value = withPeriod.Year; }
                status.Text = pdfs.Sum(r => r.Employees.Count) + " karyawan terbaca dari " + pdfs.Count + " PDF. Klik Proses.";
            }
        }

        /// <summary>Pastikan template satu sesi sudah dimuat (dipakai saat ekspor).</summary>
        bool EnsureTemplate(ProjectSession s)
        {
            if (s.Tpl != null) return true;
            if (!File.Exists(s.TemplatePath))
            {
                Error("Template MDB untuk proyek " + s.Project.KodeProyek + " tidak ditemukan:\n" + s.TemplatePath
                    + "\n\nPilih ulang file template-nya (tombol Pilih).");
                return false;
            }
            try { s.Tpl = MdbStore.LoadTemplate(s.TemplatePath, txtPwd.Text); return true; }
            catch (Exception ex) { Error("Gagal membuka template " + Path.GetFileName(s.TemplatePath) + ":\n" + ex.Message); return false; }
        }

        void Process()
        {
            if (!ConfirmDiscard()) return;
            if (templatePaths.Count == 0) { Error("Pilih dulu file MDB rekap bulan lalu sebagai template."); return; }
            if (pdfs.Count == 0) { Error("Pilih dulu file PDF absensi."); return; }

            var tpls = new List<TemplateData>();
            try
            {
                Cursor = Cursors.WaitCursor;
                foreach (var tp in templatePaths) tpls.Add(MdbStore.LoadTemplate(tp, txtPwd.Text));
            }
            catch (Exception ex) { Error("Gagal membuka template:\n" + ex.Message); return; }
            finally { Cursor = Cursors.Default; }

            var log = new List<string>();
            var projects = ProjectBuilder.BuildMulti(tpls, pdfs, (int)numYear.Value, cboMonth.SelectedIndex + 1, log);

            sessions.Clear();
            for (int i = 0; i < projects.Count; i++)
            {
                var pj = projects[i];
                // cocokkan template ke proyeknya (bucket "(Tanpa Proyek)" tak punya template)
                var tplMatch = tpls.FirstOrDefault(t => t.KodeProyek == pj.KodeProyek);
                sessions.Add(new ProjectSession
                {
                    Project = pj, Tpl = tplMatch,
                    TemplatePath = tplMatch != null ? tplMatch.Path : ""
                });
            }
            progressPath = "";
            dirty = true;
            SaveSettings();
            AfterSessionsLoaded(0);
            foreach (var w in pdfs.SelectMany(r => r.Warnings)) log.Add(w);
            if (log.Count > 0)
                MessageBox.Show(this, "Catatan pencocokan data:\n\n• " + string.Join("\n• ", log), "Hasil impor", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        void OpenSaved()
        {
            if (!ConfirmDiscard()) return;
            using (var dlg = new OpenFileDialog { Filter = "Database Access (*.mdb)|*.mdb", Multiselect = true, Title = "Buka MDB hasil rekap untuk dilanjutkan (boleh beberapa)" })
            {
                if (Directory.Exists(settings.LastFolder)) dlg.InitialDirectory = settings.LastFolder;
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    Cursor = Cursors.WaitCursor;
                    var list = new List<ProjectSession>();
                    foreach (var fn in dlg.FileNames)
                    {
                        var t = MdbStore.LoadTemplate(fn, txtPwd.Text);
                        var pj = ProjectBuilder.FromSavedMdb(t);
                        list.Add(new ProjectSession { Project = pj, Tpl = t, TemplatePath = fn, LastExportPath = fn });
                    }
                    sessions.Clear(); sessions.AddRange(list);
                    SetTemplatePaths(dlg.FileNames);
                    progressPath = "";
                    cboMonth.SelectedIndex = sessions[0].Project.Month - 1;
                    numYear.Value = sessions[0].Project.Year;
                    dirty = false;
                    SaveSettings();
                    AfterSessionsLoaded(0);
                }
                catch (Exception ex) { Error("Gagal membuka MDB:\n" + ex.Message); }
                finally { Cursor = Cursors.Default; }
            }
        }

        void AfterSessionsLoaded(int activeIndex)
        {
            loading = true;
            cboProject.Items.Clear();
            foreach (var s in sessions) cboProject.Items.Add(s.Label);
            loading = false;
            if (sessions.Count == 0) { active = null; return; }
            cboProject.SelectedIndex = Math.Max(0, Math.Min(activeIndex, sessions.Count - 1));
            SwitchProject(sessions[cboProject.SelectedIndex]);
            UpdateTitle();
            status.Text = sessions.Count > 1
                ? sessions.Count + " proyek terpisah dari PDF. Pilih proyek di dropdown, periksa baris kuning, lalu Ekspor Proyek Ini / Ekspor Semua."
                : "Periksa baris kuning. Klik kanan baris untuk centang massal. Simpan Progres (Ctrl+S) atau Ekspor.";
        }

        void SwitchProject(ProjectSession s)
        {
            active = s;
            current = null;
            RefreshProjectHeader();
            FillEmployeeList();
            if (lvEmp.Items.Count > 0) lvEmp.Items[0].Selected = true;
            else ShowEmployee(null);
            UpdateSummary();
        }

        void RefreshProjectHeader()
        {
            if (project == null) { lblProyek.Text = ""; return; }
            lblProyek.Text = "Proyek: " + project.KodeProyek + "  " + project.NmProyek + "     Periode: " + project.Periode
                + "     Template: " + (active.TemplatePath.Length > 0 ? Path.GetFileName(active.TemplatePath) : "-")
                + "     Shift satpam: P 07-16, M 19-04, PP 24 jam (manual)";
        }

        void RefreshProjectCombo()
        {
            loading = true;
            int sel = cboProject.SelectedIndex;
            for (int i = 0; i < sessions.Count && i < cboProject.Items.Count; i++)
            {
                string label = sessions[i].Label;
                if (!string.Equals(Convert.ToString(cboProject.Items[i]), label, StringComparison.Ordinal))
                    cboProject.Items[i] = label;   // hanya gambar ulang bila teksnya berubah
            }
            loading = false;
        }

        // =====================================================================  simpan / buka progres

        /// <summary>Simpan seluruh keadaan kerja ke file .rkp. forceDialog memaksa pilih nama baru (Simpan Sebagai).</summary>
        bool SaveProgress(bool forceDialog)
        {
            if (sessions.Count == 0) { Error("Belum ada data untuk disimpan. Klik Proses dulu."); return false; }
            grid.EndEdit();
            string path = progressPath;
            if (forceDialog || path.Length == 0)
            {
                using (var dlg = new SaveFileDialog { Filter = "Progres Rekap Absensi (*" + ProgressStore.Extension + ")|*" + ProgressStore.Extension, Title = "Simpan progres pekerjaan" })
                {
                    string baseName = sessions.Count > 1 ? "REKAP_" + sessions.Count + "proyek" : project.KodeProyek;
                    dlg.FileName = baseName + "_" + project.Periode + ProgressStore.Extension;
                    string folder = settings.LastFolder;
                    if (progressPath.Length > 0) folder = Path.GetDirectoryName(progressPath);
                    if (Directory.Exists(folder)) dlg.InitialDirectory = folder;
                    if (dlg.ShowDialog(this) != DialogResult.OK) return false;
                    path = dlg.FileName;
                }
            }
            try
            {
                ProgressStore.Save(sessions, pdfPaths, path);
                progressPath = path;
                dirty = false;
                settings.LastFolder = Path.GetDirectoryName(path);
                status.Text = "Progres tersimpan: " + path + "  (" + DateTime.Now.ToString("HH:mm") + ")";
                UpdateTitle();
                return true;
            }
            catch (Exception ex) { Error("Gagal menyimpan progres:\n" + ex.Message); return false; }
        }

        void OpenProgress()
        {
            if (!ConfirmDiscard()) return;
            using (var dlg = new OpenFileDialog { Filter = "Progres Rekap Absensi (*" + ProgressStore.Extension + ")|*" + ProgressStore.Extension, Title = "Buka progres pekerjaan" })
            {
                if (Directory.Exists(settings.LastFolder)) dlg.InitialDirectory = settings.LastFolder;
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    Cursor = Cursors.WaitCursor;
                    List<string> savedPdfs;
                    var list = ProgressStore.Load(dlg.FileName, out savedPdfs);
                    sessions.Clear(); sessions.AddRange(list);
                    progressPath = dlg.FileName;
                    SetTemplatePaths(sessions.Where(s => s.TemplatePath.Length > 0).Select(s => s.TemplatePath));
                    pdfPaths.Clear(); pdfs.Clear();
                    txtPdf.Text = savedPdfs != null && savedPdfs.Count > 0 ? string.Join("; ", savedPdfs.Select(Path.GetFileName)) : "(dari progres)";
                    cboMonth.SelectedIndex = sessions[0].Project.Month - 1;
                    numYear.Value = sessions[0].Project.Year;
                    dirty = false;
                    settings.LastFolder = Path.GetDirectoryName(dlg.FileName);
                    AfterSessionsLoaded(0);
                    int missing = sessions.Count(s => !s.IsBucket && (s.TemplatePath.Length == 0 || !File.Exists(s.TemplatePath)));
                    status.Text = "Progres dibuka: " + Path.GetFileName(dlg.FileName) + "  (" + sessions.Count + " proyek)"
                        + (missing > 0 ? "  — " + missing + " template MDB tidak ditemukan, pilih ulang sebelum Ekspor." : "");
                }
                catch (Exception ex) { Error("Gagal membuka progres:\n" + ex.Message); }
                finally { Cursor = Cursors.Default; }
            }
        }

        void EditHolidays()
        {
            using (var dlg = new HolidayForm(ProjectBuilder.Holidays, (int)numYear.Value))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK || dlg.Result == null) return;
                ProjectBuilder.Holidays = dlg.Result;
                if (sessions.Count > 0)
                {
                    // Terapkan ulang ke semua proyek. applyStat hanya untuk hari yang masih kosong.
                    foreach (var s in sessions)
                        foreach (var e in s.Project.Employees) { ProjectBuilder.MarkHolidays(e, true); ProjectBuilder.Validate(e); }
                    dirty = true;
                    if (current != null) ShowEmployee(current);
                    FillEmployeeList();
                    RefreshProjectCombo();
                    UpdateSummary();
                }
                int inMonth = project != null
                    ? ProjectBuilder.Holidays.Keys.Count(d => d.Year == project.Year && d.Month == project.Month)
                    : ProjectBuilder.Holidays.Count;
                status.Text = "Master hari libur disimpan (" + ProjectBuilder.Holidays.Count + " tanggal"
                    + (project != null ? ", " + inMonth + " di periode ini" : "") + ").";
            }
        }

        void UpdateTitle()
        {
            Text = "Rekap Absensi Karyawan" + (progressPath.Length > 0 ? " — " + Path.GetFileName(progressPath) : "");
        }

        bool CanExport(ProjectSession s, bool quiet)
        {
            if (s.IsBucket)
            {
                if (!quiet) Error("Proyek \"" + ProjectBuilder.NoProjectKode + "\" tidak punya template, jadi tidak bisa diekspor.\n"
                    + "Pindahkan karyawannya ke proyek yang benar (tombol \"Pindah proyek...\").");
                return false;
            }
            if (!s.Project.Employees.Any(e => e.Include))
            {
                if (!quiet) Error("Proyek " + s.Project.KodeProyek + " tidak punya karyawan yang dicentang.");
                return false;
            }
            return true;
        }

        void Export()
        {
            if (active == null) { Error("Belum ada data. Klik Proses dulu."); return; }
            grid.EndEdit();
            if (!CanExport(active, false)) return;
            if (!EnsureTemplate(active)) return;

            int issues = active.Project.Employees.Where(e => e.Include).Sum(e => e.IssueCount);
            if (issues > 0 && MessageBox.Show(this, "Proyek " + project.KodeProyek + " masih ada " + issues + " hal yang perlu dicek.\nTetap ekspor sekarang?",
                    "Ekspor", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;

            using (var dlg = new SaveFileDialog { Filter = "Database Access (*.mdb)|*.mdb", Title = "Simpan hasil rekap " + project.KodeProyek })
            {
                dlg.FileName = lastExportPath.Length > 0 ? Path.GetFileName(lastExportPath) : active.DefaultExportName;
                string folder = lastExportPath.Length > 0 ? Path.GetDirectoryName(lastExportPath) : settings.LastFolder;
                if (Directory.Exists(folder)) dlg.InitialDirectory = folder;
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    Cursor = Cursors.WaitCursor;
                    int n = MdbStore.Export(active.Tpl, project, txtPwd.Text, dlg.FileName);
                    lastExportPath = dlg.FileName;
                    status.Text = "Tersimpan: " + dlg.FileName;
                    MessageBox.Show(this, n + " karyawan proyek " + project.KodeProyek + " diekspor ke:\n" + dlg.FileName, "Ekspor selesai", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex) { Error("Ekspor gagal, file hasil tidak diubah:\n" + ex.Message); }
                finally { Cursor = Cursors.Default; }
            }
        }

        /// <summary>Ekspor semua proyek (yang layak) ke MDB masing-masing di satu folder.</summary>
        void ExportAll()
        {
            if (sessions.Count == 0) { Error("Belum ada data. Klik Proses dulu."); return; }
            grid.EndEdit();
            var ready = sessions.Where(s => CanExport(s, true)).ToList();
            var skipped = sessions.Where(s => !CanExport(s, true)).ToList();
            if (ready.Count == 0) { Error("Tidak ada proyek yang siap diekspor (cek template & karyawan tercentang)."); return; }

            int totalIssues = ready.Sum(s => s.Project.Employees.Where(e => e.Include).Sum(e => e.IssueCount));
            string msg = ready.Count + " proyek akan diekspor ke folder yang Anda pilih (satu MDB per proyek).";
            if (skipped.Count > 0) msg += "\n\nDilewati: " + string.Join(", ", skipped.Select(s => s.Project.KodeProyek)) + ".";
            if (totalIssues > 0) msg += "\n\nMasih ada total " + totalIssues + " hal yang perlu dicek.";
            msg += "\n\nLanjut?";
            if (MessageBox.Show(this, msg, "Ekspor Semua Proyek", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;

            string folder;
            using (var fb = new FolderBrowserDialog { Description = "Pilih folder untuk menyimpan MDB tiap proyek" })
            {
                if (Directory.Exists(settings.LastFolder)) fb.SelectedPath = settings.LastFolder;
                if (fb.ShowDialog(this) != DialogResult.OK) return;
                folder = fb.SelectedPath;
            }

            var done = new List<string>(); var failed = new List<string>();
            Cursor = Cursors.WaitCursor;
            foreach (var s in ready)
            {
                try
                {
                    if (!EnsureTemplate(s)) { failed.Add(s.Project.KodeProyek + " (template)"); continue; }
                    string outPath = Path.Combine(folder, s.DefaultExportName);
                    int n = MdbStore.Export(s.Tpl, s.Project, txtPwd.Text, outPath);
                    s.LastExportPath = outPath;
                    done.Add(Path.GetFileName(outPath) + " (" + n + ")");
                }
                catch (Exception ex) { failed.Add(s.Project.KodeProyek + ": " + ex.Message); }
            }
            Cursor = Cursors.Default;
            settings.LastFolder = folder;
            string rep = "Selesai. " + done.Count + " proyek tersimpan di:\n" + folder + "\n\n• " + string.Join("\n• ", done);
            if (failed.Count > 0) rep += "\n\nGagal:\n• " + string.Join("\n• ", failed);
            MessageBox.Show(this, rep, "Ekspor Semua Proyek", failed.Count > 0 ? MessageBoxButtons.OK : MessageBoxButtons.OK,
                failed.Count > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
            status.Text = done.Count + " proyek diekspor ke " + folder;
        }

        // =====================================================================  cetak & rekap tahunan

        /// <summary>Cetak lembar absensi bulanan (1 halaman per karyawan) ke PDF lewat browser.</summary>
        void CetakAbsensiPdf()
        {
            if (active == null || project == null) { Error("Belum ada data. Klik Proses atau buka hasil rekap dulu."); return; }
            grid.EndEdit();
            if (!project.Employees.Any(e => e.Include)) { Error("Tidak ada karyawan tercentang untuk dicetak."); return; }
            try
            {
                string html = HtmlReport.MonthlySheets(project);
                string name = "Absensi_" + project.KodeProyek + "_" + HtmlReport.PeriodeIndo(project.Year, project.Month);
                string folder = ReportExport.SaveAndOpenHtml(this, html, name, settings.LastFolder);
                if (folder != null) { settings.LastFolder = folder; status.Text = "Lembar absensi dibuat. Cetak ke PDF dari browser (Ctrl+P)."; }
            }
            catch (Exception ex) { Error("Gagal membuat lembar absensi:\n" + ex.Message); }
        }

        /// <summary>Gabungkan beberapa MDB bulanan menjadi rekap cuti satu tahun.</summary>
        void RekapCutiTahunan()
        {
            using (var dlg = new OpenFileDialog { Filter = "Database Access (*.mdb)|*.mdb", Multiselect = true, Title = "Pilih MDB sepanjang setahun (boleh beberapa proyek per bulan)" })
            {
                if (Directory.Exists(settings.LastFolder)) dlg.InitialDirectory = settings.LastFolder;
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                var tpls = new List<TemplateData>();
                try
                {
                    Cursor = Cursors.WaitCursor;
                    // Rekap tahunan hanya butuh Attendance (bulan, nama) + Absensi (C/CK/M/SK/STK/I):
                    // ShiftSatpam tidak dibaca agar 36 file terbuka jauh lebih cepat.
                    string[] needed = { "Attendance", "Absensi" };
                    string[] files = dlg.FileNames;
                    for (int n = 0; n < files.Length; n++)
                    {
                        status.Text = "Membaca MDB " + (n + 1) + "/" + files.Length + ": " + Path.GetFileName(files[n]) + " ...";
                        var strip = status.GetCurrentParent();
                        if (strip != null) strip.Refresh();
                        try { tpls.Add(MdbStore.LoadTemplate(files[n], txtPwd.Text, needed)); }
                        catch (Exception ex) { status.Text = ""; Error("Gagal membuka " + Path.GetFileName(files[n]) + ":\n" + ex.Message); return; }
                    }
                    status.Text = files.Length + " MDB terbaca.";
                }
                finally { Cursor = Cursors.Default; }
                settings.LastFolder = Path.GetDirectoryName(dlg.FileNames[0]);
                SaveSettings();
                var res = CutiRekap.Build(tpls, 12);
                if (res.Rows.Count == 0) { Error("Tidak ada data karyawan terbaca dari MDB yang dipilih."); return; }
                using (var f = new CutiTahunanForm(res)) f.ShowDialog(this);
            }
        }

        // =====================================================================  daftar karyawan

        void FillEmployeeList()
        {
            loading = true;
            var sel = current;
            lvEmp.BeginUpdate();
            lvEmp.Items.Clear();
            if (project == null) { lvEmp.EndUpdate(); loading = false; return; }
            foreach (var e in project.Employees)
            {
                if (!e.Include && !chkShowInactive.Checked) continue;
                var it = new ListViewItem(new[] { e.Nama, e.Nik, e.Shift, "" }) { Tag = e, Checked = e.Include };
                lvEmp.Items.Add(it);
                RefreshEmployeeItem(it);
            }
            lvEmp.EndUpdate();
            loading = false;
            if (sel != null)
                foreach (ListViewItem it in lvEmp.Items) if (it.Tag == sel) { it.Selected = true; it.EnsureVisible(); }
        }

        void RefreshEmployeeItem(ListViewItem it)
        {
            var e = (Employee)it.Tag;
            it.SubItems[0].Text = e.Nama;
            it.SubItems[1].Text = e.Nik;
            it.SubItems[2].Text = e.Shift;
            int n = e.IssueCount;
            it.SubItems[3].Text = e.Include ? (n == 0 ? "✓" : n.ToString()) : "-";
            it.ForeColor = !e.Include ? ExcludedFore : n > 0 ? HolidayFore : Color.DarkGreen;
            it.UseItemStyleForSubItems = true;
        }

        void RefreshCurrentListItem()
        {
            foreach (ListViewItem it in lvEmp.Items) if (it.Tag == current) RefreshEmployeeItem(it);
        }

        void LvEmp_ItemChecked(object sender, ItemCheckedEventArgs e)
        {
            if (loading) return;
            var emp = (Employee)e.Item.Tag;
            emp.Include = e.Item.Checked;
            ProjectBuilder.Validate(emp);
            dirty = true;
            RefreshEmployeeItem(e.Item);
            if (emp == current) ShowEmployee(emp);
            UpdateSummary();
        }

        void EmployeeChanged()
        {
            if (current == null) return;
            ProjectBuilder.Validate(current);
            dirty = true;
            RefreshCurrentListItem();
            lblEmpIssues.Text = string.Join("   •   ", current.EmployeeIssues);
            for (int i = 0; i < grid.Rows.Count; i++) RefreshRow(grid.Rows[i]);
            UpdateSummary();
        }

        // =====================================================================  edit daftar karyawan

        void AddEmployee()
        {
            if (active == null) { Error("Belum ada proyek. Klik Proses dulu."); return; }
            var e = new Employee
            {
                Nik = "", Nama = "(KARYAWAN BARU)", Shift = "C", MaxLbr = ShiftRules.DefaultMaxLbr("C"),
                KodeProyek = project.KodeProyek, NmProyek = project.NmProyek, Include = true
            };
            e.InitMonth(project.Year, project.Month);
            ProjectBuilder.MarkHolidays(e, true);
            ProjectBuilder.Validate(e);
            project.Employees.Insert(0, e);
            dirty = true;
            chkShowInactive.Checked = true;
            FillEmployeeList();
            foreach (ListViewItem it in lvEmp.Items) if (it.Tag == e) { it.Selected = true; it.EnsureVisible(); }
            UpdateSummary();
            txtNik.Focus(); txtNik.SelectAll();
            status.Text = "Karyawan baru ditambahkan ke proyek " + project.KodeProyek + ". Isi NIK dan Nama.";
        }

        List<Employee> SelectedEmployees()
        {
            return lvEmp.SelectedItems.Cast<ListViewItem>().Select(it => (Employee)it.Tag).ToList();
        }

        void DeleteEmployee()
        {
            var sel = SelectedEmployees();
            if (sel.Count == 0) { Error("Pilih dulu karyawan yang mau dihapus."); return; }
            if (MessageBox.Show(this, "Hapus " + sel.Count + " karyawan dari proyek " + project.KodeProyek + "?\n"
                + string.Join(", ", sel.Take(8).Select(e => e.Nama)) + (sel.Count > 8 ? ", ..." : "")
                + "\n\n(Hanya dari rekap ini; master di MDB tidak diubah.)",
                "Hapus karyawan", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            foreach (var e in sel) project.Employees.Remove(e);
            if (sel.Contains(current)) current = null;
            dirty = true;
            FillEmployeeList();
            if (lvEmp.Items.Count > 0) lvEmp.Items[0].Selected = true; else ShowEmployee(null);
            UpdateSummary();
        }

        void MoveEmployee()
        {
            var sel = SelectedEmployees();
            if (sel.Count == 0) { Error("Pilih dulu karyawan yang mau dipindah."); return; }
            var targets = sessions.Where(s => s != active && !s.IsBucket).ToList();
            if (targets.Count == 0) { Error("Tidak ada proyek tujuan lain. (Proyek \"" + ProjectBuilder.NoProjectKode + "\" bukan tujuan.)"); return; }

            var dest = PickProject("Pindahkan " + sel.Count + " karyawan ke proyek:", targets);
            if (dest == null) return;
            foreach (var e in sel)
            {
                project.Employees.Remove(e);
                e.KodeProyek = dest.Project.KodeProyek;
                e.NmProyek = dest.Project.NmProyek;
                // MaxLbr milik orang, bukan proyek: jangan di-reset saat pindah proyek.
                dest.Project.Employees.Add(e);
            }
            dest.Project.Employees.Sort((a, b) => a.Include == b.Include
                ? string.Compare(a.Nama, b.Nama, StringComparison.OrdinalIgnoreCase) : (a.Include ? -1 : 1));
            if (sel.Contains(current)) current = null;
            dirty = true;
            FillEmployeeList();
            RefreshProjectCombo();
            if (lvEmp.Items.Count > 0) lvEmp.Items[0].Selected = true; else ShowEmployee(null);
            UpdateSummary();
            status.Text = sel.Count + " karyawan dipindah ke " + dest.Project.KodeProyek + ".";
        }

        /// <summary>Dialog kecil memilih satu proyek tujuan.</summary>
        ProjectSession PickProject(string prompt, List<ProjectSession> options)
        {
            using (var f = new Form { Text = "Pindah Proyek", Width = 380, Height = 170, StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MinimizeBox = false, MaximizeBox = false })
            {
                f.Controls.Add(new Label { Text = prompt, Dock = DockStyle.Top, Height = 30, Padding = new Padding(10, 8, 0, 0) });
                var cbo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Left = 12, Top = 42, Width = 340 };
                foreach (var s in options) cbo.Items.Add(s.Project.KodeProyek + " · " + s.Project.NmProyek);
                cbo.SelectedIndex = 0;
                f.Controls.Add(cbo);
                var ok = new Button { Text = "Pindah", DialogResult = DialogResult.OK, Left = 176, Top = 90, Width = 85 };
                var cancel = new Button { Text = "Batal", DialogResult = DialogResult.Cancel, Left = 267, Top = 90, Width = 85 };
                f.Controls.Add(ok); f.Controls.Add(cancel);
                f.AcceptButton = ok; f.CancelButton = cancel;
                return f.ShowDialog(this) == DialogResult.OK ? options[cbo.SelectedIndex] : null;
            }
        }

        // =====================================================================  grid harian

        void ShowEmployee(Employee e)
        {
            grid.EndEdit();
            current = e;
            if (e == null)
            {
                loading = true;
                txtNik.Text = ""; txtNama.Text = ""; numMaxLbr.Value = 56;
                lblEmpIssues.Text = "";
                grid.Rows.Clear();
                grid.Enabled = false;
                loading = false;
                return;
            }
            grid.Enabled = true;
            loading = true;
            txtNik.Text = e.Nik;
            txtNama.Text = e.Nama;
            cboShift.SelectedIndex = e.Shift == "S" ? 1 : 0;
            numMaxLbr.Value = Math.Max(0, Math.Min(999, e.MaxLbr));
            lblEmpIssues.Text = string.Join("   •   ", e.EmployeeIssues);
            grid.Columns[ColShift].Visible = e.Shift == "S";
            grid.Enabled = e.Include;

            grid.SuspendLayout();
            grid.Rows.Clear();
            foreach (var d in e.Days)
            {
                int i = grid.Rows.Add();
                var r = grid.Rows[i];
                r.Tag = d;
                r.Cells[ColNo].Value = d.Day + ".";
                r.Cells[ColHari].Value = d.HariIndo;
                r.Cells[ColTgl].Value = d.Date.ToString("dd/MM/yyyy");
                RefreshRow(r);
            }
            grid.ResumeLayout();
            loading = false;
            ApplyRowFilter();
        }

        void RefreshRow(DataGridViewRow r)
        {
            var d = (DayRecord)r.Tag;
            bool was = loading;
            loading = true;
            r.Cells[ColStat].Value = d.Stat;
            r.Cells[ColIn].Value = Dates.Fmt(d.In);
            r.Cells[ColOut].Value = Dates.Fmt(d.Out);
            r.Cells[ColShift].Value = d.ShiftCode;
            for (int i = 0; i < Flags.All.Length; i++) r.Cells[ColFlag0 + i].Value = d.HasFlag(Flags.All[i]);
            string ket = d.IsHoliday ? ("Libur Nasional: " + (d.HolidayName.Length > 0 ? d.HolidayName : "-")
                          + (d.PdfNote.Length > 0 ? "  ·  " + d.PdfNote : "")) : d.PdfNote;
            r.Cells[ColKet].Value = ket;
            r.Cells[ColIssue].Value = string.Join("; ", d.Issues);
            r.Cells[ColIssue].ToolTipText = string.Join("\n", d.Issues);
            r.Cells[ColKet].ToolTipText = ket;
            loading = was;

            r.DefaultCellStyle.BackColor = d.Issues.Count > 0 ? IssueBack : (d.IsHoliday ? HolidayBack : Color.Empty);
            var fore = (d.Stat == "L" || d.IsHoliday) ? HolidayFore : SystemColors.ControlText;
            r.Cells[ColHari].Style.ForeColor = fore;
            r.Cells[ColTgl].Style.ForeColor = fore;
            r.Cells[ColStat].Style.ForeColor = fore;
            r.Cells[ColKet].Style.ForeColor = d.IsHoliday ? HolidayFore : SystemColors.ControlText;
        }

        void Grid_CellValidating(object sender, DataGridViewCellValidatingEventArgs e)
        {
            if (loading || (e.ColumnIndex != ColIn && e.ColumnIndex != ColOut)) return;
            TimeSpan? t;
            if (!Dates.TryParseTime(Convert.ToString(e.FormattedValue), out t))
            {
                grid.Rows[e.RowIndex].ErrorText = "Format jam salah. Contoh: 07:45 atau 0745";
                e.Cancel = true;
            }
            else grid.Rows[e.RowIndex].ErrorText = "";
        }

        void Grid_CellValueChanged(object sender, DataGridViewCellEventArgs e)
        {
            if (loading || e.RowIndex < 0 || current == null) return;
            var r = grid.Rows[e.RowIndex];
            var d = (DayRecord)r.Tag;
            object v = r.Cells[e.ColumnIndex].Value;
            TimeSpan? t;
            if (e.ColumnIndex == ColStat)
            {
                d.Stat = Convert.ToString(v) == "L" ? "L" : "K";
                if (current.Shift == "S") d.ShiftCode = d.Stat == "L" ? "OFF" : (d.ShiftCode == "OFF" ? ProjectBuilder.GuessShift(d) : d.ShiftCode);
            }
            else if (e.ColumnIndex == ColIn) { if (Dates.TryParseTime(Convert.ToString(v), out t)) d.In = t; }
            else if (e.ColumnIndex == ColOut) { if (Dates.TryParseTime(Convert.ToString(v), out t)) d.Out = t; }
            else if (e.ColumnIndex == ColShift)
            {
                d.ShiftCode = Convert.ToString(v) ?? "";
                if (d.ShiftCode == "OFF") d.Stat = "L"; else if (d.ShiftCode.Length > 0) d.Stat = "K";
            }
            else if (e.ColumnIndex >= ColFlag0 && e.ColumnIndex < ColKet)
            {
                d.SetFlag(Flags.All[e.ColumnIndex - ColFlag0], v is bool && (bool)v);
            }
            else return;
            AfterDayEdit(r);
        }

        void AfterDayEdit(DataGridViewRow r)
        {
            ProjectBuilder.ValidateDay(current, (DayRecord)r.Tag);
            dirty = true;
            BeginInvoke(new Action(() =>
            {
                RefreshRow(r);
                RefreshCurrentListItem();
                UpdateSummary();
            }));
        }

        void Grid_KeyDown(object sender, KeyEventArgs e)
        {
            // Delete pada kolom jam = kosongkan
            if (e.KeyCode == Keys.Delete && current != null && !grid.IsCurrentCellInEditMode)
            {
                foreach (DataGridViewCell c in grid.SelectedCells)
                {
                    var d = (DayRecord)grid.Rows[c.RowIndex].Tag;
                    if (c.ColumnIndex == ColIn) d.In = null;
                    else if (c.ColumnIndex == ColOut) d.Out = null;
                    else continue;
                    ProjectBuilder.ValidateDay(current, d);
                    RefreshRow(grid.Rows[c.RowIndex]);
                    dirty = true;
                }
                RefreshCurrentListItem();
                UpdateSummary();
                e.Handled = true;
            }
        }

        void BulkApply(Action<DayRecord> act)
        {
            if (current == null || !current.Include) return;
            grid.EndEdit();
            var rows = grid.SelectedCells.Cast<DataGridViewCell>().Select(c => c.RowIndex).Distinct().ToList();
            foreach (int i in rows)
            {
                var d = (DayRecord)grid.Rows[i].Tag;
                act(d);
                ProjectBuilder.ValidateDay(current, d);
                RefreshRow(grid.Rows[i]);
            }
            dirty = true;
            RefreshCurrentListItem();
            UpdateSummary();
        }

        void ApplyRowFilter()
        {
            grid.CurrentCell = null;
            foreach (DataGridViewRow r in grid.Rows)
                r.Visible = !chkOnlyIssues.Checked || ((DayRecord)r.Tag).Issues.Count > 0;
        }

        void GoToNextIssue()
        {
            if (project == null) return;
            var list = project.Employees.Where(e => e.Include).ToList();
            if (list.Count == 0) { status.Text = "Belum ada karyawan tercentang untuk diperiksa."; return; }
            int startEmp = Math.Max(0, list.IndexOf(current));
            int startDay = grid.CurrentCell != null ? grid.CurrentCell.RowIndex + 1 : 0;
            for (int k = 0; k <= list.Count; k++)
            {
                var e = list[(startEmp + k) % list.Count];
                int from = k == 0 ? startDay : 0;
                if (k > 0 && e.EmployeeIssues.Count > 0) { SelectEmployee(e); return; }
                for (int i = from; i < e.Days.Length; i++)
                {
                    if (e.Days[i].Issues.Count == 0) continue;
                    SelectEmployee(e);
                    if (grid.Rows[i].Visible)
                    {
                        grid.CurrentCell = grid.Rows[i].Cells[ColIn];
                        grid.FirstDisplayedScrollingRowIndex = Math.Max(0, i - 3);
                    }
                    return;
                }
            }
            status.Text = "Tidak ada masalah lagi. Siap diekspor.";
        }

        void SelectEmployee(Employee e)
        {
            if (current == e) return;
            foreach (ListViewItem it in lvEmp.Items)
                if (it.Tag == e) { it.Selected = true; it.EnsureVisible(); return; }
        }

        // =====================================================================  bantu

        void UpdateSummary()
        {
            if (active != null && cboProject.SelectedIndex >= 0 && cboProject.SelectedIndex < sessions.Count)
                RefreshProjectCombo();
            if (project == null) { lblSummary.Text = ""; btnExport.Enabled = false; btnExportAll.Enabled = false; LayoutBottom((Panel)btnExport.Parent); return; }
            var inc = project.Employees.Where(e => e.Include).ToList();
            int issues = inc.Sum(e => e.IssueCount);
            int ok = inc.Count(e => e.IssueCount == 0);
            string many = sessions.Count > 1 ? sessions.Count + " proyek  •  " : "";
            lblSummary.Text = many + inc.Count + " karyawan  •  " + ok + " lengkap  •  " + issues + " perlu dicek";
            lblSummary.ForeColor = issues > 0 ? HolidayFore : Color.DarkGreen;
            btnExport.Enabled = CanExport(active, true);
            btnExportAll.Enabled = sessions.Any(s => CanExport(s, true));
            btnExportAll.Visible = sessions.Count > 1;
            LayoutBottom((Panel)btnExport.Parent);
        }

        /// <summary>Tanya sebelum membuang perubahan. Menawarkan simpan progres. false = batalkan aksi.</summary>
        bool ConfirmDiscard()
        {
            if (project == null || !dirty) return true;
            var r = MessageBox.Show(this,
                "Ada perubahan yang belum disimpan.\n\nYa = simpan progres dulu, Tidak = buang perubahan, Batal = kembali.",
                "Simpan progres?", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (r == DialogResult.Cancel) return false;
            if (r == DialogResult.Yes) return SaveProgress(false); // batal/gagal simpan = jangan lanjut
            return true; // No = buang
        }

        void MainForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (!ConfirmDiscard()) { e.Cancel = true; return; }
            SaveSettings();
        }

        void SaveSettings()
        {
            settings.TemplatePath = string.Join("|", templatePaths);
            settings.RememberPassword = chkRemember.Checked;
            settings.Password = chkRemember.Checked ? txtPwd.Text : "";
            try { settings.Save(); } catch (Exception) { }
        }

        void Error(string msg) { MessageBox.Show(this, msg, "Rekap Absensi", MessageBoxButtons.OK, MessageBoxIcon.Warning); }

        /// <summary>Gambar kontrol lewat buffer agar tidak berkedip saat ganti karyawan / scroll.</summary>
        static void EnableDoubleBuffer(Control c)
        {
            try
            {
                var prop = typeof(Control).GetProperty("DoubleBuffered",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                if (prop != null) prop.SetValue(c, true, null);
            }
            catch { }
        }

        static FlowLayoutPanel Flow()
        {
            return Flow(false);
        }

        static FlowLayoutPanel Flow(bool wrap)
        {
            return new FlowLayoutPanel
            {
                AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = wrap, Margin = new Padding(0), Dock = DockStyle.Fill
            };
        }

        static Label Lbl(string text, int width)
        {
            return new Label { Text = text, Width = width, TextAlign = ContentAlignment.MiddleLeft, Height = 26 };
        }

        static Button Btn(string text, int width, EventHandler click)
        {
            var b = new Button { Text = text, Width = width, Height = 26 };
            b.Click += click;
            return b;
        }

        static DataGridViewTextBoxColumn TextCol(string header, int width, bool readOnly)
        {
            var c = new DataGridViewTextBoxColumn { HeaderText = header, Width = width, ReadOnly = readOnly };
            if (readOnly) c.DefaultCellStyle.BackColor = Color.FromArgb(248, 248, 248);
            return c;
        }
    }
}
