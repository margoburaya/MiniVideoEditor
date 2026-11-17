using System.Windows;
using MiniVideoEditor.Services;

namespace MiniVideoEditor.Views
{
    public partial class AboutWindow : Window
    {
        public AboutWindow()
        {
            InitializeComponent();
            TxtName.Text = AppInfo.Name + " v" + AppInfo.Version;
            TxtDeveloper.Text = "Разработчик: " + AppInfo.Developer;
            TxtGroup.Text = "Группа: " + AppInfo.Group;
            TxtTech.Text = "Технологии: " + AppInfo.Tech;
            Loaded += (s, e) => Anim.PopIn(Root);
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e) { Close(); }
    }
}
