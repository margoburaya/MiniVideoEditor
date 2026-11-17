using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using MiniVideoEditor.Data;
using MiniVideoEditor.Models;
using MiniVideoEditor.Services;

namespace MiniVideoEditor.Views.Pages
{
    /// <summary>Отчёты: просмотр, фильтрация, сортировка и вывод в файл CSV.</summary>
    public partial class ReportsPage : UserControl
    {
        private readonly MainWindow _shell;
        private DataTable _dt;
        private readonly bool _ready;

        public ReportsPage(MainWindow shell)
        {
            InitializeComponent();
            _shell = shell;

            CbReport.Items.Add("Список проектов");
            CbReport.Items.Add("Эффекты проекта");
            CbReport.Items.Add("История экспорта");
            if (Session.IsAdmin) CbReport.Items.Add("Журнал действий");

            CbProject.DisplayMemberPath = "Text";
            CbProject.SelectedValuePath = "Key";
            CbProject.ItemsSource = Queries.Projects().Select(p => new Option(p.Id, p.Name)).ToList();
            if (CbProject.Items.Count > 0) CbProject.SelectedIndex = 0;

            _ready = true;
            CbReport.SelectedIndex = 0;
        }

        private Window Win { get { return Window.GetWindow(this); } }

        private void Build()
        {
            if (!_ready) return;
            PnlProject.Visibility = CbReport.SelectedIndex == 1 ? Visibility.Visible : Visibility.Collapsed;
            switch (CbReport.SelectedIndex)
            {
                case 1:
                    _dt = CbProject.SelectedValue == null ? new DataTable() : Queries.ReportEffects((int)CbProject.SelectedValue);
                    break;
                case 2: _dt = Queries.ReportExports(); break;
                case 3: _dt = Queries.ReportLog(); break;
                default: _dt = Queries.ReportProjects(); break;
            }

            // столбцы создаются по индексу, чтобы названия с запятыми/скобками не ломали привязку
            DgReport.Columns.Clear();
            for (int i = 0; i < _dt.Columns.Count; i++)
            {
                var c = _dt.Columns[i];
                DgReport.Columns.Add(new DataGridTextColumn
                {
                    Header = c.ColumnName,
                    Binding = new Binding("[" + i + "]"),
                    SortMemberPath = c.ColumnName,
                    Width = new DataGridLength(1, DataGridLengthUnitType.Star)
                });
            }
            DgReport.ItemsSource = _dt.DefaultView;
            ApplyFilter();
        }

        private static string Esc(string s)
        {
            return s.Replace("'", "''").Replace("[", "[[]").Replace("%", "[%]").Replace("*", "[*]");
        }

        private void ApplyFilter()
        {
            if (_dt == null) return;
            string t = TxtFilter.Text.Trim();
            try
            {
                if (t.Length == 0) _dt.DefaultView.RowFilter = "";
                else
                {
                    string like = Esc(t);
                    _dt.DefaultView.RowFilter = string.Join(" OR ", _dt.Columns.Cast<DataColumn>()
                        .Select(c => "Convert([" + c.ColumnName + "], 'System.String') LIKE '%" + like + "%'"));
                }
            }
            catch (Exception) { _dt.DefaultView.RowFilter = ""; }
            TxtCount.Text = "Строк: " + _dt.DefaultView.Count + " из " + _dt.Rows.Count;
        }

        private void CbReport_SelectionChanged(object sender, SelectionChangedEventArgs e) { Build(); }
        private void CbProject_SelectionChanged(object sender, SelectionChangedEventArgs e) { if (CbReport.SelectedIndex == 1) Build(); }
        private void TxtFilter_TextChanged(object sender, TextChangedEventArgs e) { ApplyFilter(); }
        private void BtnRefresh_Click(object sender, RoutedEventArgs e) { Build(); }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            if (_dt == null || _dt.DefaultView.Count == 0) { Ui.Info(Win, "В отчёте нет строк для сохранения."); return; }
            string name = "Отчёт_" + Ui.SafeFileName((string)CbReport.SelectedItem).Replace(' ', '_') + "_" + DateTime.Now.ToString("yyyyMMdd") + ".csv";
            string path = Ui.SaveFile(Win, name, "CSV (*.csv)|*.csv");
            if (path == null) return;
            try
            {
                CsvExporter.Save(_dt.DefaultView.ToTable(), path);
                Db.Log("Сохранение отчёта", (string)CbReport.SelectedItem + " → " + System.IO.Path.GetFileName(path));
                Ui.Info(Win, "Отчёт сохранён:\n" + path);
            }
            catch (Exception ex) { Ui.Error(Win, "Не удалось сохранить файл:\n" + ex.Message); }
        }
    }
}
