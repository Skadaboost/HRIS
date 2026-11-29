using System;
using System.Windows.Forms;

namespace RekapAbsensi
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.ThreadException += (s, e) => ShowError(e.Exception);
            AppDomain.CurrentDomain.UnhandledException += (s, e) => ShowError(e.ExceptionObject as Exception);
            // Opsional: RekapAbsensi.exe --template file.mdb --password xxx --pdf a.pdf [--pdf b.pdf]
            var form = new MainForm();
            string[] args = Environment.GetCommandLineArgs();
            string pwd = null;
            var tpls = new System.Collections.Generic.List<string>();
            var pdfs = new System.Collections.Generic.List<string>();
            for (int i = 1; i + 1 < args.Length; i++)
            {
                if (args[i] == "--template") tpls.Add(args[++i]);
                else if (args[i] == "--password") pwd = args[++i];
                else if (args[i] == "--pdf") pdfs.Add(args[++i]);
            }
            if (tpls.Count > 0) form.Shown += (s, e) => form.AutoLoad(tpls, pwd, pdfs);
            Application.Run(form);
        }

        static void ShowError(Exception ex)
        {
            MessageBox.Show(ex == null ? "Terjadi kesalahan." : ex.Message, "Rekap Absensi", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
