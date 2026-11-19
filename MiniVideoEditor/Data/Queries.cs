using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text;
using MiniVideoEditor.Models;

namespace MiniVideoEditor.Data
{
    /// <summary>Выборки для экранов с учётом роли: администратор видит всё, пользователь — только свои проекты.</summary>
    public static class Queries
    {
        public static bool CanSee(DataRow project)
        {
            return Session.IsAdmin || (int)project["OwnerId"] == Session.UserId;
        }

        private static IEnumerable<DataRow> Rows(DataTable t) { return t.Rows.Cast<DataRow>(); }

        public static string UserName(object id)
        {
            if (id == null || id == DBNull.Value) return "(удалён)";
            var u = Db.Users.Rows.Find((int)id);
            return u == null ? "(удалён)" : (string)u["FullName"];
        }

        public static double ProjectDuration(int projectId)
        {
            double max = 0;
            foreach (var t in Rows(Db.Tracks).Where(r => (int)r["ProjectId"] == projectId))
                max = Math.Max(max, (double)t["StartSec"] + (double)t["DurationSec"]);
            return max;
        }

        public static int ProjectEffectsCount(int projectId)
        {
            int n = 0;
            foreach (var t in Rows(Db.Tracks).Where(r => (int)r["ProjectId"] == projectId))
                n += t.GetChildRows("FK_Effects_Tracks").Length;
            return n;
        }

        public static ProjectRow ToProject(DataRow r)
        {
            int id = (int)r["Id"];
            return new ProjectRow
            {
                Id = id,
                Name = (string)r["Name"],
                Description = Db.S(r, "Description"),
                Status = (string)r["Status"],
                OwnerId = (int)r["OwnerId"],
                Owner = UserName(r["OwnerId"]),
                Resolution = (string)r["Resolution"],
                Fps = (int)r["Fps"],
                CreatedAt = (DateTime)r["CreatedAt"],
                TracksCount = r.GetChildRows("FK_Tracks_Projects").Length,
                EffectsCount = ProjectEffectsCount(id),
                DurationSec = ProjectDuration(id)
            };
        }

        public static List<ProjectRow> Projects()
        {
            return Rows(Db.Projects).Where(CanSee).Select(ToProject).OrderByDescending(p => p.CreatedAt).ToList();
        }

        public static ProjectRow Project(int id)
        {
            var r = Db.Projects.Rows.Find(id);
            return r == null ? null : ToProject(r);
        }

        public static List<TrackRow> Tracks(int projectId)
        {
            return Rows(Db.Tracks).Where(r => (int)r["ProjectId"] == projectId)
                .Select(r => new TrackRow
                {
                    Id = (int)r["Id"],
                    ProjectId = projectId,
                    Position = (int)r["Position"],
                    Name = (string)r["Name"],
                    Kind = (string)r["Kind"],
                    KindText = Labels.Kind((string)r["Kind"]),
                    StartSec = (double)r["StartSec"],
                    DurationSec = (double)r["DurationSec"],
                    IsMuted = (bool)r["IsMuted"],
                    EffectsCount = r.GetChildRows("FK_Effects_Tracks").Length
                }).OrderBy(t => t.Position).ToList();
        }

        public static EffectRow ToEffect(DataRow r)
        {
            var type = Db.EffectTypes.Rows.Find((int)r["TypeId"]);
            return new EffectRow
            {
                Id = (int)r["Id"],
                TrackId = (int)r["TrackId"],
                TypeId = (int)r["TypeId"],
                TypeName = (string)type["Name"],
                Category = (string)type["Category"],
                StartSec = (double)r["StartSec"],
                DurationSec = (double)r["DurationSec"],
                Intensity = (int)r["Intensity"],
                Params = Db.S(r, "Params")
            };
        }

        public static List<EffectRow> Effects(int trackId)
        {
            return Rows(Db.Effects).Where(r => (int)r["TrackId"] == trackId).Select(ToEffect).OrderBy(e => e.StartSec).ToList();
        }

        public static List<UserRow> Users()
        {
            return Rows(Db.Users).Select(r => new UserRow
            {
                Id = (int)r["Id"],
                Login = (string)r["Login"],
                FullName = (string)r["FullName"],
                RoleName = (string)Db.Roles.Rows.Find((int)r["RoleId"])["Name"],
                RoleText = Labels.Role((string)Db.Roles.Rows.Find((int)r["RoleId"])["Name"]),
                IsActive = (bool)r["IsActive"],
                CreatedAt = (DateTime)r["CreatedAt"],
                ProjectsCount = r.GetChildRows("FK_Projects_Users").Length
            }).OrderBy(u => u.Id).ToList();
        }

        public static List<EffectTypeRow> Types()
        {
            return Rows(Db.EffectTypes).Select(r => new EffectTypeRow
            {
                Id = (int)r["Id"],
                Name = (string)r["Name"],
                Category = (string)r["Category"],
                DefaultParams = Db.S(r, "DefaultParams"),
                UsedCount = r.GetChildRows("FK_Effects_EffectTypes").Length
            }).OrderBy(t => t.Id).ToList();
        }

        public static List<LogRow> Log()
        {
            return Rows(Db.ActionLog).Select(r => new LogRow
            {
                Id = (int)r["Id"],
                At = (DateTime)r["At"],
                UserLogin = Db.S(r, "UserLogin"),
                Action = (string)r["Action"],
                Details = Db.S(r, "Details")
            }).OrderByDescending(l => l.At).ThenByDescending(l => l.Id).ToList();
        }

        public static List<Option> UserOptions()
        {
            return Rows(Db.Users).Where(r => (bool)r["IsActive"])
                .Select(r => new Option((int)r["Id"], (string)r["FullName"] + " (" + (string)r["Login"] + ")")).ToList();
        }

        /// <summary>Типы эффектов, допустимые для дорожки указанного типа (null — все). includeId — оставить уже выбранный тип при редактировании.</summary>
        public static List<Option> TypeOptions(string trackKind, int includeId = 0)
        {
            var allowed = Labels.CategoriesFor(trackKind);
            return Rows(Db.EffectTypes)
                .Where(r => allowed.Contains((string)r["Category"]) || (int)r["Id"] == includeId)
                .OrderBy(r => (string)r["Category"]).ThenBy(r => (string)r["Name"])
                .Select(r => new Option((int)r["Id"], (string)r["Name"] + " — " + (string)r["Category"])).ToList();
        }

        public static bool TypeAllowed(string trackKind, int typeId)
        {
            var t = Db.EffectTypes.Rows.Find(typeId);
            return t != null && Labels.CategoriesFor(trackKind).Contains((string)t["Category"]);
        }

        public static List<Option> TypeOptions()
        {
            return Rows(Db.EffectTypes).OrderBy(r => (string)r["Category"]).ThenBy(r => (string)r["Name"])
                .Select(r => new Option((int)r["Id"], (string)r["Name"] + " — " + (string)r["Category"])).ToList();
        }

        public static List<Option> RoleOptions()
        {
            return Rows(Db.Roles).Select(r => new Option((int)r["Id"], Labels.Role((string)r["Name"]))).ToList();
        }

        // ---------------------------------------------------------------- сквозной поиск

        private static bool Has(string s, string q)
        {
            return s != null && s.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0;
        }

        public static List<SearchHit> Search(string q)
        {
            var res = new List<SearchHit>();
            q = (q ?? "").Trim();
            if (q.Length == 0) return res;

            foreach (var p in Rows(Db.Projects).Where(CanSee))
            {
                int pid = (int)p["Id"];
                string pname = (string)p["Name"];
                if (Has(pname, q) || Has(Db.S(p, "Description"), q) || Has((string)p["Status"], q))
                    res.Add(new SearchHit { Kind = "Проект", Title = pname, Info = (string)p["Status"] + "; " + Db.S(p, "Description"), ProjectName = pname, ProjectId = pid });

                foreach (var t in p.GetChildRows("FK_Tracks_Projects"))
                {
                    string tname = (string)t["Name"];
                    if (Has(tname, q) || Has(Labels.Kind((string)t["Kind"]), q))
                        res.Add(new SearchHit { Kind = "Дорожка", Title = tname, Info = Labels.Kind((string)t["Kind"]) + ", " + ((double)t["DurationSec"]).ToString("0.#") + " с", ProjectName = pname, ProjectId = pid });

                    foreach (var e in t.GetChildRows("FK_Effects_Tracks"))
                    {
                        var type = Db.EffectTypes.Rows.Find((int)e["TypeId"]);
                        string ename = (string)type["Name"];
                        if (Has(ename, q) || Has(Db.S(e, "Params"), q))
                            res.Add(new SearchHit { Kind = "Эффект", Title = ename, Info = "дорожка «" + tname + "»; " + Db.S(e, "Params"), ProjectName = pname, ProjectId = pid });
                    }
                }
            }

            foreach (var t in Rows(Db.EffectTypes).Where(r => Has((string)r["Name"], q) || Has((string)r["Category"], q)))
                res.Add(new SearchHit { Kind = "Тип эффекта", Title = (string)t["Name"], Info = (string)t["Category"], ProjectName = "—", ProjectId = 0 });

            if (Session.IsAdmin)
                foreach (var u in Rows(Db.Users).Where(r => Has((string)r["Login"], q) || Has((string)r["FullName"], q)))
                    res.Add(new SearchHit { Kind = "Пользователь", Title = (string)u["FullName"], Info = (string)u["Login"], ProjectName = "—", ProjectId = 0 });

            return res;
        }

        // ---------------------------------------------------------------- показатели главной страницы

        public static void Totals(out int projects, out int tracks, out int effects, out int exports, out double minutes)
        {
            var ps = Rows(Db.Projects).Where(CanSee).ToList();
            projects = ps.Count;
            tracks = 0; effects = 0; exports = 0; double sec = 0;
            foreach (var p in ps)
            {
                int pid = (int)p["Id"];
                tracks += p.GetChildRows("FK_Tracks_Projects").Length;
                effects += ProjectEffectsCount(pid);
                exports += p.GetChildRows("FK_Exports_Projects").Length;
                sec += ProjectDuration(pid);
            }
            minutes = sec / 60.0;
        }

        // ---------------------------------------------------------------- отчёты (таблицы для просмотра и экспорта)

        public static DataTable ReportProjects()
        {
            var dt = new DataTable("Projects");
            dt.Columns.Add("ID", typeof(int)); dt.Columns.Add("Проект"); dt.Columns.Add("Владелец"); dt.Columns.Add("Статус");
            dt.Columns.Add("Формат"); dt.Columns.Add("Дорожек", typeof(int)); dt.Columns.Add("Эффектов", typeof(int));
            dt.Columns.Add("Длительность, с", typeof(double)); dt.Columns.Add("Создан");
            foreach (var p in Projects())
                dt.Rows.Add(p.Id, p.Name, p.Owner, p.Status, p.Format, p.TracksCount, p.EffectsCount, Math.Round(p.DurationSec, 1), p.CreatedAt.ToString("dd.MM.yyyy"));
            return dt;
        }

        public static DataTable ReportEffects(int projectId)
        {
            var dt = new DataTable("Effects");
            dt.Columns.Add("Дорожка"); dt.Columns.Add("Тип дорожки"); dt.Columns.Add("Эффект"); dt.Columns.Add("Категория");
            dt.Columns.Add("Начало, с", typeof(double)); dt.Columns.Add("Длительность, с", typeof(double));
            dt.Columns.Add("Сила, %", typeof(int)); dt.Columns.Add("Параметры");
            var proj = Db.Projects.Rows.Find(projectId);
            if (proj == null || !CanSee(proj)) return dt;
            foreach (var t in Tracks(projectId))
                foreach (var e in Effects(t.Id))
                    dt.Rows.Add(t.Name, t.KindText, e.TypeName, e.Category, e.StartSec, e.DurationSec, e.Intensity, e.Params);
            return dt;
        }

        public static DataTable ReportExports()
        {
            var dt = new DataTable("Exports");
            dt.Columns.Add("Дата"); dt.Columns.Add("Проект"); dt.Columns.Add("Пользователь"); dt.Columns.Add("Формат");
            dt.Columns.Add("Разрешение"); dt.Columns.Add("FPS", typeof(int)); dt.Columns.Add("Размер, МБ", typeof(double));
            foreach (var e in Rows(Db.Exports).OrderByDescending(r => (DateTime)r["CreatedAt"]))
            {
                var p = Db.Projects.Rows.Find((int)e["ProjectId"]);
                if (p == null || !CanSee(p)) continue;
                dt.Rows.Add(((DateTime)e["CreatedAt"]).ToString("dd.MM.yyyy HH:mm"), (string)p["Name"], UserName(e["UserId"]),
                    (string)e["Format"], (string)e["Resolution"], (int)e["Fps"], (double)e["SizeMb"]);
            }
            return dt;
        }

        public static DataTable ReportLog()
        {
            var dt = new DataTable("ActionLog");
            dt.Columns.Add("Время"); dt.Columns.Add("Пользователь"); dt.Columns.Add("Действие"); dt.Columns.Add("Подробности");
            foreach (var l in Log()) dt.Rows.Add(l.At.ToString("dd.MM.yyyy HH:mm:ss"), l.UserLogin, l.Action, l.Details);
            return dt;
        }

        // ---------------------------------------------------------------- план рендера (EDL)

        public static string Tc(double sec)
        {
            var ts = TimeSpan.FromSeconds(Math.Max(0, sec));
            return string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}.{2}", (int)ts.TotalMinutes, ts.Seconds, ts.Milliseconds / 100);
        }

        public static string BuildEdl(int projectId, ExportSettings s)
        {
            var p = Project(projectId);
            var sb = new StringBuilder();
            sb.AppendLine("# " + AppInfo.Name + " — план рендера (EDL)");
            sb.AppendLine("Проект:        " + p.Name);
            sb.AppendLine("Владелец:      " + p.Owner);
            sb.AppendLine("Формат:        " + s.Format + ", " + s.Resolution + " @ " + s.Fps + " fps, качество: " + ExportCalc.QualityNames[s.Quality]);
            sb.AppendLine("Длительность:  " + Tc(p.DurationSec) + " (" + p.DurationSec.ToString("0.#", CultureInfo.InvariantCulture) + " с)");
            sb.AppendLine("Оценка размера: " + ExportCalc.SizeMb(s, p.DurationSec).ToString("0.0", CultureInfo.InvariantCulture) + " МБ");
            sb.AppendLine("Сформировано: " + DateTime.Now.ToString("dd.MM.yyyy HH:mm") + ", " + Session.FullName);
            sb.AppendLine();
            foreach (var t in Tracks(projectId))
            {
                sb.AppendLine("[" + t.Position + "] " + t.Name + " (" + t.KindText + ")  " + Tc(t.StartSec) + " — " + Tc(t.StartSec + t.DurationSec) + (t.IsMuted ? "  [без звука]" : ""));
                foreach (var e in Effects(t.Id))
                    sb.AppendLine("      " + Tc(t.StartSec + e.StartSec) + " — " + Tc(t.StartSec + e.StartSec + e.DurationSec) + "  " + e.TypeName + " (" + e.Intensity + "%)  " + e.Params);
            }
            return sb.ToString();
        }
    }

    public class ExportSettings
    {
        public string Format { get; set; }
        public string Resolution { get; set; }
        public int Fps { get; set; }
        public int Quality { get; set; }   // 0..3
    }

    /// <summary>Расчёт оценочного размера файла и времени рендера.</summary>
    public static class ExportCalc
    {
        public static readonly string[] QualityNames = { "Низкое", "Среднее", "Высокое", "Максимальное" };
        private static readonly double[] QualityK = { 0.4, 0.7, 1.0, 1.6 };

        private static double FormatK(string f)
        {
            switch (f) { case "WebM": return 0.9; case "MOV": return 2.5; case "AVI": return 3.0; case "GIF": return 1.5; default: return 1.0; }
        }

        public static double Pixels(string res)
        {
            var p = res.Split('x');
            int w, h;
            if (p.Length == 2 && int.TryParse(p[0], out w) && int.TryParse(p[1], out h)) return (double)w * h;
            return 1920.0 * 1080.0;
        }

        /// <summary>Битрейт видео, Мбит/с: 8 Мбит/с для 1080p30 высокого качества, масштабируется по пикселям и fps.</summary>
        public static double VideoMbps(ExportSettings s)
        {
            return 8.0 * (Pixels(s.Resolution) / (1920.0 * 1080.0)) * (s.Fps / 30.0) * QualityK[s.Quality] * FormatK(s.Format);
        }

        public static double SizeMb(ExportSettings s, double durationSec)
        {
            double audio = s.Format == "GIF" ? 0 : 0.192;
            return (VideoMbps(s) + audio) * durationSec / 8.0;
        }

        public static double RenderSeconds(ExportSettings s, double durationSec, int effects, int tracks)
        {
            double load = 0.35 * (Pixels(s.Resolution) / (1920.0 * 1080.0)) * (s.Fps / 30.0) * (1 + 0.06 * effects + 0.03 * tracks);
            return Math.Max(1, durationSec * load);
        }
    }
}
