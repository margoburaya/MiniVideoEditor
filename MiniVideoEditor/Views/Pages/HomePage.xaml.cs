using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MiniVideoEditor.Data;
using MiniVideoEditor.Models;
using MiniVideoEditor.Services;

namespace MiniVideoEditor.Views.Pages
{
    public partial class HomePage : UserControl
    {
        private readonly MainWindow _shell;

        public HomePage(MainWindow shell)
        {
            InitializeComponent();
            _shell = shell;
            TxtWelcome.Text = "Добро пожаловать, " + Session.FullName;
            TxtDate.Text = DateTime.Now.ToString("dddd, d MMMM yyyy") + "  ·  " + Session.RoleText +
                           (Session.IsAdmin ? " (видны все проекты)" : " (видны ваши проекты)");

            int p, t, e, x; double m;
            Queries.Totals(out p, out t, out e, out x, out m);
            Anim.CountUp(KpiProjects, p, "{0:0}");
            Anim.CountUp(KpiTracks, t, "{0:0}");
            Anim.CountUp(KpiEffects, e, "{0:0}");
            Anim.CountUp(KpiExports, x, "{0:0}");
            Anim.CountUp(KpiMinutes, m, "{0:0.0}");

            DgRecent.ItemsSource = Queries.Projects().Take(8).ToList();
        }

        private void OpenSelected()
        {
            var p = DgRecent.SelectedItem as ProjectRow;
            if (p == null) { Ui.Info(Window.GetWindow(this), "Выберите проект в списке."); return; }
            _shell.ShowEditor(p.Id);
        }

        private void BtnOpen_Click(object sender, RoutedEventArgs e) { OpenSelected(); }
        private void DgRecent_MouseDoubleClick(object sender, MouseButtonEventArgs e) { if (DgRecent.SelectedItem != null) OpenSelected(); }
        private void BtnAll_Click(object sender, RoutedEventArgs e) { _shell.ShowProjects(); }
        private void BtnReports_Click(object sender, RoutedEventArgs e) { _shell.ShowReports(); }

        private void BtnNew_Click(object sender, RoutedEventArgs e)
        {
            int id = ProjectsPage.CreateProjectDialog(_shell);
            if (id > 0) _shell.ShowEditor(id);
        }
    }
}
