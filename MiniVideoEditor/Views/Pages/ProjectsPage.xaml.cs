using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MiniVideoEditor.Data;
using MiniVideoEditor.Models;
using MiniVideoEditor.Services;

namespace MiniVideoEditor.Views.Pages
{
    public partial class ProjectsPage : UserControl
    {
        private readonly MainWindow _shell;
        private List<ProjectRow> _all = new List<ProjectRow>();
        private bool _ready;

        public ProjectsPage(MainWindow shell)
        {
            InitializeComponent();
            _shell = shell;

            CbStatus.Items.Add("Все статусы");
            foreach (var s in Labels.Statuses) CbStatus.Items.Add(s);
            CbStatus.SelectedIndex = 0;

            CbSort.Items.Add("Сначала новые");
            CbSort.Items.Add("Сначала старые");
            CbSort.Items.Add("По названию (А–Я)");
            CbSort.Items.Add("По длительности (убыв.)");
            CbSort.Items.Add("По числу эффектов (убыв.)");
            CbSort.SelectedIndex = 0;

            _ready = true;
            Reload();
        }

        private void Reload()
        {
            _all = Queries.Projects();
            Apply();
        }

        private void Apply()
        {
            if (!_ready) return;
            IEnumerable<ProjectRow> q = _all;

            string text = TxtFilter.Text.Trim();
            if (text.Length > 0)
                q = q.Where(p => p.Name.IndexOf(text, StringComparison.CurrentCultureIgnoreCase) >= 0
                              || p.Description.IndexOf(text, StringComparison.CurrentCultureIgnoreCase) >= 0
                              || p.Owner.IndexOf(text, StringComparison.CurrentCultureIgnoreCase) >= 0);

            if (CbStatus.SelectedIndex > 0)
            {
                string st = (string)CbStatus.SelectedItem;
                q = q.Where(p => p.Status == st);
            }

            switch (CbSort.SelectedIndex)
            {
                case 1: q = q.OrderBy(p => p.CreatedAt); break;
                case 2: q = q.OrderBy(p => p.Name); break;
                case 3: q = q.OrderByDescending(p => p.DurationSec); break;
                case 4: q = q.OrderByDescending(p => p.EffectsCount); break;
                default: q = q.OrderByDescending(p => p.CreatedAt); break;
            }

            var list = q.ToList();
            DgProjects.ItemsSource = list;
            TxtCount.Text = "Показано: " + list.Count + " из " + _all.Count;
        }

        private void Filter_Changed(object sender, EventArgs e) { Apply(); }

        // ---------------------------------------------------------------- форма проекта (используется и на других экранах)

        private static List<FormField> ProjectFields(ProjectRow p)
        {
            var fields = new List<FormField>
            {
                new FormField { Key = "Name", Label = "Название проекта", Required = true, MinLength = 3, MaxLength = 60, Value = p != null ? p.Name : "" },
                new FormField { Key = "Description", Label = "Описание", Kind = FieldKind.Multiline, Value = p != null ? p.Description : "" },
                new FormField { Key = "Status", Label = "Статус", Kind = FieldKind.Combo, Required = true,
                    Options = Labels.Statuses.Select(s => new Option(s, s)).ToList(), Value = p != null ? p.Status : Labels.Statuses[0] },
                new FormField { Key = "Resolution", Label = "Разрешение", Kind = FieldKind.Combo, Required = true,
                    Options = Labels.Resolutions.Select(s => new Option(s, s)).ToList(), Value = p != null ? p.Resolution : "1920x1080" },
                new FormField { Key = "Fps", Label = "Частота кадров, fps", Kind = FieldKind.Combo, Required = true,
                    Options = Labels.FpsList.Select(f => new Option(f, f.ToString())).ToList(), Value = p != null ? p.Fps : 30 }
            };
            if (Session.IsAdmin)
                fields.Add(new FormField { Key = "OwnerId", Label = "Владелец", Kind = FieldKind.Combo, Required = true,
                    Options = Queries.UserOptions(), Value = p != null ? p.OwnerId : Session.UserId });
            return fields;
        }

        private static Func<Dictionary<string, object>, string> NameCheck(int selfId)
        {
            return v =>
            {
                int owner = v.ContainsKey("OwnerId") ? (int)v["OwnerId"] : Session.UserId;
                string name = (string)v["Name"];
                bool dup = Db.Projects.Rows.Cast<DataRow>().Any(r => (int)r["Id"] != selfId && (int)r["OwnerId"] == owner
                              && string.Equals((string)r["Name"], name, StringComparison.CurrentCultureIgnoreCase));
                return dup ? "У этого владельца уже есть проект с таким названием." : null;
            };
        }

        /// <summary>Диалог создания проекта. Возвращает Id нового проекта или 0.</summary>
        public static int CreateProjectDialog(Window owner)
        {
            var v = FormDialog.Show(owner, "Новый проект", "Заполните параметры проекта", ProjectFields(null), NameCheck(0), "Создать");
            if (v == null) return 0;

            var r = Db.Projects.NewRow();
            int id = Db.NextId(Db.Projects);
            r["Id"] = id;
            r["Name"] = v["Name"];
            r["Description"] = v["Description"];
            r["Status"] = v["Status"];
            r["OwnerId"] = v.ContainsKey("OwnerId") ? (int)v["OwnerId"] : Session.UserId;
            r["Resolution"] = v["Resolution"];
            r["Fps"] = (int)v["Fps"];
            r["CreatedAt"] = DateTime.Now;
            string err;
            if (!Db.TryAdd(Db.Projects, r, out err)) { Ui.Error(owner, err); return 0; }
            Db.Log("Создание проекта", (string)v["Name"]);
            return id;
        }

        /// <summary>Диалог редактирования проекта. Возвращает true, если изменения сохранены.</summary>
        public static bool EditProjectDialog(Window owner, int projectId)
        {
            var p = Queries.Project(projectId);
            if (p == null) return false;
            var v = FormDialog.Show(owner, "Изменение проекта", "Проект №" + p.Id, ProjectFields(p), NameCheck(p.Id));
            if (v == null) return false;

            string err;
            bool ok = Db.TryUpdate(Db.Projects.Rows.Find(projectId), r =>
            {
                r["Name"] = v["Name"];
                r["Description"] = v["Description"];
                r["Status"] = v["Status"];
                r["Resolution"] = v["Resolution"];
                r["Fps"] = (int)v["Fps"];
                if (v.ContainsKey("OwnerId")) r["OwnerId"] = (int)v["OwnerId"];
            }, out err);
            if (!ok) { Ui.Error(owner, err); return false; }
            Db.Log("Изменение проекта", (string)v["Name"]);
            return true;
        }

        // ---------------------------------------------------------------- кнопки

        private ProjectRow Selected()
        {
            var p = DgProjects.SelectedItem as ProjectRow;
            if (p == null) Ui.Info(Window.GetWindow(this), "Сначала выберите проект в таблице.");
            return p;
        }

        private void BtnAdd_Click(object sender, RoutedEventArgs e)
        {
            int id = CreateProjectDialog(Window.GetWindow(this));
            if (id > 0) { Reload(); _shell.RefreshStatus(); }
        }

        private void BtnEdit_Click(object sender, RoutedEventArgs e)
        {
            var p = Selected();
            if (p == null) return;
            if (EditProjectDialog(Window.GetWindow(this), p.Id)) Reload();
        }

        private void BtnDelete_Click(object sender, RoutedEventArgs e)
        {
            var p = Selected();
            if (p == null) return;
            var win = Window.GetWindow(this);
            int exports = Db.Projects.Rows.Find(p.Id).GetChildRows("FK_Exports_Projects").Length;
            string msg = "Удалить проект «" + p.Name + "»?\n\nБудут также удалены: дорожек — " + p.TracksCount +
                         ", эффектов — " + p.EffectsCount + ", записей об экспорте — " + exports + ".\nДействие необратимо.";
            if (!Ui.Confirm(win, msg, "Подтверждение удаления")) return;

            string err;
            if (Db.TryDelete(Db.Projects.Rows.Find(p.Id), out err))
            {
                Db.Log("Удаление проекта", p.Name);
                Reload();
                _shell.RefreshStatus();
            }
            else Ui.Error(win, err, "Ошибка целостности данных");
        }

        private void BtnOpen_Click(object sender, RoutedEventArgs e)
        {
            var p = Selected();
            if (p != null) _shell.ShowEditor(p.Id);
        }

        private void DgProjects_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            var p = DgProjects.SelectedItem as ProjectRow;
            if (p != null) _shell.ShowEditor(p.Id);
        }
    }
}
