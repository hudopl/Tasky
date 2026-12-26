using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace Tasky
{
    // Sag kenardaki acil durum cizgisi. Ayri bir islemde calisir: Tasky donsa bile cevap verir.
    class Guard : Window
    {
        readonly Process main;
        Window panel;
        bool working;

        public static void Run(int pid)
        {
            Process p;
            try { p = Process.GetProcessById(pid); } catch (ArgumentException) { return; }
            Application app = new Application();
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            new Guard(p).Show();
            app.Run();
        }

        Guard(Process tasky)
        {
            main = tasky;
            WindowStyle = WindowStyle.None; AllowsTransparency = true; ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false; Topmost = true; ShowActivated = false;
            // Neredeyse saydam zemin: tiklama alani cizgiden biraz genis olsun.
            Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0));
            Width = 12; Height = 140;
            Left = SystemParameters.PrimaryScreenWidth - Width;
            Top = (SystemParameters.PrimaryScreenHeight - Height) / 2;
            Border line = new Border();
            line.Width = 4; line.CornerRadius = new CornerRadius(2); line.HorizontalAlignment = HorizontalAlignment.Right;
            line.Background = new SolidColorBrush(Color.FromArgb(200, 255, 255, 255));
            line.BorderBrush = new SolidColorBrush(Color.FromArgb(120, 0, 0, 0)); line.BorderThickness = new Thickness(1, 1, 0, 1);
            Content = line; Cursor = Cursors.Hand; ToolTip = "Tasky acil panel";

            IntPtr handle = IntPtr.Zero;
            SourceInitialized += delegate
            {
                handle = new WindowInteropHelper(this).Handle;
                Native.SetWindowLong(handle, -20, Native.GetWindowLong(handle, -20) | 0x80);
            };
            MouseLeftButtonUp += delegate { OpenPanel(); };

            DispatcherTimer timer = new DispatcherTimer();
            timer.Interval = TimeSpan.FromMilliseconds(500);
            timer.Tick += delegate
            {
                if (working) return;
                if (main.HasExited) { RestoreIfNeeded(); Application.Current.Shutdown(); return; }
                if (panel == null) Native.SetWindowPos(handle, (IntPtr)(-1), 0, 0, 0, 0, 0x13);
            };
            timer.Start();
        }

        // Tasky duzgun kapanmadiysa (cokme, zorla kapatma) taskbar'i geri getir.
        static void RestoreIfNeeded()
        {
            Banners.Restore();
            if (!File.Exists(Path.Combine(Config.Dir, "taskbar.state"))) return;
            WorkArea.Full();
            SystemTaskbar.Restore();
        }

        void StopTasky(bool restart)
        {
            working = true;
            try
            {
                using (EventWaitHandle stop = EventWaitHandle.OpenExisting("Tasky.Stop")) stop.Set();
                if (!main.WaitForExit(2500)) { main.Kill(); main.WaitForExit(3000); }
                RestoreIfNeeded();
                if (restart) Process.Start(Assembly.GetExecutingAssembly().Location);
            }
            catch (Exception e) { Log.Write("guard: " + e.Message); RestoreIfNeeded(); }
            Application.Current.Shutdown();
        }

        void OpenPanel()
        {
            if (panel != null) { panel.Activate(); return; }
            Window w = new Window();
            w.WindowStyle = WindowStyle.None; w.AllowsTransparency = true; w.Background = Brushes.Transparent;
            w.ShowInTaskbar = false; w.Topmost = true; w.ResizeMode = ResizeMode.NoResize;
            w.Width = 300; w.Height = 220;
            w.Left = Left - w.Width - 4; w.Top = Top + Height / 2 - w.Height / 2;
            Border card = new Border(); card.CornerRadius = new CornerRadius(20); card.Padding = new Thickness(16);
            card.Background = new SolidColorBrush(Color.FromArgb(240, 24, 24, 36));
            card.BorderBrush = new SolidColorBrush(Color.FromArgb(80, 255, 255, 255)); card.BorderThickness = new Thickness(1);
            StackPanel p = new StackPanel();
            TextBlock title = Ui.Text("Tasky", 16, true); title.Foreground = Brushes.White; title.Margin = new Thickness(2, 0, 0, 12);
            p.Children.Add(title);
            p.Children.Add(Choice("Windows taskbar'ına dön", Color.FromRgb(215, 60, 70), delegate { StopTasky(false); }));
            p.Children.Add(Choice("Tasky'yi yeniden başlat", Color.FromRgb(10, 132, 255), delegate { StopTasky(true); }));
            p.Children.Add(Choice("Vazgeç", Color.FromRgb(75, 75, 90), delegate { w.Close(); }));
            card.Child = p; w.Content = card;
            bool closing = false;
            w.Closing += delegate { closing = true; };
            w.Closed += delegate { panel = null; };
            w.Deactivated += delegate { if (!closing && !working) w.Close(); };
            panel = w; w.Show(); w.Activate();
        }

        static Border Choice(string text, Color color, Action click)
        {
            TextBlock t = Ui.Text(text, 14, true); t.Foreground = Brushes.White; t.HorizontalAlignment = HorizontalAlignment.Center;
            Border b = Ui.Button(t, 266, 42, new SolidColorBrush(color), click);
            b.Margin = new Thickness(0, 0, 0, 8);
            return b;
        }
    }
}
