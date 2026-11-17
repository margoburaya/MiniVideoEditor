using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MiniVideoEditor.Data;
using MiniVideoEditor.Models;
using MiniVideoEditor.Services;

namespace MiniVideoEditor.Views.Pages
{
    public partial class SearchPage : UserControl
    {
        private readonly MainWindow _shell;
        private readonly string _query;
        private readonly List<SearchHit> _hits;
        private readonly bool _ready;

        public SearchPage(MainWindow shell, string query)
        {
            InitializeComponent();
            _shell = shell;
            _query = query;
            _hits = Queries.Search(query);
            Db.Log("Поиск", query);

            CbKind.Items.Add("Все результаты");
            foreach (var k in new[] { "Проект", "Дорожка", "Эффект", "Тип эффекта", "Пользователь" })
                if (_hits.Any(h => h.Kind == k)) CbKind.Items.Add(k);
            _ready = true;
            CbKind.SelectedIndex = 0;
        }

        private void Apply()
        {
            if (!_ready) return;
            IEnumerable<SearchHit> q = _hits;
            if (CbKind.SelectedIndex > 0) { string k = (string)CbKind.SelectedItem; q = q.Where(h => h.Kind == k); }
            var list = q.ToList();
            DgHits.ItemsSource = list;
            TxtSummary.Text = "Запрос «" + _query + "»: найдено " + _hits.Count + ", показано " + list.Count;
        }

        private void CbKind_SelectionChanged(object sender, SelectionChangedEventArgs e) { Apply(); }

        private void OpenSelected()
        {
            var h = DgHits.SelectedItem as SearchHit;
            if (h == null) { Ui.Info(Window.GetWindow(this), "Выберите результат в таблице."); return; }
            if (h.ProjectId > 0) _shell.ShowEditor(h.ProjectId);
            else if (Session.IsAdmin) _shell.ShowAdmin();
            else Ui.Info(Window.GetWindow(this), "Это справочная запись, она не относится к конкретному проекту.");
        }

        private void BtnOpen_Click(object sender, RoutedEventArgs e) { OpenSelected(); }
        private void DgHits_MouseDoubleClick(object sender, MouseButtonEventArgs e) { if (DgHits.SelectedItem != null) OpenSelected(); }
    }
}
