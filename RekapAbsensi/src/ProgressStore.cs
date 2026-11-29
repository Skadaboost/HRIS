using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace RekapAbsensi
{
    // ---- bentuk data yang ditulis ke file .rkp (JSON). Semua jam disimpan sebagai teks "HH:mm".

    public class ProgressFile
    {
        public string App = "RekapAbsensi";
        public int Version = 2;
        public string SavedAt = "";
        public List<string> PdfPaths = new List<string>();
        public List<ProjectDto> Projects = new List<ProjectDto>();

        // ---- field lama (versi 1), hanya untuk membaca file progres lama
        public int Year;
        public int Month;
        public string KodeProyek = "";
        public string NmProyek = "";
        public string TemplatePath = "";
        public List<EmpDto> Employees;
    }

    public class ProjectDto
    {
        public int Year;
        public int Month;
        public string KodeProyek = "";
        public string NmProyek = "";
        public string TemplatePath = "";
        public List<EmpDto> Employees = new List<EmpDto>();
    }

    public class EmpDto
    {
        public string Nik = "";
        public string Nama = "";
        public string Shift = "C";
        public int MaxLbr = 56;
        public bool Include = true;
        public bool InTemplate;
        public bool InPdf;
        public bool FromSavedMdb;
        public string PdfNik = "";
        public List<DayDto> Days = new List<DayDto>();
    }

    public class DayDto
    {
        public int Day;
        public string Stat = "K";
        public string In;   // "HH:mm" atau null
        public string Out;
        public string ShiftCode = "";
        public List<string> Flags = new List<string>();
        public string PdfNote = "";
        public bool PdfFound;
        public bool PdfOffday;
        public bool PdfNotActive;
        public bool PdfForgotOut;
    }

    /// <summary>Simpan & buka progres kerja (seluruh keadaan di memori) ke file .rkp, terpisah dari MDB final.</summary>
    public static class ProgressStore
    {
        public const string Extension = ".rkp";
        static readonly JavaScriptSerializer Ser = new JavaScriptSerializer { MaxJsonLength = 64 * 1024 * 1024 };

        static EmpDto ToDto(Employee e)
        {
            var ed = new EmpDto
            {
                Nik = e.Nik, Nama = e.Nama, Shift = e.Shift, MaxLbr = e.MaxLbr,
                Include = e.Include, InTemplate = e.InTemplate, InPdf = e.InPdf,
                FromSavedMdb = e.FromSavedMdb, PdfNik = e.PdfNik
            };
            foreach (var d in e.Days)
                ed.Days.Add(new DayDto
                {
                    Day = d.Day, Stat = d.Stat, In = Dates.FmtOrNull(d.In), Out = Dates.FmtOrNull(d.Out),
                    ShiftCode = d.ShiftCode, Flags = d.FlagSet.ToList(), PdfNote = d.PdfNote,
                    PdfFound = d.PdfFound, PdfOffday = d.PdfOffday, PdfNotActive = d.PdfNotActive, PdfForgotOut = d.PdfForgotOut
                });
            return ed;
        }

        static Project FromDto(ProjectDto pd)
        {
            var p = new Project { Year = pd.Year, Month = pd.Month, KodeProyek = pd.KodeProyek, NmProyek = pd.NmProyek };
            foreach (var ed in pd.Employees ?? new List<EmpDto>())
            {
                var e = new Employee
                {
                    Nik = ed.Nik, Nama = ed.Nama, Shift = ed.Shift, MaxLbr = ed.MaxLbr,
                    Include = ed.Include, InTemplate = ed.InTemplate, InPdf = ed.InPdf,
                    FromSavedMdb = ed.FromSavedMdb, PdfNik = ed.PdfNik,
                    KodeProyek = pd.KodeProyek, NmProyek = pd.NmProyek
                };
                e.InitMonth(pd.Year, pd.Month);
                foreach (var dd in ed.Days ?? new List<DayDto>())
                {
                    if (dd.Day < 1 || dd.Day > e.Days.Length) continue;
                    var d = e.Days[dd.Day - 1];
                    d.Stat = dd.Stat;
                    d.In = Dates.ParseOrNull(dd.In);
                    d.Out = Dates.ParseOrNull(dd.Out);
                    d.ShiftCode = dd.ShiftCode ?? "";
                    d.FlagSet = new HashSet<string>(dd.Flags ?? new List<string>());
                    d.PdfNote = dd.PdfNote ?? "";
                    d.PdfFound = dd.PdfFound; d.PdfOffday = dd.PdfOffday;
                    d.PdfNotActive = dd.PdfNotActive; d.PdfForgotOut = dd.PdfForgotOut;
                }
                p.Employees.Add(e);
            }
            foreach (var e in p.Employees) { ProjectBuilder.MarkHolidays(e, false); ProjectBuilder.Validate(e); }
            return p;
        }

        public static void Save(IList<ProjectSession> sessions, IEnumerable<string> pdfPaths, string path)
        {
            var f = new ProgressFile
            {
                SavedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                PdfPaths = (pdfPaths ?? Enumerable.Empty<string>()).ToList()
            };
            foreach (var s in sessions)
            {
                var pd = new ProjectDto
                {
                    Year = s.Project.Year, Month = s.Project.Month,
                    KodeProyek = s.Project.KodeProyek, NmProyek = s.Project.NmProyek,
                    TemplatePath = s.TemplatePath ?? ""
                };
                foreach (var e in s.Project.Employees) pd.Employees.Add(ToDto(e));
                f.Projects.Add(pd);
            }
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, Ser.Serialize(f), new UTF8Encoding(false));
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
        }

        /// <summary>Muat progres (mendukung file lama versi 1 maupun multi-proyek versi 2). Tpl dibiarkan null.</summary>
        public static List<ProjectSession> Load(string path, out List<string> pdfPaths)
        {
            var f = Ser.Deserialize<ProgressFile>(File.ReadAllText(path, Encoding.UTF8));
            if (f == null || !string.Equals(f.App, "RekapAbsensi", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("File ini bukan file progres Rekap Absensi.");
            if (f.Version > 2)
                throw new InvalidDataException("File progres dibuat versi aplikasi yang lebih baru. Perbarui aplikasinya.");

            pdfPaths = f.PdfPaths ?? new List<string>();
            var result = new List<ProjectSession>();

            if (f.Projects != null && f.Projects.Count > 0)
            {
                foreach (var pd in f.Projects)
                    result.Add(new ProjectSession { Project = FromDto(pd), TemplatePath = pd.TemplatePath ?? "" });
            }
            else if (f.Employees != null) // file versi 1 (satu proyek)
            {
                var pd = new ProjectDto { Year = f.Year, Month = f.Month, KodeProyek = f.KodeProyek, NmProyek = f.NmProyek, Employees = f.Employees };
                result.Add(new ProjectSession { Project = FromDto(pd), TemplatePath = f.TemplatePath ?? "" });
            }
            if (result.Count == 0) throw new InvalidDataException("File progres tidak berisi data proyek.");
            return result;
        }
    }
}
