using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Tasky
{
    // Sag alttan kayarak gelen bildirim baloncugu.
    class Bubble : Window
    {
        static readonly List<Bubble> open = new List<Bubble>();
        readonly DispatcherTimer timer = new DispatcherTimer();
        readonly Note note;

        public static void Push(Note n)
        {
            if (open.Count >= 4) open[0].Close();
            Bubble b = new Bubble(n);
            open.Add(b);
            b.Show();
            Arrange();
            double to = SystemParameters.PrimaryScreenWidth - b.Width - (Config.Get("dock.side", "bottom") == "right" ? 130 : 20);
            DoubleAnimation slide = new DoubleAnimation(SystemParameters.PrimaryScreenWidth, to, TimeSpan.FromMilliseconds(450));
            BackEase ease = new BackEase(); ease.EasingMode = EasingMode.EaseOut; ease.Amplitude = 0.4;
            slide.EasingFunction = ease;
            b.BeginAnimation(Window.LeftProperty, slide);
        }

        static void Arrange()
        {
            double y = SystemParameters.PrimaryScreenHeight - 20;
            for (int i = open.Count - 1; i >= 0; i--)
            {
                open[i].UpdateLayout();
                y -= open[i].ActualHeight + 10;
                open[i].Top = y;
            }
        }

        Bubble(Note n)
        {
            note = n;
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
            ShowInTaskbar = false; Topmost = true; ResizeMode = ResizeMode.NoResize; ShowActivated = false;
            Width = 360; SizeToContent = SizeToContent.Height;
            Left = SystemParameters.PrimaryScreenWidth; Top = SystemParameters.PrimaryScreenHeight - 160;

            Border card = new Border(); card.CornerRadius = new CornerRadius(24); card.Padding = new Thickness(16, 12, 12, 14);
            card.Background = new SolidColorBrush(Color.FromArgb(242, 26, 26, 42));
            card.BorderBrush = new LinearGradientBrush(Color.FromRgb(70, 160, 255), Color.FromRgb(150, 100, 240), 45);
            card.BorderThickness = new Thickness(1.5);
            StackPanel p = new StackPanel();

            DockPanel head = new DockPanel();
            TextBlock x = White(Ui.Glyph("\uE8BB", 10));
            Border close = Ui.Button(x, 24, 24, Brushes.Transparent, Close);
            DockPanel.SetDock(close, System.Windows.Controls.Dock.Right); head.Children.Add(close);
            Image img = new Image(); img.Width = 20; img.Height = 20; img.Source = Native.Icon("shell:AppsFolder\\" + n.Aumid);
            DockPanel.SetDock(img, System.Windows.Controls.Dock.Left); head.Children.Add(img);
            TextBlock app = White(Ui.Text(n.App, 12, false)); app.Opacity = 0.7; app.Margin = new Thickness(8, 0, 0, 0);
            head.Children.Add(app);
            p.Children.Add(head);

            // Baslik: kisi veya grup adi. Govde: grupta "yazan: mesaj".
            TextBlock title = White(Ui.Text(n.Title, 15, true)); title.Margin = new Thickness(0, 6, 0, 2);
            p.Children.Add(title);
            TextBlock body = White(Ui.Text(n.Body, 13.5, false)); body.TextWrapping = TextWrapping.Wrap; body.MaxHeight = 76;
            p.Children.Add(body);

            StackPanel replyArea = new StackPanel(); replyArea.Visibility = Visibility.Collapsed;
            TextBox box = new TextBox(); box.FontSize = 14; box.Padding = new Thickness(6); box.Margin = new Thickness(0, 10, 0, 4);
            box.Background = new SolidColorBrush(Color.FromRgb(48, 48, 68)); box.Foreground = Brushes.White;
            box.CaretBrush = Brushes.White; box.BorderThickness = new Thickness(0);
            replyArea.Children.Add(box);
            TextBlock hint = White(Ui.Text("Enter: kopyalar ve uygulamayı açar. Sohbette Ctrl+V, Enter.", 11, false)); hint.Opacity = 0.6;
            replyArea.Children.Add(hint);
            Border reply = null;
            reply = Pill("Yanıtla", delegate
            {
                reply.Visibility = Visibility.Collapsed; replyArea.Visibility = Visibility.Visible;
                timer.Stop(); Activate(); box.Focus(); Arrange();
            });
            p.Children.Add(reply);
            p.Children.Add(replyArea);
            box.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Escape) Close();
                if (e.Key != Key.Enter || box.Text.Trim().Length == 0) return;
                try { Clipboard.SetText(box.Text); }
                catch (Exception ex) { Log.Write("clipboard: " + ex.Message); return; }
                OpenApp(); Close();
            };
            card.Child = p; Content = card;
            card.Cursor = Cursors.Hand;
            body.MouseLeftButtonUp += delegate { OpenApp(); Close(); };
            title.MouseLeftButtonUp += delegate { OpenApp(); Close(); };

            timer.Interval = TimeSpan.FromSeconds(8);
            timer.Tick += delegate { Close(); };
            timer.Start();
            MouseEnter += delegate { timer.Stop(); };
            MouseLeave += delegate { if (replyArea.Visibility != Visibility.Visible) timer.Start(); };
            Closed += delegate { timer.Stop(); open.Remove(this); Arrange(); };
        }

        void OpenApp()
        {
            try { Process.Start("explorer.exe", "\"shell:AppsFolder\\" + note.Aumid + "\""); }
            catch (Exception e) { Log.Write("open: " + e.Message); }
        }

        static TextBlock White(TextBlock t) { t.Foreground = Brushes.White; return t; }

        static Border Pill(string text, Action click)
        {
            TextBlock t = White(Ui.Text(text, 13, true)); t.HorizontalAlignment = HorizontalAlignment.Center;
            Border b = Ui.Button(t, 90, 30, new SolidColorBrush(Color.FromRgb(10, 132, 255)), click);
            b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(0, 10, 0, 0);
            return b;
        }
    }
}
