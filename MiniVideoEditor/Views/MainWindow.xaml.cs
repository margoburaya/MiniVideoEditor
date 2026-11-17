using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MiniVideoEditor.Data;
using MiniVideoEditor.Services;
using MiniVideoEditor.Views.Pages;

namespace MiniVideoEditor.Views
{
    /// <summary>Крошка навигации: подпись и действие перехода (null — текущий экран).</summary>
    public class Crumb
    {
        public string Title;
        public Action Go;
        public Crumb(string title, Action go = null) { Title = title; Go = go; }
    }

    /// <summary>Главное окно: шапка, навигация, «хлебные крошки», сквозной поиск, подвал и область экранов.</summary>
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
            TxtUser.Text = Session.FullName;
            TxtRole.Text = Session.RoleText + " · " + Session.Login;
            NavAdmin.Visibility = Session.IsAdmin ? Visibility.Visible : Visibility.Collapsed;
            TxtFooter.Text = "© " + AppInfo.Year + " " + AppInfo.Name + " v" + AppInfo.Version +
                             "  ·  Разработчик: " + AppInfo.Developer + ", группа " + AppInfo.Group;
            Loaded += (s, e) => Anim.FadeSlideIn(Shell, 0, 500);
            ShowHome();
        }

        // ---------------------------------------------------------------- навигация

        private void Go(UserControl page, string section, params Crumb[] crumbs)
        {
            Host.Content = page;
            Anim.FadeSlideIn(page, 50, 380);                     // анимированный переход между экранами
            foreach (var b in new[] { NavHome, NavProjects, NavReports, NavAdmin })
                b.Tag = null;
            Button active = section == "home" ? NavHome : section == "projects" ? NavProjects : section == "reports" ? NavReports : section == "admin" ? NavAdmin : null;
            if (active != null) active.Tag = "active";
            BuildCrumbs(crumbs);
            RefreshStatus();
        }

        private void BuildCrumbs(Crumb[] crumbs)
        {
            Crumbs.Children.Clear();
            for (int i = 0; i < crumbs.Length; i++)
            {
                if (i > 0)
                    Crumbs.Children.Add(new TextBlock { Text = "  ›  ", Foreground = (System.Windows.Media.Brush)FindResource("MutedBrush"), VerticalAlignment = VerticalAlignment.Center });
                var c = crumbs[i];
                if (c.Go != null && i < crumbs.Length - 1)
                {
                    var act = c.Go;
                    var btn = new Button { Content = c.Title, Style = (Style)FindResource("LinkButton") };
                    btn.Click += (s, e) => act();
                    Crumbs.Children.Add(btn);
                }
                else
                {
                    Crumbs.Children.Add(new TextBlock { Text = c.Title, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
                }
            }
        }

        public void RefreshStatus()
        {
            int n = Db.Ds.Tables.Cast<System.Data.DataTable>().Sum(t => t.Rows.Count);
            TxtStatus.Text = "БД: " + Db.Ds.Tables.Count + " таблиц, " + n + " записей";
        }

        public void ShowHome() { Go(new HomePage(this), "home", new Crumb("Главная")); }

        public void ShowProjects() { Go(new ProjectsPage(this), "projects", new Crumb("Главная", ShowHome), new Crumb("Проекты")); }

        public void ShowEditor(int projectId)
        {
            var p = Queries.Project(projectId);
            if (p == null || (!Session.IsAdmin && p.OwnerId != Session.UserId))
            {
                Ui.Error(this, "Проект не найден или у вас нет прав на его просмотр.");
                return;
            }
            Go(new EditorPage(this, projectId), "projects",
                new Crumb("Главная", ShowHome), new Crumb("Проекты", ShowProjects), new Crumb("Проект: " + p.Name));
        }

        public void ShowReports() { Go(new ReportsPage(this), "reports", new Crumb("Главная", ShowHome), new Crumb("Отчёты")); }

        public void ShowAdmin()
        {
            if (!Session.IsAdmin) { Ui.Error(this, "Раздел доступен только администратору."); return; }
            Go(new AdminPage(this), "admin", new Crumb("Главная", ShowHome), new Crumb("Администрирование"));
        }

        public void ShowSearch(string query)
        {
            TxtSearch.Text = query;
            Go(new SearchPage(this, query), null, new Crumb("Главная", ShowHome), new Crumb("Поиск: «" + query + "»"));
        }

        public void Logout()
        {
            Db.Log("Выход из системы");
            Session.End();
            var login = new LoginWindow();
            login.Show();
            Close();
        }

        // ---------------------------------------------------------------- обработчики

        private void NavHome_Click(object sender, RoutedEventArgs e) { ShowHome(); }
        private void NavProjects_Click(object sender, RoutedEventArgs e) { ShowProjects(); }
        private void NavReports_Click(object sender, RoutedEventArgs e) { ShowReports(); }
        private void NavAdmin_Click(object sender, RoutedEventArgs e) { ShowAdmin(); }

        private void DoSearch()
        {
            string q = TxtSearch.Text.Trim();
            if (q.Length == 0) { Ui.Info(this, "Введите текст для поиска."); return; }
            ShowSearch(q);
        }

        private void BtnSearch_Click(object sender, RoutedEventArgs e) { DoSearch(); }
        private void TxtSearch_KeyDown(object sender, KeyEventArgs e) { if (e.Key == Key.Enter) DoSearch(); }

        private void BtnAbout_Click(object sender, RoutedEventArgs e) { new AboutWindow { Owner = this }.ShowDialog(); }

        private void BtnLogout_Click(object sender, RoutedEventArgs e)
        {
            if (Ui.Confirm(this, "Выйти из системы?", "Выход")) Logout();
        }
    }
}
