using System;
using System.Collections.Generic;
using System.Data;
using System.Data.OleDb;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace RekapAbsensi
{
    /// <summary>Isi MDB bulan sebelumnya, dipakai sebagai master karyawan dan cetakan struktur.</summary>
    public class TemplateData
    {
        public string Path = "";
        public string KodeProyek = "";
        public string NmProyek = "";
        public List<Employee> Employees = new List<Employee>();
        public List<string> Tables = new List<string>();
        /// <summary>Baris asli per tabel per NIK, untuk mempertahankan kolom yang tidak kita kenal.</summary>
        public Dictionary<string, Dictionary<string, Dictionary<string, object>>> Rows =
            new Dictionary<string, Dictionary<string, Dictionary<string, object>>>(StringComparer.OrdinalIgnoreCase);
        /// <summary>Jadwal shift satpam untuk kolom InR/OutR.</summary>
        public Dictionary<string, TimeSpan[]> ShiftSchedule = ShiftRules.Standard();

        public Dictionary<string, object> RowFor(string table, string nikKey)
        {
            Dictionary<string, Dictionary<string, object>> t;
            Dictionary<string, object> r;
            if (Rows.TryGetValue(table, out t) && t.TryGetValue(nikKey, out r)) return r;
            return null;
        }
    }

    public static class MdbStore
    {
        public static readonly string[] DataTables = { "Attendance", "Absensi", "ShiftSatpam" };

        static readonly Regex DayCol = new Regex(@"^(H|Tgl|Stat|InR|OutR|In|Out|Lmbr|Cpt|Lmbt|SK|STK|I|C|M|BM|CK|Shift)(\d{1,2})$", RegexOptions.IgnoreCase);

        public static string ConnStr(string path, string password)
        {
            var b = new OleDbConnectionStringBuilder();
            b.Provider = "Microsoft.Jet.OLEDB.4.0";
            b.DataSource = path;
            if (!string.IsNullOrEmpty(password)) b["Jet OLEDB:Database Password"] = password;
            return b.ConnectionString;
        }

        public static OleDbConnection Open(string path, string password)
        {
            if (Environment.Is64BitProcess)
                throw new InvalidOperationException("Aplikasi harus berjalan 32-bit untuk membuka MDB Access 97.");
            var c = new OleDbConnection(ConnStr(path, password));
            try { c.Open(); }
            catch (OleDbException ex)
            {
                c.Dispose();
                if (ex.Message.IndexOf("password", StringComparison.OrdinalIgnoreCase) >= 0)
                    throw new InvalidOperationException("Password MDB salah atau belum diisi.", ex);
                throw;
            }
            return c;
        }

        // ------------------------------------------------------------------ baca template

        public static TemplateData LoadTemplate(string path, string password)
        {
            return LoadTemplate(path, password, DataTables);
        }

        /// <summary>
        /// Baca template; <paramref name="tables"/> membatasi tabel yang dibaca (mis. rekap tahunan
        /// tidak butuh ShiftSatpam). Attendance wajib ada.
        /// </summary>
        public static TemplateData LoadTemplate(string path, string password, string[] tables)
        {
            var t = new TemplateData { Path = path };
            var byKey = new Dictionary<string, Employee>();   // NIK -> karyawan (hindari pencarian linear per baris)
            using (var c = Open(path, password))
            {
                t.Tables = ListTables(c);
                foreach (var table in tables)
                {
                    if (!t.Tables.Contains(table, StringComparer.OrdinalIgnoreCase)) continue;
                    var dt = new DataTable();
                    using (var da = new OleDbDataAdapter("SELECT * FROM [" + table + "]", c)) da.Fill(dt);
                    var map = new Dictionary<string, Dictionary<string, object>>();
                    foreach (DataRow r in dt.Rows)
                    {
                        string nik = Convert.ToString(r["NIK"]);
                        string key = nik.NormalizeNik();
                        if (key.Length == 0 || map.ContainsKey(key)) continue;
                        var row = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                        foreach (DataColumn col in dt.Columns) row[col.ColumnName] = r[col];
                        map[key] = row;

                        Employee e;
                        if (!byKey.TryGetValue(key, out e))
                        {
                            e = new Employee { Nik = nik.Trim(), InTemplate = true };
                            t.Employees.Add(e);
                            byKey[key] = e;
                        }
                        if (e.Nama.Length == 0) e.Nama = Str(row, "NMKaryawan");
                        string shift = Str(row, "Shift");
                        if (table == "Attendance" && shift.Length > 0) e.Shift = shift.ToUpperInvariant();
                        int lbr;
                        if (int.TryParse(Str(row, "MaxLbr"), out lbr) && lbr > 0) e.MaxLbr = lbr;
                        if (e.KodeProyek.Length == 0) e.KodeProyek = Str(row, "KodeProyek");
                        if (e.NmProyek.Length == 0) e.NmProyek = Str(row, "NmProyek");
                        if (t.KodeProyek.Length == 0) t.KodeProyek = e.KodeProyek;
                        if (t.NmProyek.Length == 0) t.NmProyek = e.NmProyek;
                    }
                    t.Rows[table] = map;
                }
            }
            if (!t.Rows.ContainsKey("Attendance"))
                throw new InvalidDataException("Tabel Attendance tidak ditemukan. Apakah ini MDB rekap absensi?");
            return t;
        }

        // ------------------------------------------------------------------ tulis hasil

        class ColInfo
        {
            public string Name;
            public OleDbType Type;
            public int MaxLen;
            public bool Nullable;
        }

        /// <summary>
        /// Salin template ke outputPath lalu isi ulang tabel Attendance, Absensi, ShiftSatpam.
        /// Tabel lain di MDB tidak disentuh. Semua dalam satu transaksi.
        /// </summary>
        public static int Export(TemplateData tpl, Project p, string password, string outputPath)
        {
            // Boleh menimpa file template/hasil sebelumnya: data sudah di memori, penulisan lewat file .tmp dulu.
            var emps = p.Employees.Where(e => e.Include).ToList();
            string tmp = outputPath + ".tmp";
            File.Copy(tpl.Path, tmp, true);
            File.SetAttributes(tmp, FileAttributes.Normal);
            try
            {
                using (var c = Open(tmp, password))
                using (var tx = c.BeginTransaction())
                {
                    foreach (var table in DataTables)
                    {
                        if (!tpl.Tables.Contains(table, StringComparer.OrdinalIgnoreCase)) continue;
                        var cols = Columns(c, table);
                        using (var del = new OleDbCommand("DELETE FROM [" + table + "]", c, tx)) del.ExecuteNonQuery();

                        string sql = "INSERT INTO [" + table + "] (" + string.Join(", ", cols.Select(x => "[" + x.Name + "]"))
                                   + ") VALUES (" + string.Join(", ", cols.Select(x => "?")) + ")";
                        using (var cmd = new OleDbCommand(sql, c, tx))
                        {
                            foreach (var col in cols)
                            {
                                var prm = cmd.Parameters.Add("@" + col.Name, col.Type);
                                if (col.MaxLen > 0) prm.Size = col.MaxLen;
                            }
                            // Uraikan nama kolom (mis. "InR12" -> INR, 12) sekali per tabel, bukan per sel.
                            var kinds = new string[cols.Count];
                            var days = new int[cols.Count];
                            for (int i = 0; i < cols.Count; i++) ParseCol(cols[i].Name, out kinds[i], out days[i]);
                            foreach (var e in emps)
                            {
                                var tplRow = tpl.RowFor(table, e.NikKey);
                                for (int i = 0; i < cols.Count; i++)
                                {
                                    object v = ValueFor(table, cols[i].Name, kinds[i], days[i], e, p, tpl, tplRow);
                                    cmd.Parameters[i].Value = Coerce(v, cols[i]);
                                }
                                cmd.ExecuteNonQuery();
                            }
                        }
                    }
                    tx.Commit();
                }
                if (File.Exists(outputPath)) File.Delete(outputPath);
                File.Move(tmp, outputPath);
            }
            finally
            {
                if (File.Exists(tmp)) File.Delete(tmp);
            }
            return emps.Count;
        }

        /// <summary>Kolom harian ("Stat5", "InR12", ...) -> kind huruf besar + tanggal; selain itu kind = null.</summary>
        static void ParseCol(string col, out string kind, out int day)
        {
            var m = DayCol.Match(col);
            if (m.Success) { kind = m.Groups[1].Value.ToUpperInvariant(); day = int.Parse(m.Groups[2].Value); }
            else { kind = null; day = 0; }
        }

        static object ValueFor(string table, string col, string kind, int d, Employee e, Project p, TemplateData tpl, Dictionary<string, object> tplRow)
        {
            if (kind != null)
            {
                if (d > e.Days.Length) return kind == "LMBR" || kind == "CPT" || kind == "LMBT" ? (object)0 : null;
                var day = e.Days[d - 1];
                bool satpam = e.Shift == "S";
                switch (kind)
                {
                    case "H": return table == "ShiftSatpam" ? null : day.HariIndo;
                    case "TGL": return day.Date;
                    case "STAT": return day.Stat;
                    case "IN": return day.In.HasValue ? (object)(Dates.AccessZero + day.In.Value) : null;
                    case "OUT": return day.Out.HasValue ? (object)(Dates.AccessZero + day.Out.Value) : null;
                    case "INR":
                    case "OUTR":
                        TimeSpan[] sch;
                        // Shift PP (lanjut 24 jam) tidak punya jam rencana: biarkan InR/OutR kosong.
                        if (!satpam || day.Stat != "K" || day.ShiftCode == "PP" || !tpl.ShiftSchedule.TryGetValue(day.ShiftCode, out sch)) return null;
                        return Dates.AccessZero + (kind == "INR" ? sch[0] : sch[1]);
                    case "LMBR": case "CPT": case "LMBT": return 0; // dihitung oleh sistem penggajian
                    case "SHIFT": return satpam && day.ShiftCode.Length > 0 ? day.ShiftCode : null;
                    default: return day.HasFlag(kind) ? 1 : 0; // BM SK STK I M C CK
                }
            }
            switch (col.ToUpperInvariant())
            {
                case "NIK": return e.Nik.FormatNik();
                case "NMKARYAWAN": return e.Nama;
                case "KODEPROYEK": return p.KodeProyek;
                case "NMPROYEK": return p.NmProyek;
                case "PERIODE": return p.Periode;
                case "BULAN": return new DateTime(p.Year, p.Month, 1);
                case "MAXLBR": return e.MaxLbr;
                case "JMLHARI": return p.DaysInMonth;
                case "SHIFT": return table == "ShiftSatpam" ? Keep(tplRow, col) : e.Shift;
            }
            return Keep(tplRow, col); // kolom lain: pertahankan nilai bulan lalu
        }

        static object Keep(Dictionary<string, object> row, string col)
        {
            object v;
            return row != null && row.TryGetValue(col, out v) ? v : null;
        }

        static object Coerce(object v, ColInfo col)
        {
            if (v == null || v is DBNull)
            {
                if (col.Nullable) return DBNull.Value;
                switch (col.Type)
                {
                    case OleDbType.VarWChar: case OleDbType.WChar: case OleDbType.LongVarWChar: return "";
                    case OleDbType.Date: return DBNull.Value;
                    case OleDbType.Boolean: return false;
                    default: return 0;
                }
            }
            switch (col.Type)
            {
                case OleDbType.Boolean:
                    return Convert.ToInt32(v) != 0;
                case OleDbType.Date:
                    return Convert.ToDateTime(v);
                case OleDbType.VarWChar:
                case OleDbType.WChar:
                case OleDbType.LongVarWChar:
                    string s = Convert.ToString(v);
                    return col.MaxLen > 0 && s.Length > col.MaxLen ? s.Substring(0, col.MaxLen) : s;
                case OleDbType.SmallInt: return Convert.ToInt16(v);
                case OleDbType.Integer: return Convert.ToInt32(v);
                case OleDbType.UnsignedTinyInt: return Convert.ToByte(v);
                case OleDbType.Single: return Convert.ToSingle(v);
                case OleDbType.Double: return Convert.ToDouble(v);
                case OleDbType.Currency: case OleDbType.Decimal: case OleDbType.Numeric: return Convert.ToDecimal(v);
                default: return v;
            }
        }

        static List<string> ListTables(OleDbConnection c)
        {
            var dt = c.GetOleDbSchemaTable(OleDbSchemaGuid.Tables, new object[] { null, null, null, "TABLE" });
            return dt.Rows.Cast<DataRow>().Select(r => Convert.ToString(r["TABLE_NAME"])).ToList();
        }

        static List<ColInfo> Columns(OleDbConnection c, string table)
        {
            var dt = c.GetOleDbSchemaTable(OleDbSchemaGuid.Columns, new object[] { null, null, table, null });
            return dt.Rows.Cast<DataRow>()
                .OrderBy(r => Convert.ToInt32(r["ORDINAL_POSITION"]))
                .Select(r => new ColInfo
                {
                    Name = Convert.ToString(r["COLUMN_NAME"]),
                    Type = (OleDbType)Convert.ToInt32(r["DATA_TYPE"]),
                    MaxLen = r["CHARACTER_MAXIMUM_LENGTH"] is DBNull ? 0 : Convert.ToInt32(r["CHARACTER_MAXIMUM_LENGTH"]),
                    Nullable = !(r["IS_NULLABLE"] is bool) || (bool)r["IS_NULLABLE"]
                })
                .ToList();
        }

        static string Str(Dictionary<string, object> row, string col)
        {
            object v;
            if (row == null || !row.TryGetValue(col, out v) || v == null || v is DBNull) return "";
            return Convert.ToString(v).Trim();
        }
    }
}
