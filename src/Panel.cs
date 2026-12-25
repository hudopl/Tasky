using System;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Tasky
{
    class PillSlider : Grid
    {
        readonly Border fill = new Border();
        double value;
        public PillSlider(Color color, double initial, Action<double> changed)
        {
            Height = 26; Width = 250; Background = Brushes.Transparent; Cursor = Cursors.Hand;
            Border track = new Border(); track.CornerRadius = new CornerRadius(13);
            track.Background = new SolidColorBrush(Color.FromArgb(45, 255, 255, 255));
            fill.CornerRadius = new CornerRadius(13); fill.HorizontalAlignment = HorizontalAlignment.Left;
            fill.Background = new SolidColorBrush(color);
            Border knob = new Border(); knob.Width = 22; knob.Height = 22; knob.CornerRadius = new CornerRadius(11);
            knob.Background = Brushes.White; knob.HorizontalAlignment = HorizontalAlignment.Right; knob.Margin = new Thickness(0, 0, 2, 0);
            fill.Child = knob;
            Children.Add(track); Children.Add(fill);
            Show(initial);
            MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { CaptureMouse(); Drag(e, changed); };
            MouseMove += delegate(object s, MouseEventArgs e) { if (IsMouseCaptured) Drag(e, changed); };
            MouseLeftButtonUp += delegate { ReleaseMouseCapture(); changed(value); };
        }
        void Drag(MouseEventArgs e, Action<double> changed)
        {
            Show(e.GetPosition(this).X / Width);
            changed(value);
        }
        public void Show(double v)
        {
            value = Math.Max(0, Math.Min(1, v));
            fill.Width = 26 + (Width - 26) * value;
        }
    }

    class ControlPanel : Window
    {
        static ControlPanel current;
        static DateTime closedAt = DateTime.MinValue;
        readonly GlassPanel glass = new GlassPanel(30);
        readonly DispatcherTimer timer = new DispatcherTimer();
        TextBlock wifiText, btText, track, artist, playIcon;
        Border wifiDot, btDot;
        bool closing;

        public static void Toggle(double right, double bottom)
        {
            if (current != null) { current.Dismiss(); return; }
            // Dugmeye tiklayinca panel zaten odak kaybiyla kapanmis olabilir.
            if ((DateTime.Now - closedAt).TotalMilliseconds < 300) return;
            current = new ControlPanel(right, bottom);
            current.Show(); current.Activate();
        }

        void Dismiss() { if (!closing) Close(); }

        ControlPanel(double right, double bottom)
        {
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
            ShowInTaskbar = false; Topmost = true; ResizeMode = ResizeMode.NoResize;
            Width = 376; Height = 404;
            Left = Math.Max(8, right - Width); Top = Math.Max(8, bottom - Height);
            Content = glass;
            Border shade = new Border(); shade.Background = new SolidColorBrush(Color.FromArgb(165, 20, 20, 36));
            glass.Content.Children.Add(shade);
            StackPanel p = new StackPanel(); p.Margin = new Thickness(10);
            glass.Content.Children.Add(p);

            StackPanel tiles = new StackPanel(); tiles.Orientation = Orientation.Horizontal;
            tiles.Children.Add(Tile("\uE701", "Wi-Fi", "WiFi", "ms-settings:network-wifi", out wifiDot, out wifiText));
            Border bt = Tile("\uE702", "Bluetooth", "Bluetooth", "ms-settings:bluetooth", out btDot, out btText);
            bt.Margin = new Thickness(8, 0, 0, 0);
            tiles.Children.Add(bt);
            p.Children.Add(tiles);

            StackPanel sliders = new StackPanel();
            double vol = Audio.Get(), bri = Brightness.Get();
            sliders.Children.Add(SliderRow("\uE767", Color.FromRgb(10, 132, 255), vol, Audio.Set));
            Grid device = new Grid(); device.Background = Brushes.Transparent; device.Cursor = Cursors.Hand; device.Margin = new Thickness(2, 6, 0, 6);
            StackPanel dn = new StackPanel(); dn.Orientation = Orientation.Horizontal;
            dn.Children.Add(White(Ui.Glyph("\uE7F5", 14)));
            TextBlock name = White(Ui.Text(Audio.DeviceName(), 13, false)); name.Margin = new Thickness(10, 0, 0, 0); name.MaxWidth = 280;
            dn.Children.Add(name); device.Children.Add(dn);
            TextBlock more = White(Ui.Glyph("\uE76C", 11)); more.HorizontalAlignment = HorizontalAlignment.Right;
            device.Children.Add(more);
            device.MouseLeftButtonUp += delegate { Open("ms-settings:sound"); };
            sliders.Children.Add(device);
            sliders.Children.Add(SliderRow("\uE706", Color.FromRgb(255, 179, 64), bri, Brightness.Set));
            p.Children.Add(Card(sliders));

            Grid music = new Grid();
            StackPanel left = new StackPanel(); left.Orientation = Orientation.Horizontal; left.HorizontalAlignment = HorizontalAlignment.Left;
            left.Children.Add(Ui.Button(White(Ui.Glyph("\uE8D6", 18)), 40, 40, new SolidColorBrush(Color.FromArgb(35, 255, 255, 255)), delegate { }));
            StackPanel info = new StackPanel(); info.Width = 160; info.Margin = new Thickness(10, 0, 0, 0); info.VerticalAlignment = VerticalAlignment.Center;
            track = White(Ui.Text("", 14, true)); artist = White(Ui.Text("", 12, false));
            info.Children.Add(track); info.Children.Add(artist); left.Children.Add(info);
            music.Children.Add(left);
            StackPanel controls = Ui.Controls(Brushes.White, out playIcon); controls.HorizontalAlignment = HorizontalAlignment.Right;
            music.Children.Add(controls);
            p.Children.Add(Card(music));

            StackPanel spaces = new StackPanel();
            Grid head = new Grid();
            head.Children.Add(White(Ui.Text("Spaces", 13, false)));
            TextBlock all = White(Ui.Text("Sonraki tema  \u203A", 13, false));
            all.HorizontalAlignment = HorizontalAlignment.Right; all.Cursor = Cursors.Hand; all.Background = Brushes.Transparent;
            head.Children.Add(all);
            spaces.Children.Add(head);
            StackPanel pills = new StackPanel(); pills.Orientation = Orientation.Horizontal; pills.Margin = new Thickness(0, 10, 0, 0);
            spaces.Children.Add(pills);
            FillPills(pills);
            all.MouseLeftButtonUp += delegate
            {
                int i = Array.IndexOf(Theme.All, Theme.Current);
                Theme.Select(Theme.All[(i + 1) % Theme.All.Length].Name);
                FillPills(pills); glass.Refresh();
            };
            p.Children.Add(Card(spaces));

            Deactivated += delegate { Dismiss(); };
            Closing += delegate { closing = true; };
            Closed += delegate { timer.Stop(); current = null; closedAt = DateTime.Now; };
            PreviewKeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Escape) Dismiss(); };
            int n = 0;
            timer.Interval = TimeSpan.FromMilliseconds(500);
            timer.Tick += delegate { UpdateMedia(); if (++n % 6 == 0) UpdateRadios(); };
            timer.Start();
            UpdateMedia(); UpdateRadios();
        }

        static TextBlock White(TextBlock t) { t.Foreground = Brushes.White; return t; }

        static void Open(string what)
        {
            try { ProcessStartInfo s = new ProcessStartInfo(what); s.UseShellExecute = true; Process.Start(s); }
            catch (Exception e) { Log.Write(e.Message); }
        }

        static Border Card(UIElement child)
        {
            Border b = new Border(); b.CornerRadius = new CornerRadius(18); b.Padding = new Thickness(12, 10, 10, 10);
            b.Margin = new Thickness(0, 8, 0, 0);
            b.Background = new SolidColorBrush(Color.FromArgb(18, 255, 255, 255));
            b.BorderBrush = new SolidColorBrush(Color.FromArgb(35, 255, 255, 255)); b.BorderThickness = new Thickness(1);
            b.Child = child;
            return b;
        }

        // Yuvarlak ikon: ac/kapat. Kartin geri kalani: ayarlar.
        Border Tile(string glyph, string title, string kind, string settings, out Border dot, out TextBlock status)
        {
            StackPanel row = new StackPanel(); row.Orientation = Orientation.Horizontal;
            dot = Ui.Button(White(Ui.Glyph(glyph, 16)), 38, 38, Brushes.Gray, delegate
            {
                ThreadPool.QueueUserWorkItem(delegate { Radios.Toggle(kind); Dispatcher.BeginInvoke(new Action(UpdateRadios)); });
            });
            row.Children.Add(dot);
            StackPanel text = new StackPanel(); text.Margin = new Thickness(10, 0, 0, 0); text.Width = 92; text.VerticalAlignment = VerticalAlignment.Center;
            text.Children.Add(White(Ui.Text(title, 13, true)));
            status = White(Ui.Text("...", 12, false)); text.Children.Add(status);
            row.Children.Add(text);
            row.Children.Add(White(Ui.Glyph("\uE76C", 11)));
            Border card = Card(row);
            card.Margin = new Thickness(0); card.Width = 174; card.Padding = new Thickness(8); card.Cursor = Cursors.Hand;
            card.MouseLeftButtonUp += delegate { Open(settings); };
            return card;
        }

        static UIElement SliderRow(string glyph, Color color, double value, Action<double> set)
        {
            StackPanel row = new StackPanel(); row.Orientation = Orientation.Horizontal;
            TextBlock icon = White(Ui.Glyph(glyph, 16)); icon.Width = 26;
            TextBlock percent = White(Ui.Text(value < 0 ? "--" : Math.Round(value * 100) + "%", 13, true)); percent.Margin = new Thickness(12, 0, 0, 0);
            DateTime last = DateTime.MinValue;
            double pending = value;
            DispatcherTimer apply = new DispatcherTimer(); apply.Interval = TimeSpan.FromMilliseconds(150);
            apply.Tick += delegate { apply.Stop(); set(pending); };
            PillSlider slider = new PillSlider(color, Math.Max(0, value), delegate(double v)
            {
                pending = v; percent.Text = Math.Round(v * 100) + "%";
                apply.Stop(); apply.Start();
            });
            if (value < 0) { slider.IsEnabled = false; slider.Opacity = 0.35; slider.ToolTip = "Bu cihazda desteklenmiyor"; }
            row.Children.Add(icon); row.Children.Add(slider); row.Children.Add(percent);
            return row;
        }

        void FillPills(StackPanel pills)
        {
            pills.Children.Clear();
            foreach (string n in new string[] { "Optical", "Obsidian", "Blush" })
            {
                string name = n;
                bool active = Theme.Current.Name == name;
                TextBlock t = White(Ui.Text("\u25CF  " + name, 12.5, active)); t.HorizontalAlignment = HorizontalAlignment.Center;
                Border b = Ui.Button(t, 96, 30, new SolidColorBrush(Color.FromArgb((byte)(active ? 80 : 25), 60, 220, 200)), delegate
                {
                    Theme.Select(name); FillPills(pills); glass.Refresh();
                });
                b.BorderThickness = new Thickness(1);
                b.BorderBrush = new SolidColorBrush(active ? Color.FromRgb(60, 220, 200) : Color.FromArgb(45, 255, 255, 255));
                b.Margin = new Thickness(0, 0, 8, 0);
                pills.Children.Add(b);
            }
        }

        void UpdateMedia()
        {
            track.Text = Media.Title.Length > 0 ? Media.Title : "Müzik çalmıyor";
            artist.Text = Media.Artist;
            playIcon.Text = Media.Playing ? "\uE769" : "\uE768";
        }

        void UpdateRadios()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                int wifi = Radios.State("WiFi"), bt = Radios.State("Bluetooth");
                bool connected = Radios.WifiConnected();
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    Brush blue = new SolidColorBrush(Color.FromRgb(10, 132, 255)), gray = new SolidColorBrush(Color.FromArgb(90, 255, 255, 255));
                    wifiDot.Background = wifi == 1 || connected ? blue : gray;
                    wifiText.Text = connected ? "Bağlı" : wifi == 1 ? "Açık" : wifi == 0 ? "Kapalı" : "Yok";
                    btDot.Background = bt == 1 ? blue : gray;
                    btText.Text = bt == 1 ? "Açık" : bt == 0 ? "Kapalı" : "Yok";
                }));
            });
        }
    }
}
