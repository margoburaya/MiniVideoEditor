using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;

namespace MiniVideoEditor.Data
{
    /// <summary>
    /// Реляционная БД приложения на ADO.NET DataSet: 8 связанных таблиц, первичные и внешние ключи,
    /// правила каскадного удаления, хранение в XML-файле. Единый экземпляр на всё приложение.
    /// </summary>
    public static class Db
    {
        public static string BaseDir = AppDomain.CurrentDomain.BaseDirectory;
        public static string DataDir { get { return Path.Combine(BaseDir, "Data"); } }
        public static string BackupDir { get { return Path.Combine(BaseDir, "Backups"); } }
        public static string FilePath { get { return Path.Combine(DataDir, "database.xml"); } }

        public static DataSet Ds { get; private set; }
        public static DataTable Roles { get { return Ds.Tables["Roles"]; } }
        public static DataTable Users { get { return Ds.Tables["Users"]; } }
        public static DataTable EffectTypes { get { return Ds.Tables["EffectTypes"]; } }
        public static DataTable Projects { get { return Ds.Tables["Projects"]; } }
        public static DataTable Tracks { get { return Ds.Tables["Tracks"]; } }
        public static DataTable Effects { get { return Ds.Tables["Effects"]; } }
        public static DataTable Exports { get { return Ds.Tables["Exports"]; } }
        public static DataTable ActionLog { get { return Ds.Tables["ActionLog"]; } }

        // ---------------------------------------------------------------- инициализация

        public static void Init()
        {
            Directory.CreateDirectory(DataDir);
            Directory.CreateDirectory(BackupDir);
            if (File.Exists(FilePath))
            {
                try { Ds = LoadFrom(FilePath); return; }
                catch (Exception)
                {
                    // повреждённый файл не удаляем, а сохраняем рядом и создаём БД заново
                    File.Copy(FilePath, FilePath + ".bad_" + DateTime.Now.ToString("yyyyMMdd_HHmmss"), true);
                }
            }
            ResetToSeed();
        }

        public static void ResetToSeed()
        {
            var ds = BuildSchema();
            SeedData.Fill(ds);
            Ds = ds;
            Save();
        }

        private static DataSet LoadFrom(string path)
        {
            var ds = BuildSchema();
            ds.EnforceConstraints = false;
            ds.ReadXml(path, XmlReadMode.IgnoreSchema);
            ds.EnforceConstraints = true;      // проверка PK/FK/UNIQUE целиком — при нарушении будет ConstraintException
            return ds;
        }

        public static void Save()
        {
            Directory.CreateDirectory(DataDir);
            string tmp = FilePath + ".tmp";
            Ds.WriteXml(tmp, XmlWriteMode.IgnoreSchema);
            File.Copy(tmp, FilePath, true);
            File.Delete(tmp);
        }

        // ---------------------------------------------------------------- схема

        private static DataTable T(DataSet ds, string name)
        {
            var t = ds.Tables.Add(name);
            Col(t, "Id", typeof(int), false);
            t.PrimaryKey = new[] { t.Columns["Id"] };
            return t;
        }

        private static DataColumn Col(DataTable t, string name, Type type, bool allowNull, bool unique = false)
        {
            var c = t.Columns.Add(name, type);
            c.AllowDBNull = allowNull;
            c.Unique = unique;
            if (type == typeof(DateTime)) c.DateTimeMode = DataSetDateTime.Unspecified;
            return c;
        }

        private static void Rel(DataSet ds, string name, string parent, string child, string childCol, Rule onDelete)
        {
            var rel = ds.Relations.Add(name, ds.Tables[parent].Columns["Id"], ds.Tables[child].Columns[childCol], true);
            rel.ChildKeyConstraint.DeleteRule = onDelete;
            rel.ChildKeyConstraint.UpdateRule = Rule.None;
        }

        public static DataSet BuildSchema()
        {
            var ds = new DataSet("MiniVideoEditorDb");

            var roles = T(ds, "Roles");
            Col(roles, "Name", typeof(string), false, true);

            var users = T(ds, "Users");
            Col(users, "Login", typeof(string), false, true);
            Col(users, "PasswordHash", typeof(string), false);
            Col(users, "FullName", typeof(string), false);
            Col(users, "RoleId", typeof(int), false);
            Col(users, "IsActive", typeof(bool), false);
            Col(users, "CreatedAt", typeof(DateTime), false);

            var types = T(ds, "EffectTypes");
            Col(types, "Name", typeof(string), false, true);
            Col(types, "Category", typeof(string), false);
            Col(types, "DefaultParams", typeof(string), true);

            var projects = T(ds, "Projects");
            Col(projects, "Name", typeof(string), false);
            Col(projects, "Description", typeof(string), true);
            Col(projects, "Status", typeof(string), false);
            Col(projects, "OwnerId", typeof(int), false);
            Col(projects, "Resolution", typeof(string), false);
            Col(projects, "Fps", typeof(int), false);
            Col(projects, "CreatedAt", typeof(DateTime), false);

            var tracks = T(ds, "Tracks");
            Col(tracks, "ProjectId", typeof(int), false);
            Col(tracks, "Position", typeof(int), false);
            Col(tracks, "Name", typeof(string), false);
            Col(tracks, "Kind", typeof(string), false);
            Col(tracks, "StartSec", typeof(double), false);
            Col(tracks, "DurationSec", typeof(double), false);
            Col(tracks, "IsMuted", typeof(bool), false);

            var effects = T(ds, "Effects");
            Col(effects, "TrackId", typeof(int), false);
            Col(effects, "TypeId", typeof(int), false);
            Col(effects, "StartSec", typeof(double), false);
            Col(effects, "DurationSec", typeof(double), false);
            Col(effects, "Intensity", typeof(int), false);
            Col(effects, "Params", typeof(string), true);

            var exports = T(ds, "Exports");
            Col(exports, "ProjectId", typeof(int), false);
            Col(exports, "UserId", typeof(int), true);
            Col(exports, "Format", typeof(string), false);
            Col(exports, "Resolution", typeof(string), false);
            Col(exports, "Fps", typeof(int), false);
            Col(exports, "SizeMb", typeof(double), false);
            Col(exports, "CreatedAt", typeof(DateTime), false);

            var log = T(ds, "ActionLog");
            Col(log, "At", typeof(DateTime), false);
            Col(log, "UserId", typeof(int), true);
            Col(log, "UserLogin", typeof(string), true);
            Col(log, "Action", typeof(string), false);
            Col(log, "Details", typeof(string), true);

            // внешние ключи: None — запретить удаление родителя, Cascade — удалить дочерние, SetNull — обнулить ссылку
            Rel(ds, "FK_Users_Roles", "Roles", "Users", "RoleId", Rule.None);
            Rel(ds, "FK_Projects_Users", "Users", "Projects", "OwnerId", Rule.None);
            Rel(ds, "FK_Tracks_Projects", "Projects", "Tracks", "ProjectId", Rule.Cascade);
            Rel(ds, "FK_Effects_Tracks", "Tracks", "Effects", "TrackId", Rule.Cascade);
            Rel(ds, "FK_Effects_EffectTypes", "EffectTypes", "Effects", "TypeId", Rule.None);
            Rel(ds, "FK_Exports_Projects", "Projects", "Exports", "ProjectId", Rule.Cascade);
            Rel(ds, "FK_Exports_Users", "Users", "Exports", "UserId", Rule.SetNull);
            Rel(ds, "FK_Log_Users", "Users", "ActionLog", "UserId", Rule.SetNull);
            return ds;
        }

        // ---------------------------------------------------------------- вспомогательные операции

        public static int NextId(DataTable t)
        {
            int max = 0;
            foreach (DataRow r in t.Rows)
                if (r.RowState != DataRowState.Deleted) max = Math.Max(max, (int)r["Id"]);
            return max + 1;
        }

        public static DataRow Find(DataTable t, int id) { return t.Rows.Find(id); }

        public static string S(DataRow r, string col) { return r[col] as string ?? ""; }

        public static string Describe(Exception ex)
        {
            if (ex is InvalidConstraintException)
                return "Операция нарушает целостность данных (внешний ключ): на эту запись ссылаются другие данные или указана несуществующая ссылка.";
            if (ex is ConstraintException)
                return "Значение должно быть уникальным — такая запись уже существует.";
            if (ex is NoNullAllowedException)
                return "Не заполнено обязательное поле.";
            return "Ошибка базы данных: " + ex.Message;
        }

        /// <summary>Добавляет строку; при нарушении PK/FK/UNIQUE возвращает false и текст ошибки.</summary>
        public static bool TryAdd(DataTable t, DataRow row, out string error)
        {
            try { t.Rows.Add(row); Ds.AcceptChanges(); Save(); error = null; return true; }
            catch (DataException ex) { error = Describe(ex); return false; }
        }

        /// <summary>Изменяет поля строки в транзакционном стиле (BeginEdit/EndEdit/CancelEdit).</summary>
        public static bool TryUpdate(DataRow row, Action<DataRow> set, out string error)
        {
            row.BeginEdit();
            try { set(row); row.EndEdit(); Ds.AcceptChanges(); Save(); error = null; return true; }
            catch (DataException ex) { row.CancelEdit(); error = Describe(ex); return false; }
        }

        /// <summary>Ищет дочерние записи, запрещающие удаление (правило FK «запретить»), в том числе через каскад.</summary>
        public static string FindDeleteBlocker(DataRow row)
        {
            foreach (DataRelation rel in row.Table.ChildRelations)
            {
                var children = row.GetChildRows(rel);
                if (children.Length == 0) continue;
                var rule = rel.ChildKeyConstraint.DeleteRule;
                if (rule == Rule.None)
                {
                    string what;
                    switch (rel.RelationName)
                    {
                        case "FK_Users_Roles": what = "в этой роли есть пользователи"; break;
                        case "FK_Projects_Users": what = "у пользователя есть проекты — сначала передайте или удалите их"; break;
                        case "FK_Effects_EffectTypes": what = "этот тип эффекта используется в эффектах"; break;
                        default: what = "на запись ссылаются другие данные"; break;
                    }
                    return "Ошибка целостности (внешний ключ " + rel.RelationName + "): нельзя удалить — " + what + " (связанных записей: " + children.Length + ").";
                }
                if (rule == Rule.Cascade)
                    foreach (var c in children) { var b = FindDeleteBlocker(c); if (b != null) return b; }
            }
            return null;
        }

        /// <summary>Удаляет строку с учётом правил FK (каскад / запрет / обнуление).</summary>
        public static bool TryDelete(DataRow row, out string error)
        {
            error = FindDeleteBlocker(row);
            if (error != null) return false;
            try { row.Delete(); Ds.AcceptChanges(); Save(); return true; }
            catch (DataException ex)
            {
                error = Describe(ex);
                try { Ds = LoadFrom(FilePath); } catch (Exception) { }   // откат к последнему сохранённому состоянию
                return false;
            }
        }

        public static void Log(string action, string details = "")
        {
            try
            {
                var r = ActionLog.NewRow();
                r["Id"] = NextId(ActionLog);
                r["At"] = DateTime.Now;
                if (Session.IsLoggedIn) { r["UserId"] = Session.UserId; r["UserLogin"] = Session.Login; }
                r["Action"] = action;
                r["Details"] = details ?? "";
                ActionLog.Rows.Add(r);
                Ds.AcceptChanges();
                Save();
            }
            catch (Exception) { /* журнал не должен ронять приложение */ }
        }

        // ---------------------------------------------------------------- резервное копирование

        public static string Backup()
        {
            Save();
            Directory.CreateDirectory(BackupDir);
            string path = Path.Combine(BackupDir, "database_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".xml");
            File.Copy(FilePath, path, true);
            Log("Резервная копия БД", Path.GetFileName(path));
            return path;
        }

        /// <summary>Восстановление из резервной копии. Файл сначала полностью проверяется на целостность.</summary>
        public static void Restore(string path)
        {
            var loaded = LoadFrom(path);       // бросит исключение, если файл повреждён или нарушает ключи
            Ds = loaded;
            Save();
            Log("Восстановление БД", Path.GetFileName(path));
        }

        public static string[] BackupFiles()
        {
            if (!Directory.Exists(BackupDir)) return new string[0];
            return Directory.GetFiles(BackupDir, "*.xml").OrderByDescending(f => f).ToArray();
        }
    }
}
