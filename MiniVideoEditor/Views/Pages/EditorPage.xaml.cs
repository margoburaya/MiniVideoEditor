using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using MiniVideoEditor.Data;
using MiniVideoEditor.Models;
using MiniVideoEditor.Services;

namespace MiniVideoEditor.Views.Pages
{
    /// <summary>Редактор проекта: дорожки, эффекты, расчёт показателей и таймлайн с воспроизведением.</summary>
    public partial class EditorPage : UserControl
    {
        private class Fx { public double Start, End; public string Name; }

        private readonly MainWindow _shell;
        private readonly int _pid;
        private List<TrackRow> _tracks = new List<TrackRow>();
        private readonly List<Fx> _fx = new List<Fx>();
        private static readonly double[] Speeds = { 1, 5, 10, 30 };

        // таймлайн и воспроизведение
        private const double LabelW = 110, RulerH = 24, RowH = 34;
        private double _scale = 1, _total, _pos, _lastT;
        private bool _playing;
        private Stopwatch _sw;
        private TranslateTransform _playT;

        public EditorPage(MainWindow shell, int projectId)
        {
            InitializeComponent();
            _shell = shell;
            _pid = projectId;
            foreach (var s in Speeds) CbSpeed.Items.Add("×" + s);
            CbSpeed.SelectedIndex = 2;
            Unloaded += (s, e) => Pause();
            Reload(null);
        }

        private Window Win { get { return Window.GetWindow(this); } }
        private double Speed { get { return CbSpeed.SelectedIndex >= 0 ? Speeds[CbSpeed.SelectedIndex] : 10; } }
        private TrackRow SelTrack { get { return DgTracks.SelectedItem as TrackRow; } }

        // ---------------------------------------------------------------- загрузка и расчёт

        private void Reload(int? keepTrack)
        {
            var p = Queries.Project(_pid);
            if (p == null) { _shell.ShowProjects(); return; }

            TxtTitle.Text = p.Name;
            TxtMeta.Text = "Владелец: " + p.Owner + "  ·  Статус: " + p.Status + "  ·  " + p.Format + " fps  ·  создан " + p.CreatedAt.ToString("dd.MM.yyyy") +
                           (string.IsNullOrWhiteSpace(p.Description) ? "" : "  ·  " + p.Description);

            int sel = keepTrack ?? (SelTrack != null ? SelTrack.Id : 0);
            _tracks = Queries.Tracks(_pid);
            DgTracks.ItemsSource = _tracks;
            var row = _tracks.FirstOrDefault(t => t.Id == sel) ?? _tracks.FirstOrDefault();
            DgTracks.SelectedItem = row;

            // расчёт: суммарная длительность и оценка размера экспорта по умолчанию
            var def = new ExportSettings { Format = "MP4", Resolution = "1920x1080", Fps = 30, Quality = 2 };
            TxtStats.Text = "Дорожек: " + p.TracksCount + "   Эффектов: " + p.EffectsCount + "   Длительность: " + Queries.Tc(p.DurationSec) +
                            "   Оценка экспорта (MP4, 1080p, 30 fps): ≈ " + ExportCalc.SizeMb(def, p.DurationSec).ToString("0.0") + " МБ";

            LoadEffects();
            DrawTimeline();
        }

        private void LoadEffects()
        {
            var t = SelTrack;
            TxtEffectsTitle.Text = t == null ? "Эффекты (выберите дорожку)" : "Эффекты дорожки «" + t.Name + "»";
            DgEffects.ItemsSource = t == null ? null : Queries.Effects(t.Id);
        }

        private void DgTracks_SelectionChanged(object sender, SelectionChangedEventArgs e) { LoadEffects(); }

        private bool NeedTrack()
        {
            if (SelTrack == null) { Ui.Info(Win, "Сначала выберите дорожку."); return false; }
            return true;
        }

        // ---------------------------------------------------------------- проект

        private void BtnBack_Click(object sender, RoutedEventArgs e) { _shell.ShowProjects(); }

        private void BtnEditProject_Click(object sender, RoutedEventArgs e)
        {
            if (ProjectsPage.EditProjectDialog(Win, _pid)) _shell.ShowEditor(_pid);
        }

        private void BtnExport_Click(object sender, RoutedEventArgs e)
        {
            Pause();
            new ExportWindow(_pid) { Owner = Win }.ShowDialog();
            _shell.RefreshStatus();
        }

        // ---------------------------------------------------------------- дорожки

        private List<FormField> TrackFields(TrackRow t)
        {
            return new List<FormField>
            {
                new FormField { Key = "Name", Label = "Название дорожки", Required = true, MaxLength = 40, Value = t != null ? t.Name : "" },
                new FormField { Key = "Kind", Label = "Тип дорожки", Kind = FieldKind.Combo, Required = true,
                    Options = new List<Option> { new Option("Video", "Видео"), new Option("Audio", "Аудио"), new Option("Text", "Титры") },
                    Value = t != null ? t.Kind : "Video" },
                new FormField { Key = "Start", Label = "Начало на таймлайне, с", Kind = FieldKind.Number, Required = true, Min = 0, Max = 36000, Value = t != null ? t.StartSec : 0.0 },
                new FormField { Key = "Duration", Label = "Длительность, с", Kind = FieldKind.Number, Required = true, Min = 0.1, Max = 36000, Value = t != null ? t.DurationSec : 60.0 },
                new FormField { Key = "Muted", Label = "Без звука", Kind = FieldKind.Check, Value = t != null && t.IsMuted }
            };
        }

        private Func<Dictionary<string, object>, string> TrackCheck(TrackRow t)
        {
            return v =>
            {
                string name = (string)v["Name"];
                if (_tracks.Any(x => (t == null || x.Id != t.Id) && string.Equals(x.Name, name, StringComparison.CurrentCultureIgnoreCase)))
                    return "В проекте уже есть дорожка с таким названием.";
                if (t != null)
                {
                    double maxEnd = Queries.Effects(t.Id).Select(x => x.StartSec + x.DurationSec).DefaultIfEmpty(0).Max();
                    if ((double)v["Duration"] + 1e-9 < maxEnd)
                        return "Нельзя сделать дорожку короче: на ней есть эффекты до " + maxEnd.ToString("0.#") + " с.";
                }
                return null;
            };
        }

        private void BtnAddTrack_Click(object sender, RoutedEventArgs e)
        {
            var v = FormDialog.Show(Win, "Новая дорожка", "Проект: " + TxtTitle.Text, TrackFields(null), TrackCheck(null), "Добавить");
            if (v == null) return;
            var r = Db.Tracks.NewRow();
            int id = Db.NextId(Db.Tracks);
            r["Id"] = id;
            r["ProjectId"] = _pid;
            r["Position"] = _tracks.Select(x => x.Position).DefaultIfEmpty(0).Max() + 1;
            r["Name"] = v["Name"];
            r["Kind"] = v["Kind"];
            r["StartSec"] = (double)v["Start"];
            r["DurationSec"] = (double)v["Duration"];
            r["IsMuted"] = (bool)v["Muted"];
            string err;
            if (!Db.TryAdd(Db.Tracks, r, out err)) { Ui.Error(Win, err); return; }
            Db.Log("Добавление дорожки", TxtTitle.Text + ": " + v["Name"]);
            Reload(id);
            _shell.RefreshStatus();
        }

        private void BtnEditTrack_Click(object sender, RoutedEventArgs e)
        {
            if (!NeedTrack()) return;
            var t = SelTrack;
            var v = FormDialog.Show(Win, "Изменение дорожки", "Дорожка №" + t.Position, TrackFields(t), TrackCheck(t));
            if (v == null) return;
            string err;
            bool ok = Db.TryUpdate(Db.Tracks.Rows.Find(t.Id), r =>
            {
                r["Name"] = v["Name"]; r["Kind"] = v["Kind"];
                r["StartSec"] = (double)v["Start"]; r["DurationSec"] = (double)v["Duration"]; r["IsMuted"] = (bool)v["Muted"];
            }, out err);
            if (!ok) { Ui.Error(Win, err); return; }
            Db.Log("Изменение дорожки", TxtTitle.Text + ": " + v["Name"]);
            Reload(t.Id);
        }

        private void BtnDeleteTrack_Click(object sender, RoutedEventArgs e)
        {
            if (!NeedTrack()) return;
            var t = SelTrack;
            if (!Ui.Confirm(Win, "Удалить дорожку «" + t.Name + "»?\nВместе с ней будут удалены эффекты: " + t.EffectsCount + ".", "Подтверждение удаления")) return;
            string err;
            if (Db.TryDelete(Db.Tracks.Rows.Find(t.Id), out err))
            {
                Db.Log("Удаление дорожки", TxtTitle.Text + ": " + t.Name);
                Reload(null);
                _shell.RefreshStatus();
            }
            else Ui.Error(Win, err);
        }

        private void MoveTrack(int delta)
        {
            if (!NeedTrack()) return;
            var t = SelTrack;
            int i = _tracks.FindIndex(x => x.Id == t.Id);
            int j = i + delta;
            if (j < 0 || j >= _tracks.Count) return;
            var other = _tracks[j];
            string err;
            int a = t.Position, b = other.Position;
            if (a == b) b = a + delta;
            Db.TryUpdate(Db.Tracks.Rows.Find(t.Id), r => r["Position"] = b, out err);
            Db.TryUpdate(Db.Tracks.Rows.Find(other.Id), r => r["Position"] = a, out err);
            Reload(t.Id);
        }

        private void BtnTrackUp_Click(object sender, RoutedEventArgs e) { MoveTrack(-1); }
        private void BtnTrackDown_Click(object sender, RoutedEventArgs e) { MoveTrack(1); }

        // ---------------------------------------------------------------- эффекты

        private List<FormField> EffectFields(EffectRow ef, TrackRow t)
        {
            return new List<FormField>
            {
                new FormField { Key = "Type", Label = "Тип эффекта", Kind = FieldKind.Combo, Required = true, Options = Queries.TypeOptions(t.Kind, ef != null ? ef.TypeId : 0),
                    Hint = "Для дорожки типа «" + t.KindText + "» доступны эффекты категорий: " + Labels.CategoriesText(t.Kind) + ".",
                    Value = ef != null ? (object)ef.TypeId : null },
                new FormField { Key = "Start", Label = "Начало (от начала дорожки), с", Kind = FieldKind.Number, Required = true, Min = 0, Max = 36000, Value = ef != null ? ef.StartSec : 0.0 },
                new FormField { Key = "Duration", Label = "Длительность, с", Kind = FieldKind.Number, Required = true, Min = 0.1, Max = 36000, Value = ef != null ? ef.DurationSec : 3.0 },
                new FormField { Key = "Intensity", Label = "Сила эффекта, %", Kind = FieldKind.Integer, Required = true, Min = 0, Max = 100, Value = ef != null ? ef.Intensity : 50 },
                new FormField { Key = "Params", Label = "Параметры", MaxLength = 80, Value = ef != null ? ef.Params : "",
                    Hint = "Если оставить пустым — подставятся параметры типа эффекта по умолчанию." }
            };
        }

        private Func<Dictionary<string, object>, string> EffectCheck(TrackRow t)
        {
            return v =>
            {
                if (!Queries.TypeAllowed(t.Kind, (int)v["Type"]))
                    return "Этот эффект нельзя применить к дорожке типа «" + t.KindText + "». Доступные категории: " + Labels.CategoriesText(t.Kind) + ".";
                double end = (double)v["Start"] + (double)v["Duration"];
                if (end > t.DurationSec + 1e-9)
                    return "Эффект выходит за границы дорожки (длительность дорожки — " + t.DurationSec.ToString("0.#") + " с, эффект заканчивается на " + end.ToString("0.#") + " с).";
                return null;
            };
        }

        private void BtnAddEffect_Click(object sender, RoutedEventArgs e)
        {
            if (!NeedTrack()) return;
            var t = SelTrack;
            var v = FormDialog.Show(Win, "Новый эффект", "Дорожка «" + t.Name + "»", EffectFields(null, t), EffectCheck(t), "Добавить");
            if (v == null) return;
            int typeId = (int)v["Type"];
            string prm = (string)v["Params"];
            if (prm.Length == 0) prm = Db.S(Db.EffectTypes.Rows.Find(typeId), "DefaultParams");

            var r = Db.Effects.NewRow();
            r["Id"] = Db.NextId(Db.Effects);
            r["TrackId"] = t.Id;
            r["TypeId"] = typeId;
            r["StartSec"] = (double)v["Start"];
            r["DurationSec"] = (double)v["Duration"];
            r["Intensity"] = (int)v["Intensity"];
            r["Params"] = prm;
            string err;
            if (!Db.TryAdd(Db.Effects, r, out err)) { Ui.Error(Win, err); return; }
            Db.Log("Добавление эффекта", TxtTitle.Text + " / " + t.Name);
            Reload(t.Id);
            _shell.RefreshStatus();
        }

        private void BtnEditEffect_Click(object sender, RoutedEventArgs e)
        {
            if (!NeedTrack()) return;
            var ef = DgEffects.SelectedItem as EffectRow;
            if (ef == null) { Ui.Info(Win, "Выберите эффект в таблице справа."); return; }
            var t = SelTrack;
            var v = FormDialog.Show(Win, "Изменение эффекта", "Дорожка «" + t.Name + "»", EffectFields(ef, t), EffectCheck(t));
            if (v == null) return;
            int typeId = (int)v["Type"];
            string prm = (string)v["Params"];
            if (prm.Length == 0) prm = Db.S(Db.EffectTypes.Rows.Find(typeId), "DefaultParams");
            string err;
            bool ok = Db.TryUpdate(Db.Effects.Rows.Find(ef.Id), r =>
            {
                r["TypeId"] = typeId; r["StartSec"] = (double)v["Start"]; r["DurationSec"] = (double)v["Duration"];
                r["Intensity"] = (int)v["Intensity"]; r["Params"] = prm;
            }, out err);
            if (!ok) { Ui.Error(Win, err); return; }
            Db.Log("Изменение эффекта", TxtTitle.Text + " / " + t.Name);
            Reload(t.Id);
        }

        private void BtnDeleteEffect_Click(object sender, RoutedEventArgs e)
        {
            var ef = DgEffects.SelectedItem as EffectRow;
            if (ef == null) { Ui.Info(Win, "Выберите эффект в таблице справа."); return; }
            if (!Ui.Confirm(Win, "Удалить эффект «" + ef.TypeName + "»?", "Подтверждение удаления")) return;
            string err;
            if (Db.TryDelete(Db.Effects.Rows.Find(ef.Id), out err))
            {
                Db.Log("Удаление эффекта", TxtTitle.Text + ": " + ef.TypeName);
                Reload(SelTrack != null ? SelTrack.Id : (int?)null);
                _shell.RefreshStatus();
            }
            else Ui.Error(Win, err);
        }

        // ---------------------------------------------------------------- таймлайн

        private void TimelineHost_SizeChanged(object sender, SizeChangedEventArgs e) { DrawTimeline(); }

        private Brush KindBrush(string kind)
        {
            return (Brush)FindResource(kind == "Audio" ? "SuccessBrush" : kind == "Text" ? "PeachBrush" : "AccentBrush");
        }

        private void DrawTimeline()
        {
            double hostW = TimelineHost.ActualWidth;
            if (hostW < 200) return;

            TimelineCanvas.Children.Clear();
            _fx.Clear();
            double width = hostW - 22;
            TimelineCanvas.Width = width;

            _total = Queries.ProjectDuration(_pid);
            double scaleTotal = Math.Max(_total, 10);
            _scale = Math.Max(100, width - LabelW - 16) / scaleTotal;
            if (_pos > _total) _pos = _total;

            var line = (Brush)FindResource("LineBrush");
            var muted = (Brush)FindResource("MutedBrush");
            var dark = (Brush)FindResource("DarkTextBrush");
            var fxBrush = (Brush)FindResource("Accent2Brush");

            // линейка времени
            double[] steps = { 1, 2, 5, 10, 15, 30, 60, 120, 300, 600, 1800 };
            double step = steps.FirstOrDefault(s => s * _scale >= 64);
            if (step == 0) step = 3600;
            for (double t = 0; t <= scaleTotal + 1e-9; t += step)
            {
                double x = LabelW + t * _scale;
                var tick = new Line { X1 = x, X2 = x, Y1 = RulerH - 7, Y2 = RulerH, Stroke = line, StrokeThickness = 1 };
                TimelineCanvas.Children.Add(tick);
                var lbl = new TextBlock { Text = Queries.Tc(t).Split('.')[0], FontFamily = (FontFamily)FindResource("MonoFont"), FontSize = 10, Foreground = muted };
                Canvas.SetLeft(lbl, x + 3); Canvas.SetTop(lbl, 3);
                TimelineCanvas.Children.Add(lbl);
            }

            int i = 0;
            foreach (var tr in _tracks)
            {
                double y = RulerH + i * RowH;
                if (i % 2 == 0)
                {
                    var stripe = new Rectangle { Width = width, Height = RowH, Fill = new SolidColorBrush(Color.FromArgb(24, 255, 255, 255)) };
                    Canvas.SetTop(stripe, y);
                    TimelineCanvas.Children.Add(stripe);
                }

                var name = new TextBlock { Text = tr.Name, Foreground = (Brush)FindResource("TextBrush"), Width = LabelW - 10, TextTrimming = TextTrimming.CharacterEllipsis };
                Canvas.SetLeft(name, 6); Canvas.SetTop(name, y + 8);
                TimelineCanvas.Children.Add(name);

                double barW = Math.Max(3, tr.DurationSec * _scale);
                var bar = new Border
                {
                    Width = barW, Height = RowH - 8, CornerRadius = new CornerRadius(6), Background = KindBrush(tr.Kind), Opacity = 0.92,
                    ToolTip = tr.Name + " (" + tr.KindText + ")\n" + Queries.Tc(tr.StartSec) + " — " + Queries.Tc(tr.StartSec + tr.DurationSec),
                    Child = new TextBlock { Text = tr.KindText + (tr.IsMuted ? " · без звука" : ""), Foreground = dark, FontSize = 11, Margin = new Thickness(8, 2, 4, 0), TextTrimming = TextTrimming.CharacterEllipsis }
                };
                Canvas.SetLeft(bar, LabelW + tr.StartSec * _scale); Canvas.SetTop(bar, y + 4);
                TimelineCanvas.Children.Add(bar);
                Anim.GrowX(bar, i * 80);                      // «появление» дорожек на таймлайне

                foreach (var ef in Queries.Effects(tr.Id))
                {
                    var m = new Border
                    {
                        Width = Math.Max(4, ef.DurationSec * _scale), Height = 8, CornerRadius = new CornerRadius(3), Background = fxBrush,
                        BorderBrush = dark, BorderThickness = new Thickness(1), Opacity = 0,
                        ToolTip = ef.TypeName + " (" + ef.Intensity + "%)\n" + ef.Params
                    };
                    Canvas.SetLeft(m, LabelW + (tr.StartSec + ef.StartSec) * _scale);
                    Canvas.SetTop(m, y + RowH - 15);
                    TimelineCanvas.Children.Add(m);
                    m.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(300)) { BeginTime = TimeSpan.FromMilliseconds(i * 80 + 350) });
                    _fx.Add(new Fx { Start = tr.StartSec + ef.StartSec, End = tr.StartSec + ef.StartSec + ef.DurationSec, Name = ef.TypeName });
                }
                i++;
            }

            double h = RulerH + Math.Max(1, _tracks.Count) * RowH + 6;
            TimelineCanvas.Height = h;

            // каретка воспроизведения
            _playT = new TranslateTransform();
            var head = new Line { X1 = 0, X2 = 0, Y1 = 0, Y2 = h, Stroke = (Brush)FindResource("DangerBrush"), StrokeThickness = 2, RenderTransform = _playT, IsHitTestVisible = false };
            Panel.SetZIndex(head, 10);
            TimelineCanvas.Children.Add(head);
            UpdatePlayhead();
        }

        private void UpdatePlayhead()
        {
            if (_playT != null) _playT.X = LabelW + _pos * _scale;
            TxtTime.Text = Queries.Tc(_pos) + " / " + Queries.Tc(_total);
            var active = _fx.Where(f => _pos >= f.Start && _pos <= f.End).Select(f => f.Name).Distinct().ToList();
            TxtActive.Text = active.Count == 0 ? "Активные эффекты: —" : "Активные эффекты: " + string.Join(", ", active);
        }

        private void TimelineCanvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (_total <= 0) return;
            double t = (e.GetPosition(TimelineCanvas).X - LabelW) / _scale;
            _pos = Math.Max(0, Math.Min(_total, t));
            UpdatePlayhead();
        }

        // ---------------------------------------------------------------- воспроизведение (анимация каретки)

        private void BtnPlay_Click(object sender, RoutedEventArgs e)
        {
            if (_playing) { Pause(); return; }
            if (_total <= 0) { Ui.Info(Win, "В проекте нет дорожек — воспроизводить нечего."); return; }
            if (_pos >= _total) _pos = 0;
            _playing = true;
            _sw = Stopwatch.StartNew();
            _lastT = 0;
            CompositionTarget.Rendering -= OnRender;
            CompositionTarget.Rendering += OnRender;
            BtnPlay.Content = "⏸ Пауза";
        }

        private void OnRender(object sender, EventArgs e)
        {
            double now = _sw.Elapsed.TotalSeconds;
            double dt = now - _lastT;
            _lastT = now;
            _pos += dt * Speed;
            if (_pos >= _total) { _pos = _total; Pause(); }
            UpdatePlayhead();
        }

        private void Pause()
        {
            CompositionTarget.Rendering -= OnRender;
            _playing = false;
            BtnPlay.Content = "▶ Пуск";
        }

        private void BtnStop_Click(object sender, RoutedEventArgs e)
        {
            Pause();
            _pos = 0;
            UpdatePlayhead();
        }
    }
}
