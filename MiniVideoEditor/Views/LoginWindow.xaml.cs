using System;
using System.Linq;
using System.Data;
using System.Text.RegularExpressions;
using System.Windows;
using MiniVideoEditor.Data;
using MiniVideoEditor.Services;

namespace MiniVideoEditor.Views
{
    public partial class LoginWindow : Window
    {
        private static int _fails;
        private static DateTime _lockUntil = DateTime.MinValue;
        private static readonly Regex LoginRx = new Regex("^[A-Za-z0-9_.\\-]{1,30}$");
        private static string _dummyHash;

        public LoginWindow()
        {
            InitializeComponent();
            Loaded += (s, e) => { Anim.PopIn(Card, 450); TxtLogin.Focus(); };
        }

        private void ShowError(string text)
        {
            LblError.Text = text;
            LblError.Visibility = Visibility.Visible;
            Anim.Shake(Card);
        }

        private void BtnLogin_Click(object sender, RoutedEventArgs e)
        {
            LblError.Visibility = Visibility.Collapsed;

            if (DateTime.Now < _lockUntil)
            {
                ShowError("Слишком много неудачных попыток. Повторите через " + (int)Math.Ceiling((_lockUntil - DateTime.Now).TotalSeconds) + " с.");
                return;
            }

            string login = TxtLogin.Text.Trim();
            string pass = TxtPassword.Password;

            if (login.Length == 0 || pass.Length == 0) { ShowError("Введите логин и пароль."); return; }
            if (!LoginRx.IsMatch(login)) { ShowError("Логин: только латиница, цифры и символы . _ - (до 30 символов)."); return; }

            DataRow user = Db.Users.Rows.Cast<DataRow>()
                .FirstOrDefault(r => string.Equals((string)r["Login"], login, StringComparison.OrdinalIgnoreCase));

            // хэш считается всегда — время ответа не выдаёт, существует ли такой логин
            if (_dummyHash == null) _dummyHash = PasswordHasher.Hash("dummy");
            bool passOk = PasswordHasher.Verify(pass, user != null ? (string)user["PasswordHash"] : _dummyHash);

            if (user == null || !passOk)
            {
                Db.Log("Неудачная попытка входа", "логин: " + login);
                if (++_fails >= 5) { _lockUntil = DateTime.Now.AddSeconds(30); _fails = 0; ShowError("Превышено число попыток. Вход заблокирован на 30 секунд."); }
                else ShowError("Неверный логин или пароль.");
                TxtPassword.Clear();
                return;
            }

            if (!(bool)user["IsActive"])
            {
                Db.Log("Вход заблокированного пользователя", "логин: " + login);
                ShowError("Учётная запись заблокирована администратором.");
                return;
            }

            _fails = 0;
            Session.Start(user);
            Db.Log("Вход в систему");
            BtnLogin.IsEnabled = false;
            // переход между окнами: плавное затухание окна входа, затем открывается главное окно
            Anim.FadeOut(Root, () =>
            {
                var main = new MainWindow();
                main.Show();
                Close();
            });
        }

        private void BtnAbout_Click(object sender, RoutedEventArgs e)
        {
            new AboutWindow { Owner = this }.ShowDialog();
        }
    }
}
