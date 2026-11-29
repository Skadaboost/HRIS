using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace RekapAbsensi
{
    public class Holiday
    {
        public string Date = "";   // "yyyy-MM-dd"
        public string Name = "";
    }

    class HolidayFileDto { public List<Holiday> Holidays = new List<Holiday>(); }

    /// <summary>
    /// Master hari libur nasional, disimpan di %APPDATA%\RekapAbsensi\libur-nasional.json.
    /// Dipakai lintas bulan/proyek; tanggal lengkap karena libur nasional berbeda tiap tahun.
    /// </summary>
    public static class HolidayStore
    {
        static string FilePath
        {
            get
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RekapAbsensi");
                Directory.CreateDirectory(dir);
                return Path.Combine(dir, "libur-nasional.json");
            }
        }

        static readonly JavaScriptSerializer Ser = new JavaScriptSerializer();

        /// <summary>Peta tanggal (jam 00:00) -> nama libur.</summary>
        public static Dictionary<DateTime, string> Load()
        {
            var map = new Dictionary<DateTime, string>();
            try
            {
                if (!File.Exists(FilePath)) return map;
                var dto = Ser.Deserialize<HolidayFileDto>(File.ReadAllText(FilePath, Encoding.UTF8));
                if (dto == null || dto.Holidays == null) return map;
                foreach (var h in dto.Holidays)
                {
                    DateTime d;
                    if (DateTime.TryParseExact(h.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d))
                        map[d.Date] = (h.Name ?? "").Trim();
                }
            }
            catch (Exception) { /* file rusak: anggap kosong */ }
            return map;
        }

        public static void Save(Dictionary<DateTime, string> map)
        {
            var dto = new HolidayFileDto
            {
                Holidays = map.OrderBy(k => k.Key)
                              .Select(k => new Holiday { Date = k.Key.ToString("yyyy-MM-dd"), Name = k.Value })
                              .ToList()
            };
            string path = FilePath, tmp = path + ".tmp";
            File.WriteAllText(tmp, Ser.Serialize(dto), new UTF8Encoding(false));
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
        }
    }
}
