using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace RekapAbsensi
{
    /// <summary>
    /// Pengaturan di %APPDATA%\RekapAbsensi\settings.ini.
    /// Password MDB disimpan terenkripsi DPAPI: hanya bisa dibuka oleh user Windows yang sama di komputer yang sama.
    /// </summary>
    public class AppSettings
    {
        public string TemplatePath = "";
        public string LastFolder = "";
        public string Password = "";
        public bool RememberPassword;

        static string FilePath
        {
            get
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RekapAbsensi");
                Directory.CreateDirectory(dir);
                return Path.Combine(dir, "settings.ini");
            }
        }

        public static AppSettings Load()
        {
            var s = new AppSettings();
            try
            {
                if (!File.Exists(FilePath)) return s;
                var kv = new Dictionary<string, string>();
                foreach (var line in File.ReadAllLines(FilePath, Encoding.UTF8))
                {
                    int i = line.IndexOf('=');
                    if (i > 0) kv[line.Substring(0, i)] = line.Substring(i + 1);
                }
                string v;
                if (kv.TryGetValue("TemplatePath", out v)) s.TemplatePath = v;
                if (kv.TryGetValue("LastFolder", out v)) s.LastFolder = v;
                if (kv.TryGetValue("Password", out v) && v.Length > 0)
                {
                    s.Password = Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(v), null, DataProtectionScope.CurrentUser));
                    s.RememberPassword = true;
                }
            }
            catch (Exception) { /* pengaturan rusak: mulai dari kosong */ }
            return s;
        }

        public void Save()
        {
            var sb = new StringBuilder();
            sb.AppendLine("TemplatePath=" + TemplatePath);
            sb.AppendLine("LastFolder=" + LastFolder);
            string enc = RememberPassword && Password.Length > 0
                ? Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(Password), null, DataProtectionScope.CurrentUser))
                : "";
            sb.AppendLine("Password=" + enc);
            string path = FilePath, tmp = path + ".tmp";
            File.WriteAllText(tmp, sb.ToString(), Encoding.UTF8);
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
        }
    }
}
