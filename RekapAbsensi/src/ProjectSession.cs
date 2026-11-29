using System;
using System.IO;

namespace RekapAbsensi
{
    /// <summary>Satu proyek yang sedang dikerjakan: data + template MDB-nya + jejak ekspor.</summary>
    public class ProjectSession
    {
        public Project Project;
        public TemplateData Tpl;          // dimuat saat ekspor bila null
        public string TemplatePath = "";
        public string LastExportPath = "";

        public bool IsBucket { get { return Project != null && Project.KodeProyek == ProjectBuilder.NoProjectKode; } }

        public string Label
        {
            get
            {
                if (Project == null) return "?";
                string kode = Project.KodeProyek.Length > 0 ? Project.KodeProyek : "(?)";
                string nama = Project.NmProyek.Length > 0 ? " · " + Project.NmProyek : "";
                int inc = 0, iss = 0;
                foreach (var e in Project.Employees) if (e.Include) { inc++; iss += e.IssueCount; }
                string tail = IsBucket ? "  [perlu dipindah]" : (iss > 0 ? "  ⚠ " + iss : "  ✓");
                return kode + nama + "  (" + inc + ")" + tail;
            }
        }

        public string DefaultExportName
        {
            get
            {
                string kode = Project.KodeProyek.Length > 0 && !IsBucket ? Project.KodeProyek : "REKAP";
                return kode + "_" + Project.Periode + ".mdb";
            }
        }
    }
}
