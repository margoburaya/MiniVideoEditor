using System.Windows;
using Microsoft.Win32;

namespace MiniVideoEditor.Services
{
    public static class Ui
    {
        public static bool Confirm(Window owner, string text, string title = "Подтверждение")
        {
            return MessageBox.Show(owner, text, title, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;
        }

        public static void Info(Window owner, string text, string title = AppInfo.Name)
        {
            MessageBox.Show(owner, text, title, MessageBoxButton.OK, MessageBoxImage.Information);
        }

        public static void Error(Window owner, string text, string title = "Ошибка")
        {
            MessageBox.Show(owner, text, title, MessageBoxButton.OK, MessageBoxImage.Error);
        }

        public static string SaveFile(Window owner, string fileName, string filter)
        {
            var dlg = new SaveFileDialog { FileName = fileName, Filter = filter, OverwritePrompt = true };
            return dlg.ShowDialog(owner) == true ? dlg.FileName : null;
        }

        public static string OpenFile(Window owner, string filter, string initialDir)
        {
            var dlg = new OpenFileDialog { Filter = filter, InitialDirectory = initialDir, CheckFileExists = true };
            return dlg.ShowDialog(owner) == true ? dlg.FileName : null;
        }

        public static string SafeFileName(string s)
        {
            foreach (char c in System.IO.Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return s.Trim();
        }
    }
}
