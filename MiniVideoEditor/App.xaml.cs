using System;
using System.Windows;
using MiniVideoEditor.Data;

namespace MiniVideoEditor
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            DispatcherUnhandledException += (s, ex) =>
            {
                MessageBox.Show("Произошла непредвиденная ошибка:\n" + ex.Exception.Message, AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Error);
                ex.Handled = true;
            };
            try { Db.Init(); }
            catch (Exception ex)
            {
                MessageBox.Show("Не удалось открыть базу данных:\n" + ex.Message, AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Error);
                Shutdown(1);
                return;
            }
            base.OnStartup(e);   // создаёт окно входа (StartupUri)
        }
    }
}
