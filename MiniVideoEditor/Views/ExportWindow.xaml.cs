using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using MiniVideoEditor.Data;
using MiniVideoEditor.Models;
using MiniVideoEditor.Services;

namespace MiniVideoEditor.Views
{
    public partial class ExportWindow : Window
    {
        private const int TotalMs = 3500;
        private readonly int _pid;
        private readonly ProjectRow _p;
        private readonly bool _ready;
        private DispatcherTimer _timer;
        private Stopwatch _sw;
        private ExportSettings _s;
        private string _path;
        private bool _busy;

        public ExportWindow(int projectId)
        {
            InitializeComponent();
            _pid = projectId;
            _p = Queries.Project(projectId);
            TxtProject.Text = "Проект «" + _p.Name + "»";

            CbFormat.DisplayMemberPath = "Text"; CbFormat.SelectedValuePath = "Key";
            CbFormat.ItemsSource = new List<Option>
            {
                new Option("MP4", "MP4 (H.264)"), new Option("WebM", "WebM (VP9)"), new Option("MOV", "MOV (ProRes)"),
                new Option("AVI", "AVI"), new Option("GIF", "GIF (без звука)")
            };
            CbFormat.SelectedIndex = 0;
            foreach (var r in Labels.Resolutions) CbRes.Items.Add(r);
            CbRes.SelectedItem = _p.Resolution;
            foreach (var f in Labels.FpsList) CbFps.Items.Add(f);
            CbFps.SelectedItem = _p.Fps;
            foreach (var q in ExportCalc.QualityNames) CbQuality.Items.Add(q);
            CbQuality.SelectedIndex = 2;

            _ready = true;
            Recalc();
            Loaded += (s, e) => Anim.PopIn(Root);
            Closing += (s, e) =>
            {
                if (_busy && !Ui.Confirm(this, "Экспорт ещё не завершён. Прервать?")) { e.Cancel = true; return; }
                if (_timer != null) _timer.Stop();
            };
        }

        private ExportSettings Current()
        {
            return new ExportSettings
            {
                Format = (string)CbFormat.SelectedValue,
                Resolution = (string)CbRes.SelectedItem,
                Fps = (int)CbFps.SelectedItem,
                Quality = CbQuality.SelectedIndex
            };
        }

        private void Param_Changed(object sender, SelectionChangedEventArgs e) { Recalc(); }

        private void Recalc()
        {
            if (!_ready || CbFormat.SelectedValue == null || CbRes.SelectedItem == null || CbFps.SelectedItem == null || CbQuality.SelectedIndex < 0) return;
            _s = Current();
            TxtDuration.Text = Queries.Tc(_p.DurationSec);
            TxtCounts.Text = _p.TracksCount + " / " + _p.EffectsCount;
            TxtBitrate.Text = ExportCalc.VideoMbps(_s).ToString("0.0") + " Мбит/с";
            TxtSize.Text = "≈ " + ExportCalc.SizeMb(_s, _p.DurationSec).ToString("0.0") + " МБ";
            double rs = ExportCalc.RenderSeconds(_s, _p.DurationSec, _p.EffectsCount, _p.TracksCount);
            TxtRender.Text = "≈ " + (rs >= 60 ? Math.Floor(rs / 60) + " мин " + Math.Round(rs % 60) + " с" : Math.Round(rs) + " с");
        }

        private void SetControlsEnabled(bool on)
        {
            CbFormat.IsEnabled = on; CbRes.IsEnabled = on; CbFps.IsEnabled = on; CbQuality.IsEnabled = on; BtnExport.IsEnabled = on;
        }

        private void BtnExport_Click(object sender, RoutedEventArgs e)
        {
            if (_p.DurationSec <= 0) { Ui.Error(this, "В проекте нет дорожек — экспортировать нечего."); return; }
            _s = Current();
            string name = Ui.SafeFileName(_p.Name) + "_" + _s.Format + "_" + _s.Resolution + ".txt";
            _path = Ui.SaveFile(this, name, "План рендера (*.txt)|*.txt");
            if (_path == null) return;

            _busy = true;
            SetControlsEnabled(false);
            BtnShow.IsEnabled = false;
            Progress.Value = 0;
            _sw = Stopwatch.StartNew();
            _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
            _timer.Tick += Timer_Tick;
            _timer.Start();
        }

        private void Timer_Tick(object sender, EventArgs e)
        {
            double t = Math.Min(1.0, _sw.ElapsedMilliseconds / (double)TotalMs);
            Progress.Value = t * 100;
            TxtStatus.Text = t < 0.25 ? "Подготовка дорожек…" : t < 0.6 ? "Применение эффектов…" : t < 0.9 ? "Кодирование (имитация)…" : "Запись файла…";
            if (t < 1.0) return;

            _timer.Stop();
            _busy = false;
            try
            {
                File.WriteAllText(_path, Queries.BuildEdl(_pid, _s), new UTF8Encoding(true));

                var r = Db.Exports.NewRow();
                r["Id"] = Db.NextId(Db.Exports);
                r["ProjectId"] = _pid;
                r["UserId"] = Session.UserId;
                r["Format"] = _s.Format;
                r["Resolution"] = _s.Resolution;
                r["Fps"] = _s.Fps;
                r["SizeMb"] = Math.Round(ExportCalc.SizeMb(_s, _p.DurationSec), 1);
                r["CreatedAt"] = DateTime.Now;
                string err;
                if (!Db.TryAdd(Db.Exports, r, out err)) Ui.Error(this, err);
                Db.Log("Экспорт проекта", _p.Name + " → " + _s.Format + ", " + _s.Resolution);

                TxtStatus.Text = "Готово! Файл сохранён: " + _path;
                BtnShow.IsEnabled = true;
            }
            catch (Exception ex)
            {
                TxtStatus.Text = "Ошибка записи файла";
                Ui.Error(this, "Не удалось сохранить файл:\n" + ex.Message);
            }
            SetControlsEnabled(true);
        }

        private void BtnShow_Click(object sender, RoutedEventArgs e)
        {
            if (_path != null && File.Exists(_path))
                Process.Start("explorer.exe", "/select,\"" + _path + "\"");
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e) { Close(); }
    }
}
