using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using MiniVideoEditor.Models;
using MiniVideoEditor.Services;

namespace MiniVideoEditor.Views
{
    public enum FieldKind { Text, Multiline, Integer, Number, Combo, Password, Check }

    /// <summary>Описание поля универсальной формы ввода/редактирования.</summary>
    public class FormField
    {
        public string Key { get; set; }
        public string Label { get; set; }
        public FieldKind Kind { get; set; }
        public object Value { get; set; }
        public bool Required { get; set; }
        public double Min { get; set; } = double.MinValue;
        public double Max { get; set; } = double.MaxValue;
        public int MinLength { get; set; }
        public int MaxLength { get; set; } = 100;
        public List<Option> Options { get; set; }
        public string Hint { get; set; }
        public bool ReadOnly { get; set; }
        /// <summary>Дополнительная проверка значения: вернуть текст ошибки или null.</summary>
        public Func<object, string> Validate { get; set; }

        internal FrameworkElement Control;
        internal TextBlock Error;
    }

    public partial class FormDialog : Window
    {
        private readonly List<FormField> _fields;
        private readonly Func<Dictionary<string, object>, string> _cross;
        private Dictionary<string, object> _result;

        private FormDialog(string title, string subtitle, List<FormField> fields, string okText, Func<Dictionary<string, object>, string> cross)
        {
            InitializeComponent();
            Title = title;
            TxtTitle.Text = title;
            TxtSub.Text = subtitle ?? "";
            TxtSub.Visibility = string.IsNullOrEmpty(subtitle) ? Visibility.Collapsed : Visibility.Visible;
            BtnOk.Content = okText;
            _fields = fields;
            _cross = cross;
            BuildFields();
            Loaded += (s, e) =>
            {
                Anim.PopIn(Root);
                if (_fields.Count > 0 && _fields[0].Control != null) _fields[0].Control.Focus();
            };
        }

        /// <summary>Показывает форму. Возвращает словарь значений или null, если пользователь отменил ввод.</summary>
        public static Dictionary<string, object> Show(Window owner, string title, string subtitle, List<FormField> fields,
            Func<Dictionary<string, object>, string> crossCheck = null, string okText = "Сохранить")
        {
            var dlg = new FormDialog(title, subtitle, fields, okText, crossCheck) { Owner = owner };
            return dlg.ShowDialog() == true ? dlg._result : null;
        }

        private void BuildFields()
        {
            foreach (var f in _fields)
            {
                if (f.Kind != FieldKind.Check)
                {
                    FieldsPanel.Children.Add(new TextBlock
                    {
                        Text = f.Label + (f.Required ? " *" : ""),
                        Foreground = (System.Windows.Media.Brush)FindResource("MutedBrush"),
                        Margin = new Thickness(0, 8, 0, 4)
                    });
                }

                switch (f.Kind)
                {
                    case FieldKind.Password:
                        f.Control = new PasswordBox { MaxLength = f.MaxLength };
                        break;
                    case FieldKind.Combo:
                        var cb = new ComboBox { ItemsSource = f.Options, DisplayMemberPath = "Text", SelectedValuePath = "Key", IsEnabled = !f.ReadOnly };
                        if (f.Value != null) cb.SelectedValue = f.Value;
                        else if (f.Options != null && f.Options.Count > 0) cb.SelectedIndex = 0;
                        f.Control = cb;
                        break;
                    case FieldKind.Check:
                        f.Control = new CheckBox { Content = f.Label, IsChecked = f.Value is bool && (bool)f.Value, Margin = new Thickness(0, 12, 0, 0) };
                        break;
                    default:
                        var tb = new TextBox
                        {
                            Text = FormatValue(f),
                            MaxLength = f.Kind == FieldKind.Multiline ? 400 : f.MaxLength,
                            IsReadOnly = f.ReadOnly
                        };
                        if (f.Kind == FieldKind.Multiline)
                        {
                            tb.AcceptsReturn = true; tb.TextWrapping = TextWrapping.Wrap; tb.Height = 80;
                            tb.VerticalContentAlignment = VerticalAlignment.Top;
                            tb.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
                        }
                        f.Control = tb;
                        break;
                }
                FieldsPanel.Children.Add(f.Control);

                if (!string.IsNullOrEmpty(f.Hint))
                    FieldsPanel.Children.Add(new TextBlock { Text = f.Hint, Style = (Style)FindResource("Muted"), Margin = new Thickness(0, 3, 0, 0), TextWrapping = TextWrapping.Wrap });

                f.Error = new TextBlock
                {
                    Foreground = (System.Windows.Media.Brush)FindResource("DangerBrush"),
                    FontSize = 12, Margin = new Thickness(0, 3, 0, 0), TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed
                };
                FieldsPanel.Children.Add(f.Error);
            }
        }

        private static string FormatValue(FormField f)
        {
            if (f.Value == null) return "";
            if (f.Value is double) return ((double)f.Value).ToString("0.##", CultureInfo.CurrentCulture);
            return Convert.ToString(f.Value, CultureInfo.CurrentCulture);
        }

        public static bool TryParseDouble(string s, out double d)
        {
            s = (s ?? "").Trim().Replace(',', '.');
            return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out d) && !double.IsNaN(d) && !double.IsInfinity(d);
        }

        /// <summary>Проверка одного поля. Возвращает ошибку (или null) и разобранное значение.</summary>
        private string Check(FormField f, out object value)
        {
            value = null;
            switch (f.Kind)
            {
                case FieldKind.Check:
                    value = ((CheckBox)f.Control).IsChecked == true;
                    return f.Validate != null ? f.Validate(value) : null;

                case FieldKind.Combo:
                    value = ((ComboBox)f.Control).SelectedValue;
                    if (value == null && f.Required) return "Выберите значение из списка.";
                    return f.Validate != null ? f.Validate(value) : null;

                case FieldKind.Password:
                    string pw = ((PasswordBox)f.Control).Password;
                    value = pw;
                    if (pw.Length == 0) return f.Required ? "Поле обязательно для заполнения." : null;
                    if (pw.Length < f.MinLength) return "Минимальная длина — " + f.MinLength + " символов.";
                    return f.Validate != null ? f.Validate(pw) : null;
            }

            string text = ((TextBox)f.Control).Text.Trim();
            if (text.Length == 0)
            {
                value = f.Kind == FieldKind.Integer ? (object)0 : f.Kind == FieldKind.Number ? (object)0.0 : "";
                return f.Required ? "Поле обязательно для заполнения." : (f.Validate != null && f.Kind != FieldKind.Text && f.Kind != FieldKind.Multiline ? f.Validate(value) : null);
            }

            if (f.Kind == FieldKind.Integer)
            {
                int n;
                if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.CurrentCulture, out n)) return "Введите целое число.";
                if (n < f.Min || n > f.Max) return "Допустимый диапазон: " + RangeText(f) + ".";
                value = n;
            }
            else if (f.Kind == FieldKind.Number)
            {
                double d;
                if (!TryParseDouble(text, out d)) return "Введите число (например, 12,5).";
                if (d < f.Min || d > f.Max) return "Допустимый диапазон: " + RangeText(f) + ".";
                value = d;
            }
            else
            {
                if (text.Length < f.MinLength) return "Минимальная длина — " + f.MinLength + " символов.";
                if (text.Length > f.MaxLength && f.Kind == FieldKind.Text) return "Максимальная длина — " + f.MaxLength + " символов.";
                value = text;
            }
            return f.Validate != null ? f.Validate(value) : null;
        }

        private static string RangeText(FormField f)
        {
            string lo = f.Min == double.MinValue ? "−∞" : f.Min.ToString("0.##", CultureInfo.CurrentCulture);
            string hi = f.Max == double.MaxValue ? "+∞" : f.Max.ToString("0.##", CultureInfo.CurrentCulture);
            return lo + " … " + hi;
        }

        private void BtnOk_Click(object sender, RoutedEventArgs e)
        {
            var result = new Dictionary<string, object>();
            bool ok = true;
            foreach (var f in _fields)
            {
                object v;
                string err = Check(f, out v);
                f.Error.Text = err ?? "";
                f.Error.Visibility = err == null ? Visibility.Collapsed : Visibility.Visible;
                if (err != null) ok = false;
                result[f.Key] = v;
            }
            TxtFormError.Visibility = Visibility.Collapsed;
            if (ok && _cross != null)
            {
                string cerr = _cross(result);
                if (cerr != null) { TxtFormError.Text = cerr; TxtFormError.Visibility = Visibility.Visible; ok = false; }
            }
            if (!ok) { Anim.Shake(Root); return; }
            _result = result;
            DialogResult = true;
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e) { DialogResult = false; }
    }
}
