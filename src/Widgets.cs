using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace Tasky
{
    // Masaustune atilan, surukle birak tasinabilen widget.
    class Widget : Window
    {
        public static readonly string[][] Types = {
            new string[] { "weather", "Hava durumu" },
            new string[] { "date", "Tarih" },
            new string[] { "media", "Müzik" },
            new string[] { "clock", "Saat" }
        };
        static readonly Dictionary<string, Widget> open = new Dictionary<string, Widget>();

        public static bool IsOpen(string id) { return open.ContainsKey(id); }
        public static void Toggle(string id)
        {
            if (IsOpen(id)) { open[id].Close(); open.Remove(id); }
            else { Widget w = new Widget(id); open[id] = w; w.Show(); }
            Config.Set("widgets", string.Join(",", new List<string>(open.Keys).ToArray()));
        }
        public static void Restore()
        {
            foreach (string id in Config.Get("widgets", "").Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                Widget w = new Widget(id); open[id] = w; w.Show();
            }
        }

        readonly string id;
        readonly GlassPanel glass = new GlassPanel(30);
        readonly DispatcherTimer timer = new DispatcherTimer();
        TextBlock big, top, bottom, playIcon;
        Border art;

        Widget(string widgetId)
        {
            id = widgetId;
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
            ShowInTaskbar = false; ResizeMode = ResizeMode.NoResize; ShowActivated = false;
            Width = id == "media" ? 304 : 144;
            Height = id == "media" ? 120 : 144;
            double x = 20, y = 20;
            if (id == "date") x = 180;
            if (id == "media") y = 180;
            if (id == "clock") x = 340;
            Left = Read("x", x); Top = Read("y", y);
            Content = glass;
            Build();

            SourceInitialized += delegate
            {
                IntPtr h = new WindowInteropHelper(this).Handle;
                Native.SetWindowLong(h, -20, Native.GetWindowLong(h, -20) | 0x80);
                Native.SetOwner(h, Native.FindWindow("Progman", null)); // Win+D'de kaybolmasin
                Bottom_();
            };
            Activated += delegate { Bottom_(); };
            MouseLeftButtonDown += delegate
            {
                DragMove();
                Config.Set(id + ".x", Left.ToString(CultureInfo.InvariantCulture));
                Config.Set(id + ".y", Top.ToString(CultureInfo.InvariantCulture));
                glass.Refresh(); Bottom_();
            };
            LocationChanged += delegate { glass.Refresh(); };
            ContextMenu menu = new ContextMenu();
            menu.Items.Add(Ui.Item("Widget'ı kaldır", delegate { Toggle(id); }));
            glass.ContextMenu = menu;

            Action onTheme = delegate { Build(); glass.Refresh(); };
            Theme.Changed += onTheme;
            timer.Interval = TimeSpan.FromSeconds(1);
            int n = 0;
            timer.Tick += delegate { Update(); if (++n % 10 == 0) glass.Refresh(); };
            timer.Start();
            Closed += delegate { timer.Stop(); Theme.Changed -= onTheme; };
        }

        double Read(string axis, double def)
        {
            double v;
            return double.TryParse(Config.Get(id + "." + axis, ""), NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : def;
        }

        void Bottom_()
        {
            IntPtr h = new WindowInteropHelper(this).Handle;
            Native.SetWindowPos(h, (IntPtr)1, 0, 0, 0, 0, 0x13);
        }

        TextBlock Line(double size, bool bold)
        {
            TextBlock t = Ui.Text("", size, bold);
            t.Foreground = Theme.Current.Text;
            t.HorizontalAlignment = id == "media" ? HorizontalAlignment.Left : HorizontalAlignment.Center;
            return t;
        }

        void Build()
        {
            glass.Content.Children.Clear();
            top = Line(id == "media" ? 16 : 13, true);
            bottom = Line(13, false);
            big = Line(id == "date" ? 36 : 28, true);
            if (id == "media")
            {
                StackPanel row = new StackPanel(); row.Orientation = Orientation.Horizontal; row.Margin = new Thickness(16, 0, 8, 0);
                art = new Border(); art.Width = 62; art.Height = 62; art.CornerRadius = new CornerRadius(16);
                StackPanel info = new StackPanel(); info.Width = 200; info.Margin = new Thickness(12, 0, 0, 0); info.VerticalAlignment = VerticalAlignment.Center;
                info.Children.Add(top); info.Children.Add(bottom);
                info.Children.Add(Ui.Controls(Theme.Current.Text, out playIcon));
                row.Children.Add(art); row.Children.Add(info);
                glass.Content.Children.Add(row);
            }
            else
            {
                StackPanel p = new StackPanel(); p.VerticalAlignment = VerticalAlignment.Center; p.Margin = new Thickness(8);
                p.Children.Add(top); p.Children.Add(big); p.Children.Add(bottom);
                glass.Content.Children.Add(p);
            }
            Update();
        }

        void Update()
        {
            DateTime now = DateTime.Now;
            CultureInfo c = CultureInfo.CurrentCulture;
            if (id == "weather") { top.Text = Weather.City; big.Text = "\u2601 " + Weather.Temp; bottom.Text = Weather.Text; }
            else if (id == "date") { top.Text = now.ToString("dddd", c); big.Text = now.Day.ToString(); bottom.Text = now.ToString("MMMM", c); }
            else if (id == "clock") { top.Text = ""; big.Text = now.ToString("HH:mm"); bottom.Text = now.ToString("dddd", c); }
            else
            {
                top.Text = Media.Title.Length > 0 ? Media.Title : "Müzik çalmıyor";
                bottom.Text = Media.Artist;
                playIcon.Text = Media.Playing ? "\uE769" : "\uE768";
                if (Media.Art == null) art.Background = new SolidColorBrush(Color.FromArgb(120, 0, 0, 0));
                else { ImageBrush b = new ImageBrush(Media.Art); b.Stretch = Stretch.UniformToFill; art.Background = b; }
            }
        }
    }
}
