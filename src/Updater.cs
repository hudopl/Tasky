using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Tasky
{
    // Guncelleme: gecici klasordeki yeni exe calisir, kendini hedefe kopyalar ve animasyon gosterir.
    class Updater : Window
    {
        const double Gap = 70, Ground = 190, Speed = 90, March = 20;
        class Walker
        {
            public Canvas Body = new Canvas();
            public Ellipse Left, Right;
            public Image Icon;
            public double Start;
        }
        readonly List<Walker> walkers = new List<Walker>();
        readonly Stopwatch clock = new Stopwatch();
        readonly TextBlock status;
        readonly string dest;
        readonly int pinned;
        readonly double loop, dockLeft;
        volatile bool copied, failed;
        double doneAt = -1;

        public static void Run(string destination)
        {
            string target = System.IO.Path.Combine(destination, "Tasky.exe");
            try
            {
                StopOld();
                SystemTaskbar.Hide();
                Application app = new Application();
                app.Run(new Updater(target));
            }
            catch (Exception e) { Log.Write("update: " + e); MessageBox.Show(e.Message, "Tasky güncelleme"); }
            finally
            {
                SystemTaskbar.Restore();
                if (File.Exists(target)) Process.Start(target);
            }
        }

        static void StopOld()
        {
            try { using (EventWaitHandle stop = EventWaitHandle.OpenExisting("Tasky.Stop")) stop.Set(); }
            catch (WaitHandleCannotBeOpenedException) { }
            int me = Process.GetCurrentProcess().Id;
            foreach (Process p in Process.GetProcessesByName("Tasky"))
            {
                if (p.Id == me) continue;
                try { if (!p.WaitForExit(4000)) { p.Kill(); p.WaitForExit(2000); } }
                catch (Exception e) { Log.Write("update stop: " + e.Message); }
            }
        }

        Updater(string target)
        {
            dest = target;
            string[] pins = DockWindow.Pins.Take(12).ToArray();
            pinned = pins.Length;
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
            ShowInTaskbar = false; Topmost = true; ResizeMode = ResizeMode.NoResize;
            Width = SystemParameters.PrimaryScreenWidth; Height = 250;
            Left = 0; Top = SystemParameters.PrimaryScreenHeight - Height - 8;
            int count = Math.Max((int)Math.Ceiling((Width + 160) / Gap), pinned);
            loop = count * Gap;
            dockLeft = (Width - Math.Max(1, pinned) * Gap) / 2;

            Canvas stage = new Canvas();
            status = Ui.Text("Tasky güncelleniyor...", 14, true); status.Foreground = Brushes.White;
            status.Background = new SolidColorBrush(Color.FromArgb(220, 30, 30, 46)); status.Padding = new Thickness(14, 5, 14, 5);
            Canvas.SetLeft(status, Width / 2 - 100); Canvas.SetTop(status, Ground + 14);
            status.Width = 200; status.TextAlignment = TextAlignment.Center;
            stage.Children.Add(status);

            Color[] colors = { Color.FromRgb(255, 107, 129), Color.FromRgb(90, 170, 255), Color.FromRgb(120, 220, 140), Color.FromRgb(255, 190, 80), Color.FromRgb(185, 140, 255) };
            for (int i = 0; i < count; i++)
            {
                Walker w = new Walker();
                w.Start = dockLeft + i * Gap + (Gap - 40) / 2;
                w.Left = Dot(14, 9, Brushes.White, 4, 34); w.Right = Dot(14, 9, Brushes.White, 22, 34);
                w.Body.Children.Add(w.Left); w.Body.Children.Add(w.Right);
                w.Body.Children.Add(Dot(40, 38, new SolidColorBrush(colors[i % colors.Length]), 0, 0));
                // Gozler sola bakar (yuruyus yonu).
                w.Body.Children.Add(Dot(7, 9, Brushes.Black, 6, 12)); w.Body.Children.Add(Dot(7, 9, Brushes.Black, 18, 12));
                stage.Children.Add(w.Body);
                if (pinned > 0)
                {
                    w.Icon = new Image(); w.Icon.Source = Native.Icon(DockWindow.PinPath(pins[i % pinned]));
                    stage.Children.Add(w.Icon);
                }
                walkers.Add(w);
            }
            Content = stage;

            clock.Start();
            CompositionTarget.Rendering += Frame;
            Closed += delegate { CompositionTarget.Rendering -= Frame; };
            ThreadPool.QueueUserWorkItem(delegate { Copy(); });
        }

        static Ellipse Dot(double w, double h, Brush fill, double x, double y)
        {
            Ellipse e = new Ellipse(); e.Width = w; e.Height = h; e.Fill = fill;
            Canvas.SetLeft(e, x); Canvas.SetTop(e, y);
            return e;
        }

        void Copy()
        {
            for (int i = 0; i < 20 && !copied; i++)
            {
                try { File.Copy(Assembly.GetExecutingAssembly().Location, dest, true); copied = true; }
                catch (Exception e) { Log.Write("update copy: " + e.Message); Thread.Sleep(300); }
            }
            failed = !copied;
        }

        static double Ease(double t) { t = Math.Max(0, Math.Min(1, t)); return t * t * (3 - 2 * t); }

        void Frame(object sender, EventArgs args)
        {
            double t = clock.Elapsed.TotalSeconds;
            // 0-2 sn: ikonlar kuculup kafalara gider. Sonra ordu sagdan sola yurur. Bitince ziplar.
            if (doneAt < 0 && t > 2 + March && (copied || failed))
            {
                doneAt = t;
                status.Text = copied ? "Güncelleme tamamlandı!" : "Güncelleme başarısız";
            }
            double appear = Ease(t / 0.6), lift = Ease((t - 0.6) / 1.4);
            double marched = Speed * Math.Max(0, (doneAt < 0 ? t : doneAt) - 2);
            double walking = doneAt < 0 && t > 2 ? 1 : 0;
            for (int i = 0; i < walkers.Count; i++)
            {
                Walker w = walkers[i];
                double x = ((w.Start - marched + 80) % loop + loop) % loop - 80;
                double step = t * 11 - i * 0.6;
                double jump = 0;
                if (doneAt >= 0 && copied) jump = -Math.Abs(Math.Sin(Math.Max(0, t - doneAt - (i % 8) * 0.04) * 5.5)) * 55;
                double y = Ground - 43 - Math.Abs(Math.Sin(step)) * 5 * walking + jump;
                Canvas.SetLeft(w.Body, x); Canvas.SetTop(w.Body, y);
                w.Body.Opacity = appear;
                Canvas.SetTop(w.Left, 34 - Math.Max(0, Math.Sin(step)) * 7 * walking);
                Canvas.SetTop(w.Right, 34 - Math.Max(0, -Math.Sin(step)) * 7 * walking);
                if (w.Icon == null) continue;
                // Dock ikonlari 48px'ten 28px'e kuculerek kafaya gider.
                bool fromDock = i < pinned;
                double move = fromDock ? lift : 1;
                double size = 48 - 20 * move;
                w.Icon.Width = size; w.Icon.Height = size;
                w.Icon.Opacity = fromDock ? 1 : appear;
                double dockX = dockLeft + i * Gap + (Gap - 48) / 2;
                Canvas.SetLeft(w.Icon, dockX + (x + 6 - dockX) * move);
                Canvas.SetTop(w.Icon, (Ground - 52) * (1 - move) + (y - 29) * move);
            }
            if (doneAt >= 0 && t - doneAt > 2.5) Close();
        }
    }
}
