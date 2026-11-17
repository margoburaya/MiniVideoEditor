using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using MiniVideoEditor.Data;
using MiniVideoEditor.Models;
using MiniVideoEditor.Services;

namespace MiniVideoEditor.Views.Pages
{
    public class TableInfo { public string Name { get; set; } public int Rows { get; set; } }
    public class BackupInfo
    {
        public string FileName { get; set; }
        public long SizeKb { get; set; }
        public DateTime Created { get; set; }
        public string Path { get; set; }
    }

    /// <summary>Панель администратора: пользователи и роли, справочник эффектов, журнал действий, резервное копирование БД.</summary>
    public partial class AdminPage : UserControl
    {
        private readonly MainWindow _shell;
        private List<LogRow> _log = new List<LogRow>();
        private static readonly Regex LoginRx = new Regex("^[A-Za-z][A-Za-z0-9_.\\-]{2,29}$");
        private static readonly string[] Categories = { "Переход", "Фильтр", "Время", "Аудио", "Текст" };

        public AdminPage(MainWindow shell)
        {
            InitializeComponent();
            _shell = shell;
            if (!Session.IsAdmin) throw new UnauthorizedAccessException("Раздел доступен только администратору.");
            LoadAll();
            SwitchTab(0);
        }

        private Window Win { get { return Window.GetWindow(this); } }

        private void LoadAll()
        {
            DgUsers.ItemsSource = Queries.Users();
            DgTypes.ItemsSource = Queries.Types();
            _log = Queries.Log();
            ApplyLogFilter();
            LoadDb();
        }

        // ---------------------------------------------------------------- вкладки

        private void SwitchTab(int i)
        {
            var panels = new FrameworkElement[] { PnlUsers, PnlTypes, PnlLog, PnlDb };
            var tabs = new[] { TabUsers, TabTypes, TabLog, TabDb };
            for (int k = 0; k < panels.Length; k++)
            {
                panels[k].Visibility = k == i ? Visibility.Visible : Visibility.Collapsed;
                tabs[k].Tag = k == i ? "active" : null;
            }
            Anim.FadeSlideIn(panels[i], 30, 280);
        }

        private void TabUsers_Click(object sender, RoutedEventArgs e) { SwitchTab(0); }
        private void TabTypes_Click(object sender, RoutedEventArgs e) { SwitchTab(1); }
        private void TabLog_Click(object sender, RoutedEventArgs e) { SwitchTab(2); }
        private void TabDb_Click(object sender, RoutedEventArgs e) { SwitchTab(3); LoadDb(); }

        // ---------------------------------------------------------------- пользователи

        private static string PasswordRule(object v)
        {
            string p = (string)v;
            if (!p.Any(char.IsLetter) || !p.Any(char.IsDigit)) return "Пароль должен содержать буквы и цифры.";
            return null;
        }

        private UserRow SelUser()
        {
            var u = DgUsers.SelectedItem as UserRow;
            if (u == null) Ui.Info(Win, "Сначала выберите пользователя в таблице.");
            return u;
        }

        private int ActiveAdmins()
        {
            return Queries.Users().Count(u => u.RoleName == "Admin" && u.IsActive);
        }

        private void BtnUserAdd_Click(object sender, RoutedEventArgs e)
        {
            var fields = new List<FormField>
            {
                new FormField { Key = "Login", Label = "Логин", Required = true, MinLength = 3, MaxLength = 30,
                    Hint = "Латиница, цифры и . _ - ; начинается с буквы.",
                    Validate = v =>
                    {
                        string l = (string)v;
                        if (!LoginRx.IsMatch(l)) return "Недопустимый логин (3–30 символов, латиница/цифры, начинается с буквы).";
                        if (Db.Users.Rows.Cast<DataRow>().Any(r => string.Equals((string)r["Login"], l, StringComparison.OrdinalIgnoreCase)))
                            return "Пользователь с таким логином уже существует.";
                        return null;
                    } },
                new FormField { Key = "FullName", Label = "ФИО", Required = true, MinLength = 5, MaxLength = 60 },
                new FormField { Key = "Role", Label = "Роль", Kind = FieldKind.Combo, Required = true, Options = Queries.RoleOptions(), Value = 2 },
                new FormField { Key = "Pass", Label = "Пароль", Kind = FieldKind.Password, Required = true, MinLength = 6, MaxLength = 64, Validate = PasswordRule,
                    Hint = "Не менее 6 символов, буквы и цифры. В базе хранится только хэш." },
                new FormField { Key = "Pass2", Label = "Повтор пароля", Kind = FieldKind.Password, Required = true, MaxLength = 64 },
                new FormField { Key = "Active", Label = "Учётная запись активна", Kind = FieldKind.Check, Value = true }
            };
            var v2 = FormDialog.Show(Win, "Новый пользователь", null, fields,
                v => (string)v["Pass"] != (string)v["Pass2"] ? "Пароли не совпадают." : null, "Создать");
            if (v2 == null) return;

            var r2 = Db.Users.NewRow();
            r2["Id"] = Db.NextId(Db.Users);
            r2["Login"] = v2["Login"];
            r2["PasswordHash"] = PasswordHasher.Hash((string)v2["Pass"]);
            r2["FullName"] = v2["FullName"];
            r2["RoleId"] = (int)v2["Role"];
            r2["IsActive"] = (bool)v2["Active"];
            r2["CreatedAt"] = DateTime.Now;
            string err;
            if (!Db.TryAdd(Db.Users, r2, out err)) { Ui.Error(Win, err); return; }
            Db.Log("Создание пользователя", (string)v2["Login"]);
            LoadAll(); _shell.RefreshStatus();
        }

        private void BtnUserEdit_Click(object sender, RoutedEventArgs e)
        {
            var u = SelUser();
            if (u == null) return;
            var fields = new List<FormField>
            {
                new FormField { Key = "Login", Label = "Логин", Value = u.Login, ReadOnly = true },
                new FormField { Key = "FullName", Label = "ФИО", Required = true, MinLength = 5, MaxLength = 60, Value = u.FullName },
                new FormField { Key = "Role", Label = "Роль", Kind = FieldKind.Combo, Required = true, Options = Queries.RoleOptions(),
                    Value = (int)Db.Users.Rows.Find(u.Id)["RoleId"] },
                new FormField { Key = "Active", Label = "Учётная запись активна", Kind = FieldKind.Check, Value = u.IsActive }
            };
            var v = FormDialog.Show(Win, "Изменение пользователя", u.Login, fields, x =>
            {
                string newRole = (string)Db.Roles.Rows.Find((int)x["Role"])["Name"];
                bool demote = u.RoleName == "Admin" && (newRole != "Admin" || !(bool)x["Active"]);
                if (demote && u.Id == Session.UserId) return "Нельзя лишить прав или заблокировать самого себя.";
                if (demote && u.IsActive && ActiveAdmins() <= 1) return "В системе должен остаться хотя бы один активный администратор.";
                return null;
            });
            if (v == null) return;
            string err;
            bool ok = Db.TryUpdate(Db.Users.Rows.Find(u.Id), r =>
            {
                r["FullName"] = v["FullName"]; r["RoleId"] = (int)v["Role"]; r["IsActive"] = (bool)v["Active"];
            }, out err);
            if (!ok) { Ui.Error(Win, err); return; }
            Db.Log("Изменение пользователя", u.Login);
            LoadAll();
        }

        private void BtnUserPass_Click(object sender, RoutedEventArgs e)
        {
            var u = SelUser();
            if (u == null) return;
            var fields = new List<FormField>
            {
                new FormField { Key = "Pass", Label = "Новый пароль", Kind = FieldKind.Password, Required = true, MinLength = 6, MaxLength = 64, Validate = PasswordRule },
                new FormField { Key = "Pass2", Label = "Повтор пароля", Kind = FieldKind.Password, Required = true, MaxLength = 64 }
            };
            var v = FormDialog.Show(Win, "Смена пароля", u.Login, fields, x => (string)x["Pass"] != (string)x["Pass2"] ? "Пароли не совпадают." : null);
            if (v == null) return;
            string err;
            if (!Db.TryUpdate(Db.Users.Rows.Find(u.Id), r => r["PasswordHash"] = PasswordHasher.Hash((string)v["Pass"]), out err)) { Ui.Error(Win, err); return; }
            Db.Log("Смена пароля", u.Login);
            Ui.Info(Win, "Пароль пользователя «" + u.Login + "» изменён.");
        }

        private void BtnUserToggle_Click(object sender, RoutedEventArgs e)
        {
            var u = SelUser();
            if (u == null) return;
            if (u.Id == Session.UserId) { Ui.Error(Win, "Нельзя заблокировать самого себя."); return; }
            if (u.IsActive && u.RoleName == "Admin" && ActiveAdmins() <= 1) { Ui.Error(Win, "Нельзя заблокировать последнего администратора."); return; }
            string err;
            if (!Db.TryUpdate(Db.Users.Rows.Find(u.Id), r => r["IsActive"] = !u.IsActive, out err)) { Ui.Error(Win, err); return; }
            Db.Log(u.IsActive ? "Блокировка пользователя" : "Разблокировка пользователя", u.Login);
            LoadAll();
        }

        private void BtnUserDelete_Click(object sender, RoutedEventArgs e)
        {
            var u = SelUser();
            if (u == null) return;
            if (u.Id == Session.UserId) { Ui.Error(Win, "Нельзя удалить самого себя."); return; }
            if (u.RoleName == "Admin" && u.IsActive && ActiveAdmins() <= 1) { Ui.Error(Win, "Нельзя удалить последнего администратора."); return; }
            if (!Ui.Confirm(Win, "Удалить пользователя «" + u.Login + "» (" + u.FullName + ")?\nДействие необратимо.", "Подтверждение удаления")) return;
            string err;
            if (Db.TryDelete(Db.Users.Rows.Find(u.Id), out err))
            {
                Db.Log("Удаление пользователя", u.Login);
                LoadAll(); _shell.RefreshStatus();
            }
            else Ui.Error(Win, err, "Ошибка целостности данных");
        }

        // ---------------------------------------------------------------- справочник эффектов

        private List<FormField> TypeFields(EffectTypeRow t)
        {
            return new List<FormField>
            {
                new FormField { Key = "Name", Label = "Название эффекта", Required = true, MaxLength = 40, Value = t != null ? t.Name : "",
                    Validate = v =>
                    {
                        string n = (string)v;
                        bool dup = Db.EffectTypes.Rows.Cast<DataRow>().Any(r => (t == null || (int)r["Id"] != t.Id)
                                    && string.Equals((string)r["Name"], n, StringComparison.CurrentCultureIgnoreCase));
                        return dup ? "Такой эффект уже есть в справочнике." : null;
                    } },
                new FormField { Key = "Category", Label = "Категория", Kind = FieldKind.Combo, Required = true,
                    Options = Categories.Select(c => new Option(c, c)).ToList(), Value = t != null ? t.Category : Categories[0] },
                new FormField { Key = "Params", Label = "Параметры по умолчанию", MaxLength = 80, Value = t != null ? t.DefaultParams : "" }
            };
        }

        private void BtnTypeAdd_Click(object sender, RoutedEventArgs e)
        {
            var v = FormDialog.Show(Win, "Новый тип эффекта", null, TypeFields(null), null, "Добавить");
            if (v == null) return;
            var r = Db.EffectTypes.NewRow();
            r["Id"] = Db.NextId(Db.EffectTypes);
            r["Name"] = v["Name"]; r["Category"] = v["Category"]; r["DefaultParams"] = v["Params"];
            string err;
            if (!Db.TryAdd(Db.EffectTypes, r, out err)) { Ui.Error(Win, err); return; }
            Db.Log("Добавление типа эффекта", (string)v["Name"]);
            LoadAll(); _shell.RefreshStatus();
        }

        private EffectTypeRow SelType()
        {
            var t = DgTypes.SelectedItem as EffectTypeRow;
            if (t == null) Ui.Info(Win, "Сначала выберите эффект в таблице.");
            return t;
        }

        private void BtnTypeEdit_Click(object sender, RoutedEventArgs e)
        {
            var t = SelType();
            if (t == null) return;
            var v = FormDialog.Show(Win, "Изменение типа эффекта", "ID " + t.Id, TypeFields(t));
            if (v == null) return;
            string err;
            if (!Db.TryUpdate(Db.EffectTypes.Rows.Find(t.Id), r => { r["Name"] = v["Name"]; r["Category"] = v["Category"]; r["DefaultParams"] = v["Params"]; }, out err))
            { Ui.Error(Win, err); return; }
            Db.Log("Изменение типа эффекта", (string)v["Name"]);
            LoadAll();
        }

        private void BtnTypeDelete_Click(object sender, RoutedEventArgs e)
        {
            var t = SelType();
            if (t == null) return;
            if (!Ui.Confirm(Win, "Удалить тип эффекта «" + t.Name + "» из справочника?", "Подтверждение удаления")) return;
            string err;
            if (Db.TryDelete(Db.EffectTypes.Rows.Find(t.Id), out err))
            {
                Db.Log("Удаление типа эффекта", t.Name);
                LoadAll(); _shell.RefreshStatus();
            }
            else Ui.Error(Win, err, "Ошибка целостности данных");
        }

        // ---------------------------------------------------------------- журнал

        private IEnumerable<LogRow> FilteredLog()
        {
            string t = TxtLogFilter.Text.Trim();
            if (t.Length == 0) return _log;
            return _log.Where(l => (l.Action ?? "").IndexOf(t, StringComparison.CurrentCultureIgnoreCase) >= 0
                                || (l.Details ?? "").IndexOf(t, StringComparison.CurrentCultureIgnoreCase) >= 0
                                || (l.UserLogin ?? "").IndexOf(t, StringComparison.CurrentCultureIgnoreCase) >= 0);
        }

        private void ApplyLogFilter()
        {
            var list = FilteredLog().ToList();
            DgLog.ItemsSource = list;
            TxtLogCount.Text = "Записей: " + list.Count + " из " + _log.Count;
        }

        private void TxtLogFilter_TextChanged(object sender, TextChangedEventArgs e) { ApplyLogFilter(); }

        private void BtnLogSave_Click(object sender, RoutedEventArgs e)
        {
            var rows = FilteredLog().ToList();
            if (rows.Count == 0) { Ui.Info(Win, "Нет записей для сохранения."); return; }
            string path = Ui.SaveFile(Win, "Журнал_действий_" + DateTime.Now.ToString("yyyyMMdd") + ".csv", "CSV (*.csv)|*.csv");
            if (path == null) return;
            var dt = new DataTable();
            dt.Columns.Add("Время"); dt.Columns.Add("Пользователь"); dt.Columns.Add("Действие"); dt.Columns.Add("Подробности");
            foreach (var l in rows) dt.Rows.Add(l.At.ToString("dd.MM.yyyy HH:mm:ss"), l.UserLogin, l.Action, l.Details);
            try { CsvExporter.Save(dt, path); Ui.Info(Win, "Журнал сохранён:\n" + path); }
            catch (Exception ex) { Ui.Error(Win, "Не удалось сохранить файл:\n" + ex.Message); }
        }

        // ---------------------------------------------------------------- база данных

        private void LoadDb()
        {
            TxtDbPath.Text = Db.FilePath;
            DgTables.ItemsSource = Db.Ds.Tables.Cast<DataTable>().Select(t => new TableInfo { Name = t.TableName, Rows = t.Rows.Count }).ToList();
            DgBackups.ItemsSource = Db.BackupFiles().Select(f =>
            {
                var fi = new FileInfo(f);
                return new BackupInfo { FileName = fi.Name, SizeKb = Math.Max(1, fi.Length / 1024), Created = fi.LastWriteTime, Path = f };
            }).ToList();
        }

        private void BtnBackup_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string p = Db.Backup();
                Ui.Info(Win, "Резервная копия создана:\n" + p);
                _log = Queries.Log(); ApplyLogFilter(); LoadDb();
            }
            catch (Exception ex) { Ui.Error(Win, "Не удалось создать копию:\n" + ex.Message); }
        }

        private void RestoreFrom(string path)
        {
            if (!Ui.Confirm(Win, "Восстановить базу из файла\n" + Path.GetFileName(path) + "?\nТекущие данные будут заменены.", "Восстановление БД")) return;
            try { Db.Restore(path); }
            catch (Exception ex)
            {
                Ui.Error(Win, "Файл повреждён или не является резервной копией этой программы. База не изменена.\n\n" + ex.Message);
                return;
            }
            AfterDbReplaced("База восстановлена из резервной копии.");
        }

        private void AfterDbReplaced(string message)
        {
            if (Db.Users.Rows.Find(Session.UserId) == null)
            {
                Ui.Info(Win, message + "\nВаша учётная запись в этой копии отсутствует — выполните вход заново.");
                _shell.Logout();
                return;
            }
            Ui.Info(Win, message);
            LoadAll();
            _shell.RefreshStatus();
        }

        private void BtnRestoreSel_Click(object sender, RoutedEventArgs e)
        {
            var b = DgBackups.SelectedItem as BackupInfo;
            if (b == null) { Ui.Info(Win, "Выберите резервную копию в списке справа."); return; }
            RestoreFrom(b.Path);
        }

        private void BtnRestoreFile_Click(object sender, RoutedEventArgs e)
        {
            string p = Ui.OpenFile(Win, "Резервная копия (*.xml)|*.xml", Db.BackupDir);
            if (p != null) RestoreFrom(p);
        }

        private void BtnReset_Click(object sender, RoutedEventArgs e)
        {
            if (!Ui.Confirm(Win, "Все данные будут заменены тестовым набором (пользователи, проекты, дорожки, эффекты).\nПродолжить?", "Сброс базы данных")) return;
            Db.ResetToSeed();
            Db.Log("Сброс БД к тестовым данным");
            AfterDbReplaced("База данных сброшена к тестовым данным.");
        }
    }
}
