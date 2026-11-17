using System;
using System.Data;
using System.IO;
using System.Linq;
using System.Text;

namespace MiniVideoEditor.Services
{
    /// <summary>Вывод отчёта в CSV (разделитель «;», UTF-8 с BOM — корректно открывается в Excel).</summary>
    public static class CsvExporter
    {
        public static void Save(DataTable dt, string path)
        {
            var sb = new StringBuilder();
            sb.AppendLine(string.Join(";", dt.Columns.Cast<DataColumn>().Select(c => Esc(c.ColumnName))));
            foreach (DataRow r in dt.Rows)
                sb.AppendLine(string.Join(";", r.ItemArray.Select(v => Esc(Convert.ToString(v, System.Globalization.CultureInfo.CurrentCulture)))));
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
        }

        private static string Esc(string s)
        {
            s = s ?? "";
            if (s.IndexOfAny(new[] { ';', '"', '\n', '\r' }) >= 0) return "\"" + s.Replace("\"", "\"\"") + "\"";
            return s;
        }
    }
}
