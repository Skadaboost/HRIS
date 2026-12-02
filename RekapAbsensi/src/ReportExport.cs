using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace RekapAbsensi
{
    /// <summary>Simpan laporan HTML/CSV ke file dan buka, untuk dicetak ke PDF dari browser.</summary>
    public static class ReportExport
    {
        public static string SafeName(string s)
        {
            if (string.IsNullOrEmpty(s)) return "laporan";
            foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return s.Trim();
        }

        /// <summary>Simpan HTML lalu buka di browser. Kembalikan folder terpakai, atau null bila dibatalkan.</summary>
        public static string SaveAndOpenHtml(IWin32Window owner, string html, string suggestedName, string initialFolder)
        {
            using (var dlg = new SaveFileDialog { Filter = "Halaman HTML (*.html)|*.html", Title = "Simpan laporan (lalu cetak ke PDF dari browser)" })
            {
                dlg.FileName = SafeName(suggestedName) + ".html";
                if (!string.IsNullOrEmpty(initialFolder) && Directory.Exists(initialFolder)) dlg.InitialDirectory = initialFolder;
                if (dlg.ShowDialog(owner) != DialogResult.OK) return null;
                File.WriteAllText(dlg.FileName, html, new UTF8Encoding(false));
                try { Process.Start(dlg.FileName); }
                catch { MessageBox.Show(owner, "File tersimpan:\n" + dlg.FileName + "\n\nBuka file itu di browser, lalu Ctrl+P untuk simpan sebagai PDF.", "Cetak PDF", MessageBoxButtons.OK, MessageBoxIcon.Information); return Path.GetDirectoryName(dlg.FileName); }
                MessageBox.Show(owner,
                    "Laporan dibuka di browser.\n\nUntuk menyimpan sebagai PDF:\ntekan Ctrl+P, lalu pilih \"Simpan sebagai PDF\" / \"Microsoft Print to PDF\".",
                    "Cetak PDF", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return Path.GetDirectoryName(dlg.FileName);
            }
        }

        /// <summary>Simpan teks CSV (UTF-8 dengan BOM agar Excel membaca huruf dengan benar). Kembalikan folder, atau null.</summary>
        public static string SaveCsv(IWin32Window owner, string csv, string suggestedName, string initialFolder)
        {
            using (var dlg = new SaveFileDialog { Filter = "CSV untuk Excel (*.csv)|*.csv", Title = "Simpan sebagai CSV" })
            {
                dlg.FileName = SafeName(suggestedName) + ".csv";
                if (!string.IsNullOrEmpty(initialFolder) && Directory.Exists(initialFolder)) dlg.InitialDirectory = initialFolder;
                if (dlg.ShowDialog(owner) != DialogResult.OK) return null;
                File.WriteAllText(dlg.FileName, csv, new UTF8Encoding(true));
                return Path.GetDirectoryName(dlg.FileName);
            }
        }
    }
}
