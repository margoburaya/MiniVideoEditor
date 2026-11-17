using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using System.Windows.Controls;

namespace MiniVideoEditor.Services
{
    /// <summary>Небольшие анимации интерфейса: появление, переходы между экранами, «тряска» при ошибке, счётчик.</summary>
    public static class Anim
    {
        private static IEasingFunction EaseOut { get { return new QuadraticEase { EasingMode = EasingMode.EaseOut }; } }

        /// <summary>Переход между экранами: плавное появление со сдвигом справа.</summary>
        public static void FadeSlideIn(FrameworkElement el, double fromX = 40, int ms = 350)
        {
            var tt = new TranslateTransform(fromX, 0);
            el.RenderTransform = tt;
            el.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(ms)) { EasingFunction = EaseOut });
            tt.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(fromX, 0, TimeSpan.FromMilliseconds(ms)) { EasingFunction = EaseOut });
        }

        /// <summary>Появление окна/панели: масштаб 0.92 → 1 + прозрачность.</summary>
        public static void PopIn(FrameworkElement el, int ms = 280)
        {
            var st = new ScaleTransform(0.92, 0.92);
            el.RenderTransformOrigin = new Point(0.5, 0.5);
            el.RenderTransform = st;
            var ease = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.35 };
            el.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(ms)));
            st.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.92, 1, TimeSpan.FromMilliseconds(ms)) { EasingFunction = ease });
            st.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.92, 1, TimeSpan.FromMilliseconds(ms)) { EasingFunction = ease });
        }

        public static void FadeOut(FrameworkElement el, Action done, int ms = 220)
        {
            var a = new DoubleAnimation(el.Opacity, 0, TimeSpan.FromMilliseconds(ms));
            a.Completed += (s, e) => { if (done != null) done(); };
            el.BeginAnimation(UIElement.OpacityProperty, a);
        }

        /// <summary>«Тряска» при ошибке ввода.</summary>
        public static void Shake(FrameworkElement el)
        {
            var tt = new TranslateTransform();
            el.RenderTransform = tt;
            var k = new DoubleAnimationUsingKeyFrames();
            double[] xs = { 0, -10, 10, -8, 8, -4, 4, 0 };
            for (int i = 0; i < xs.Length; i++)
                k.KeyFrames.Add(new LinearDoubleKeyFrame(xs[i], KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(i * 55))));
            tt.BeginAnimation(TranslateTransform.XProperty, k);
        }

        /// <summary>Рост полоски на таймлайне слева направо (с задержкой для «каскада»).</summary>
        public static void GrowX(FrameworkElement el, int delayMs)
        {
            var st = new ScaleTransform(0, 1);
            el.RenderTransformOrigin = new Point(0, 0.5);
            el.RenderTransform = st;
            st.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(450))
            {
                BeginTime = TimeSpan.FromMilliseconds(delayMs),
                EasingFunction = EaseOut
            });
        }

        /// <summary>Счётчик «набегает» от 0 до значения.</summary>
        public static void CountUp(TextBlock tb, double to, string format, int ms = 900)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
            timer.Tick += (s, e) =>
            {
                double t = Math.Min(1.0, sw.ElapsedMilliseconds / (double)ms);
                double eased = 1 - Math.Pow(1 - t, 3);
                tb.Text = string.Format(format, to * eased);
                if (t >= 1.0) { timer.Stop(); tb.Text = string.Format(format, to); }
            };
            timer.Start();
        }
    }
}
