using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using Path = System.IO.Path;

namespace Tasky
{
    class AppEntry
    {
        public string Key, Path, Name;
        public List<IntPtr> Windows = new List<IntPtr>();
    }

    class DockWindow : Window
    {
        const double BarHeight = 90, TopSpace = 60, BottomGap = 8, Size = 0.9;
        LogoWindow logo;
        double offset, dragStartX, dragStartOffset;
        bool pressed, dragging;
        string side = Config.Get("dock.side", "bottom");
        Point dragStart, dragOrigin;
        bool Vertical { get { return side != "bottom"; } }
        readonly GlassPanel glass = new GlassPanel(45);
        readonly StackPanel row = new StackPanel();
        readonly StackPanel apps = new StackPanel();
        readonly DispatcherTimer timer = new DispatcherTimer();
        TextBlock weatherText, trackTitle, trackArtist, playIcon, clock, date;
        Border mediaCard;
        IntPtr handle, lastForeground;
        string signature = "";
        int ticks, reserved;

        public DockWindow()
        {
            Title = "Tasky";
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
            ShowInTaskbar = false; Topmost = true; ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.Width; Height = (BarHeight + TopSpace) * Size;
            Top = SystemParameters.PrimaryScreenHeight - Height - BottomGap;

            glass.Height = BarHeight; glass.VerticalAlignment = VerticalAlignment.Bottom;
            glass.Margin = new Thickness(20, 0, 20, 0);
            row.Orientation = Orientation.Horizontal; row.Margin = new Thickness(18, 0, 18, 0);
            apps.Orientation = Orientation.Horizontal;
            glass.Content.Children.Add(row);
            Grid root = new Grid(); root.Children.Add(glass); Content = root;
            root.LayoutTransform = new ScaleTransform(Size, Size);
            double.TryParse(Config.Get("dock.offset", "0"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out offset);
            SetupDrag();
            Notify.Arrived += delegate(Note n) { Dispatcher.BeginInvoke(new Action(delegate { Bubble.Push(n); })); };
            ApplyShape();
            // Ayrilan yeri pencere yok olmadan once birak, yoksa Windows'ta asili kaliyor.
            Closing += delegate { WinKey.Remove(); WorkArea.Restore(); };

            SizeChanged += delegate { Place(); Later(); };
            SourceInitialized += delegate
            {
                handle = new WindowInteropHelper(this).Handle;
                Native.SetWindowLong(handle, -20, Native.GetWindowLong(handle, -20) | 0x80);
            };
            Loaded += delegate
            {
                Matrix m = PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice;
                reserved = (int)((BarHeight * Size + BottomGap * 2) * m.M22);
                Build(); Weather.Fetch(); Media.Poll();
                WinKey.Install(delegate { Dispatcher.BeginInvoke(new Action(delegate { StartMenu.Toggle(this); })); });
            };
            MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; OpenMenu(DockMenu()); };

            Theme.Changed += delegate { Build(); Later(); };
            Weather.Changed += delegate { Dispatcher.BeginInvoke(new Action(UpdateTexts)); };
            Media.Changed += delegate { Dispatcher.BeginInvoke(new Action(UpdateTexts)); };
            timer.Interval = TimeSpan.FromMilliseconds(100);
            timer.Tick += delegate { Tick(); };
            timer.Start();
        }

        // ---------- yana tasima ve kucultme ----------
        void ApplyShape()
        {
            SizeToContent = SizeToContent.Manual;
            if (Vertical)
            {
                Height = double.NaN; Width = (BarHeight + TopSpace) * Size; SizeToContent = SizeToContent.Height;
                glass.Width = BarHeight; glass.Height = double.NaN;
                glass.HorizontalAlignment = side == "left" ? HorizontalAlignment.Left : HorizontalAlignment.Right;
                glass.VerticalAlignment = VerticalAlignment.Stretch;
                glass.Margin = new Thickness(0, 20, 0, 20); row.Margin = new Thickness(0, 18, 0, 18);
            }
            else
            {
                Width = double.NaN; Height = (BarHeight + TopSpace) * Size; SizeToContent = SizeToContent.Width;
                glass.Width = double.NaN; glass.Height = BarHeight;
                glass.HorizontalAlignment = HorizontalAlignment.Stretch;
                glass.VerticalAlignment = VerticalAlignment.Bottom;
                glass.Margin = new Thickness(20, 0, 20, 0); row.Margin = new Thickness(18, 0, 18, 0);
            }
            row.Orientation = apps.Orientation = Vertical ? Orientation.Vertical : Orientation.Horizontal;
        }

        void SetSide(string value)
        {
            side = value; Config.Set("dock.side", value);
            ((FrameworkElement)Content).LayoutTransform = new ScaleTransform(Size, Size);
            ApplyShape(); Build(); UpdateLayout(); Place(); Later();
        }

        Point Target()
        {
            double sw = SystemParameters.PrimaryScreenWidth, sh = SystemParameters.PrimaryScreenHeight;
            if (side == "left") return new Point(8, Math.Max(0, (sh - ActualHeight) / 2));
            // Sagda acil panel cizgisine yer birak.
            if (side == "right") return new Point(sw - ActualWidth - 16, Math.Max(0, (sh - ActualHeight) / 2));
            double free = Math.Max(0, (sw - ActualWidth) / 2);
            return new Point(free + Math.Max(-free, Math.Min(free, offset)), sh - Height - BottomGap);
        }

        void Place()
        {
            // Dikey dock ekrandan uzunsa biraz daha kucult.
            double natural = row.ActualHeight + 80, sh = SystemParameters.PrimaryScreenHeight;
            ScaleTransform st = ((FrameworkElement)Content).LayoutTransform as ScaleTransform;
            if (Vertical && st != null && natural * st.ScaleY > sh)
                ((FrameworkElement)Content).LayoutTransform = new ScaleTransform(sh / natural, sh / natural);
            Point p = Target(); Left = p.X; Top = p.Y;
        }

        void SetupDrag()
        {
            PreviewMouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                pressed = true; dragStart = PointToScreen(e.GetPosition(this)); dragOrigin = new Point(Left, Top);
            };
            PreviewMouseMove += delegate(object s, MouseEventArgs e)
            {
                if (!pressed || e.LeftButton != MouseButtonState.Pressed) return;
                Matrix m = PresentationSource.FromVisual(this).CompositionTarget.TransformFromDevice;
                Point now = PointToScreen(e.GetPosition(this));
                double dx = (now.X - dragStart.X) * m.M11, dy = (now.Y - dragStart.Y) * m.M22;
                if (!dragging && Math.Abs(dx) < 8 && Math.Abs(dy) < 8) return;
                if (!dragging) { dragging = true; CaptureMouse(); }
                Left = dragOrigin.X + dx; Top = dragOrigin.Y + dy;
                glass.Refresh();
            };
            PreviewMouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                pressed = false;
                if (!dragging) return;
                dragging = false; e.Handled = true;
                double k = PresentationSource.FromVisual(this).CompositionTarget.TransformFromDevice.M11;
                double mouse = PointToScreen(e.GetPosition(this)).X * k, sw = SystemParameters.PrimaryScreenWidth;
                ReleaseMouseCapture();
                string next = mouse < sw * 0.15 ? "left" : mouse > sw * 0.85 ? "right" : "bottom";
                if (next == "bottom")
                {
                    offset = Vertical ? mouse - sw / 2 : Left + ActualWidth / 2 - sw / 2;
                    Config.Set("dock.offset", offset.ToString(System.Globalization.CultureInfo.InvariantCulture));
                }
                if (next != side) SetSide(next); else { Place(); Later(); }
            };
        }

        // Baslat menusunun acilacagi yer (dock'un yaninda/ustunde).
        internal Point MenuPosition(double width, double height)
        {
            double sw = SystemParameters.PrimaryScreenWidth, sh = SystemParameters.PrimaryScreenHeight, bar = BarHeight * Size + 16;
            if (side == "left") return new Point(bar + 8, Math.Max(8, (sh - height) / 2));
            if (side == "right") return new Point(sw - bar - width - 16, Math.Max(8, (sh - height) / 2));
            double x = IsVisible ? Left + 20 : (sw - width) / 2;
            return new Point(Math.Max(8, Math.Min(sw - width - 8, x)), Math.Max(8, sh - height - bar - 8));
        }

        void Minimize()
        {
            WorkArea.Restore();
            Hide();
            logo = new LogoWindow(Unminimize);
            logo.Show();
        }

        void Unminimize()
        {
            logo.Close(); logo = null;
            Show();
            Later();
        }

        void Later() { Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(glass.Refresh)); }

        void Tick()
        {
            ticks++;
            IntPtr fg = Native.GetForegroundWindow();
            int pid; Native.GetWindowThreadProcessId(fg, out pid);
            if (pid != Process.GetCurrentProcess().Id) lastForeground = fg;
            // Her zaman onde kal. Kendi menumuz/panelimiz acikken dokunma.
            if (WindowState != WindowState.Normal) WindowState = WindowState.Normal;
            if (logo != null && pid != Process.GetCurrentProcess().Id) logo.StayOnTop();
            if (pid != Process.GetCurrentProcess().Id && DateTime.Now > SystemTaskbar.PeekUntil)
                Native.SetWindowPos(handle, (IntPtr)(-1), 0, 0, 0, 0, 0x13);
            if (ticks % 10 == 0) WorkArea.Keep();
            // Yer ayirinca Windows dock'u yukari itebiliyor; en alta geri koy.
            Point t = Target();
            if (!dragging && (Math.Abs(Top - t.Y) > 1 || Math.Abs(Left - t.X) > 1)) { Place(); Later(); }
            SystemTaskbar.KeepHidden();
            if (ticks % 5 == 0) { RefreshApps(); UpdateTexts(); }
            if (ticks % 20 == 0) Media.Poll();
            if (ticks % 15 == 0) Notify.Poll();
            if (ticks % 100 == 0) glass.Refresh();
            if (ticks % 9000 == 0) Weather.Fetch();
        }

        // ---------- icerik ----------
        void Build()
        {
            Brush fg = Theme.Current.Text;
            bool v = Vertical;
            Thickness gap = v ? new Thickness(0, 10, 0, 0) : new Thickness(14, 0, 0, 0);
            row.Children.Clear();
            signature = "";
            TextBlock startIcon = Ui.Glyph("\uE71D", 22); startIcon.Foreground = fg;
            Border start = Ui.Button(startIcon, 48, 48, new SolidColorBrush(Color.FromArgb(35, 255, 255, 255)), delegate { StartMenu.Toggle(this); });
            start.ToolTip = "Başlat"; start.VerticalAlignment = VerticalAlignment.Center; start.HorizontalAlignment = HorizontalAlignment.Center;
            start.Margin = v ? new Thickness(0, 0, 0, 6) : new Thickness(0, 0, 8, 0);
            row.Children.Add(start);
            row.Children.Add(apps);

            weatherText = Ui.Text("", v ? 13 : 15, false); weatherText.Foreground = fg;
            weatherText.HorizontalAlignment = HorizontalAlignment.Center; weatherText.TextAlignment = TextAlignment.Center;
            Border w = Ui.Button(weatherText, v ? 66 : 124, v ? 52 : 58, new SolidColorBrush(Color.FromArgb(22, 255, 255, 255)), delegate { Open("https://www.google.com/search?q=hava+durumu+" + Uri.EscapeDataString(Weather.City)); });
            w.BorderBrush = new SolidColorBrush(Color.FromArgb(50, 255, 255, 255)); w.BorderThickness = new Thickness(1);
            w.Margin = gap;
            row.Children.Add(w);

            mediaCard = new Border();
            mediaCard.CornerRadius = new CornerRadius(28);
            mediaCard.VerticalAlignment = VerticalAlignment.Center; mediaCard.HorizontalAlignment = HorizontalAlignment.Center;
            trackTitle = Ui.Text("", 15, true); trackArtist = Ui.Text("", 12.5, true);
            trackTitle.Foreground = Brushes.White; trackArtist.Foreground = new SolidColorBrush(Color.FromRgb(200, 200, 205));
            StackPanel controls = Ui.Controls(Brushes.White, out playIcon);
            if (v)
            {
                // Dar dock: sadece kapak arka plani ve dugmeler.
                controls.Orientation = Orientation.Vertical;
                mediaCard.Width = 56; mediaCard.Padding = new Thickness(0, 6, 0, 6);
                mediaCard.Margin = new Thickness(0, 10, 0, 6);
                mediaCard.Child = controls;
            }
            else
            {
                mediaCard.Width = 358; mediaCard.Height = 70; mediaCard.Margin = new Thickness(14, 0, 14, 0);
                Grid g = new Grid(); g.Margin = new Thickness(20, 0, 10, 0);
                g.ColumnDefinitions.Add(new ColumnDefinition());
                ColumnDefinition auto = new ColumnDefinition(); auto.Width = GridLength.Auto; g.ColumnDefinitions.Add(auto);
                StackPanel info = new StackPanel(); info.VerticalAlignment = VerticalAlignment.Center;
                info.Children.Add(trackTitle); info.Children.Add(trackArtist);
                g.Children.Add(info);
                Grid.SetColumn(controls, 1); g.Children.Add(controls);
                mediaCard.Child = g;
            }
            row.Children.Add(mediaCard);

            // ^ : gizli tepsi ikonlari icin Windows taskbar'i 8 sn gosterir.
            row.Children.Add(TrayButton("\uE70E", "Windows tepsisini göster", fg, SystemTaskbar.Peek));
            row.Children.Add(TrayButton("\uE701", "Ağ ayarları", fg, delegate { Open("ms-settings:network"); }));
            row.Children.Add(TrayButton("\uE767", "Ses", fg, delegate { Open("sndvol.exe"); }));

            StackPanel time = new StackPanel(); time.VerticalAlignment = VerticalAlignment.Center;
            time.MinWidth = v ? 66 : 92; time.Margin = v ? gap : new Thickness(14, 0, 4, 0);
            time.Background = Brushes.Transparent; time.Cursor = Cursors.Hand;
            clock = Ui.Text("", 14, true); date = Ui.Text("", v ? 11 : 13, true);
            clock.Foreground = fg; date.Foreground = fg;
            clock.HorizontalAlignment = date.HorizontalAlignment = v ? HorizontalAlignment.Center : HorizontalAlignment.Right;
            time.Children.Add(clock); time.Children.Add(date);
            time.MouseLeftButtonUp += delegate { Open("ms-settings:dateandtime"); };
            row.Children.Add(time);
            row.Children.Add(TrayButton("\uE9E9", "Kontrol paneli", fg, delegate
            {
                double bar = BarHeight * Size;
                if (side == "left") ControlPanel.Toggle(Left + bar + 386, Top + ActualHeight - 20);
                else if (side == "right") ControlPanel.Toggle(Left + ActualWidth - bar - 10, Top + ActualHeight - 20);
                else ControlPanel.Toggle(Left + ActualWidth - 20, Top + TopSpace * Size - 10);
            }));
            Border small = TrayButton("\uE921", "Tasky'yi küçült", fg, Minimize);
            small.Margin = v ? new Thickness(0, 4, 0, 0) : new Thickness(6, 0, 0, 0);
            row.Children.Add(small);

            RefreshApps(); UpdateTexts();
        }

        Border TrayButton(string glyph, string tip, Brush fg, Action click)
        {
            TextBlock t = Ui.Glyph(glyph, 16); t.Foreground = fg;
            Border b = Ui.Button(t, 34, 34, Brushes.Transparent, click);
            b.ToolTip = tip;
            return b;
        }

        void UpdateTexts()
        {
            if (clock == null) return;
            clock.Text = DateTime.Now.ToString("HH:mm");
            date.Text = DateTime.Now.ToString(Vertical ? "dd'/'MM" : "dd'/'MM'/'yyyy");
            weatherText.Text = "\u2601" + (Vertical ? "\n" : "  ") + Weather.Temp;
            mediaCard.ToolTip = Vertical && Media.Title.Length > 0 ? Media.Title + "\n" + Media.Artist : null;
            trackTitle.Text = Media.Title.Length > 0 ? Media.Title : "Müzik çalmıyor";
            trackArtist.Text = Media.Artist;
            playIcon.Text = Media.Playing ? "\uE769" : "\uE768";
            ImageBrush old = mediaCard.Background as ImageBrush;
            if (Media.Art == null) mediaCard.Background = new SolidColorBrush(Color.FromArgb(235, 16, 18, 20));
            else if (old == null || old.ImageSource != Media.Art)
            {
                ImageBrush b = new ImageBrush(Media.Art); b.Stretch = Stretch.UniformToFill; b.Opacity = 0.55;
                mediaCard.Background = b;
            }
        }

        // ---------- uygulamalar ----------
        internal static string[] Pins
        {
            get
            {
                string saved = Config.Get("pins", null);
                if (saved != null) return saved.Split(new char[] { '|' }, StringSplitOptions.RemoveEmptyEntries);
                string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                string pf = Environment.GetEnvironmentVariable("ProgramW6432") ?? Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
                string discord = null;
                string dd = Path.Combine(local, "Discord");
                if (Directory.Exists(dd))
                    discord = Directory.GetDirectories(dd, "app-*").OrderByDescending(x => x).Select(x => Path.Combine(x, "Discord.exe")).FirstOrDefault(File.Exists);
                string[] found = new string[] {
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"),
                    Path.Combine(pf, @"BraveSoftware\Brave-Browser\Application\brave.exe"),
                    Path.Combine(local, @"Programs\Microsoft VS Code\Code.exe"),
                    discord,
                    Path.Combine(roaming, @"Spotify\Spotify.exe")
                }.Where(x => x != null && File.Exists(x)).ToArray();
                Config.Set("pins", string.Join("|", found));
                return found;
            }
        }

        internal static string PinPath(string pin) { return pin.StartsWith("app:") ? "shell:AppsFolder\\" + pin.Substring(pin.IndexOf('*') + 1) : pin; }
        static string PinName(string pin) { return pin.Substring(4, pin.IndexOf('*') - 4); }
        static string PinKey(string pin) { return pin.StartsWith("app:") ? "app:" + PinName(pin).ToLowerInvariant() : KeyOf(pin); }

        internal void AddPin(string pin)
        {
            List<string> pins = Pins.ToList();
            if (pins.Any(p => PinKey(p) == PinKey(pin))) return;
            pins.Add(pin);
            Config.Set("pins", string.Join("|", pins.ToArray()));
            signature = ""; RefreshApps();
        }

        static string KeyOf(string path) { return Path.GetFileName(path).ToLowerInvariant(); }

        List<AppEntry> Collect()
        {
            List<AppEntry> list = new List<AppEntry>();
            foreach (string p in Pins)
            {
                AppEntry a = new AppEntry(); a.Path = PinPath(p); a.Key = PinKey(p);
                a.Name = p.StartsWith("app:") ? PinName(p) : Path.GetFileNameWithoutExtension(p);
                if (a.Key == "explorer.exe") a.Name = "Dosya Gezgini";
                list.Add(a);
            }
            int me = Process.GetCurrentProcess().Id;
            Native.EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                if (!Native.IsWindowVisible(h)) return true;
                int ex = Native.GetWindowLong(h, -20);
                bool appWindow = (ex & 0x40000) != 0;
                if ((ex & 0x80) != 0 || (!appWindow && Native.GetWindow(h, 4) != IntPtr.Zero)) return true;
                int cloaked; Native.DwmGetWindowAttribute(h, 14, out cloaked, 4);
                if (cloaked != 0) return true;
                StringBuilder title = new StringBuilder(256); Native.GetWindowText(h, title, 256);
                if (title.Length == 0 || title.ToString() == "Program Manager") return true;
                int pid; Native.GetWindowThreadProcessId(h, out pid);
                if (pid == me) return true;
                string path = Native.ProcessPath(h);
                if (path == null) return true;
                string key = KeyOf(path);
                bool uwp = key == "applicationframehost.exe";
                if (uwp) key = title.ToString();
                string exeName = uwp ? title.ToString() : Path.GetFileNameWithoutExtension(path);
                AppEntry entry = list.FirstOrDefault(x => x.Key == key)
                    ?? list.FirstOrDefault(x => x.Key.StartsWith("app:") && Notify.Same(x.Name, exeName));
                if (entry == null)
                {
                    entry = new AppEntry(); entry.Key = key; entry.Path = path;
                    entry.Name = uwp ? title.ToString() : Path.GetFileNameWithoutExtension(path);
                    list.Add(entry);
                }
                entry.Windows.Add(h);
                return true;
            }, IntPtr.Zero);
            return list;
        }

        void RefreshApps()
        {
            List<AppEntry> list = Collect();
            string sig = string.Join(";", list.Select(a => a.Key + ":" + string.Join(",", a.Windows.Select(w => w.ToString()).OrderBy(x => x).ToArray()) + "#" + Notify.Count(a)).ToArray());
            if (sig == signature) return;
            signature = sig;
            apps.Children.Clear();
            foreach (AppEntry a in list) apps.Children.Add(AppButton(a));
        }

        UIElement AppButton(AppEntry app)
        {
            Grid g = new Grid(); g.Width = Vertical ? BarHeight : 64; g.Height = Vertical ? 58 : BarHeight; g.Background = Brushes.Transparent; g.Cursor = Cursors.Hand;
            Image img = new Image(); img.Source = Native.Icon(app.Path); img.Width = 48; img.Height = 48;
            img.RenderTransformOrigin = new Point(0.5, Vertical ? 0.5 : 0.8);
            ScaleTransform scale = new ScaleTransform(1, 1); img.RenderTransform = scale;
            g.Children.Add(img);
            if (app.Windows.Count > 0)
            {
                Ellipse dot = new Ellipse(); dot.Width = 5; dot.Height = 5; dot.Fill = Theme.Current.Text;
                if (Vertical)
                {
                    dot.HorizontalAlignment = side == "left" ? HorizontalAlignment.Left : HorizontalAlignment.Right;
                    dot.Margin = new Thickness(9, 0, 9, 0);
                }
                else { dot.VerticalAlignment = VerticalAlignment.Bottom; dot.Margin = new Thickness(0, 0, 0, 10); }
                g.Children.Add(dot);
            }
            int count = Notify.Count(app);
            if (count > 0)
            {
                TextBlock number = Ui.Text(count > 9 ? "9+" : count.ToString(), 11, true);
                number.Foreground = Brushes.White; number.HorizontalAlignment = HorizontalAlignment.Center;
                Border badge = new Border(); badge.MinWidth = 20; badge.Height = 20; badge.CornerRadius = new CornerRadius(10);
                badge.Background = new SolidColorBrush(Color.FromRgb(255, 59, 48)); badge.Child = number;
                badge.HorizontalAlignment = HorizontalAlignment.Right; badge.VerticalAlignment = VerticalAlignment.Top;
                badge.Margin = new Thickness(0, Vertical ? 0 : 14, Vertical ? 14 : 2, 0); badge.IsHitTestVisible = false;
                g.Children.Add(badge);
            }
            ToolTip tip = new ToolTip(); tip.Content = app.Name; tip.Placement = side == "left" ? PlacementMode.Right : side == "right" ? PlacementMode.Left : PlacementMode.Top;
            g.ToolTip = tip; ToolTipService.SetInitialShowDelay(g, 100);
            g.MouseEnter += delegate { Zoom(scale, 1.35); };
            g.MouseLeave += delegate { Zoom(scale, 1); };
            g.MouseLeftButtonUp += delegate { Activate(app); };
            g.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; OpenMenu(AppMenu(app)); };
            return g;
        }

        static void Zoom(ScaleTransform s, double to)
        {
            DoubleAnimation a = new DoubleAnimation(to, TimeSpan.FromMilliseconds(130));
            s.BeginAnimation(ScaleTransform.ScaleXProperty, a);
            s.BeginAnimation(ScaleTransform.ScaleYProperty, a);
        }

        void Activate(AppEntry app)
        {
            Notify.Seen(app); signature = "";
            if (app.Windows.Count == 0) { Open(app.Path); return; }
            int i = app.Windows.IndexOf(lastForeground);
            if (i >= 0 && app.Windows.Count == 1) { Native.ShowWindow(lastForeground, 6); lastForeground = IntPtr.Zero; return; }
            IntPtr target = app.Windows[i >= 0 ? app.Windows.Count - 1 : 0];
            if (Native.IsIconic(target)) Native.ShowWindow(target, 9);
            Native.SetForegroundWindow(target);
        }

        static void Open(string what)
        {
            try { ProcessStartInfo p = what.StartsWith("shell:") ? new ProcessStartInfo("explorer.exe", "\"" + what + "\"") : new ProcessStartInfo(what); p.UseShellExecute = true; Process.Start(p); }
            catch (Exception e) { MessageBox.Show("Açılamadı: " + what + "\n" + e.Message, "Tasky"); }
        }

        // ---------- menuler ----------
        void OpenMenu(ContextMenu m)
        {
            Native.SetForegroundWindow(handle);
            m.IsOpen = true;
        }

        ContextMenu AppMenu(AppEntry app)
        {
            ContextMenu m = new ContextMenu();
            m.Items.Add(Ui.Item("Yeni pencere aç", delegate { Open(app.Path); }));
            bool pinned = Pins.Any(p => PinKey(p) == app.Key);
            if (KeyOf(app.Path) != "applicationframehost.exe")
                m.Items.Add(Ui.Item(pinned ? "Sabitlemeyi kaldır" : "Dock'a sabitle", delegate
                {
                    List<string> pins = Pins.ToList();
                    if (pinned) pins.RemoveAll(p => PinKey(p) == app.Key); else pins.Add(app.Path);
                    Config.Set("pins", string.Join("|", pins.ToArray()));
                    signature = ""; RefreshApps();
                }));
            if (app.Windows.Count > 0)
                m.Items.Add(Ui.Item("Kapat", delegate { foreach (IntPtr h in app.Windows) Native.PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero); }));
            return m;
        }

        ContextMenu DockMenu()
        {
            ContextMenu m = new ContextMenu();
            MenuItem themes = Ui.Item("Tema", null);
            foreach (Theme t in Theme.All)
            {
                string name = t.Name;
                MenuItem i = Ui.Item(name, delegate { Theme.Select(name); });
                i.IsChecked = name == Theme.Current.Name;
                Ellipse swatch = new Ellipse(); swatch.Width = 14; swatch.Height = 14;
                swatch.Fill = new SolidColorBrush(Color.FromRgb(t.Tint.R, t.Tint.G, t.Tint.B));
                if (!i.IsChecked) i.Icon = swatch;
                themes.Items.Add(i);
            }
            m.Items.Add(themes);

            MenuItem position = Ui.Item("Konum", null);
            foreach (string[] o in new string[][] { new string[] { "bottom", "Alt" }, new string[] { "left", "Sol kenar" }, new string[] { "right", "Sağ kenar" } })
            {
                string value = o[0];
                MenuItem i = Ui.Item(o[1], delegate { SetSide(value); });
                i.IsChecked = side == value;
                position.Items.Add(i);
            }
            m.Items.Add(position);

            MenuItem widgets = Ui.Item("Widget'lar", null);
            foreach (string[] w in Widget.Types)
            {
                string id = w[0];
                MenuItem i = Ui.Item(w[1], delegate { Widget.Toggle(id); });
                i.IsChecked = Widget.IsOpen(id);
                widgets.Items.Add(i);
            }
            m.Items.Add(widgets);

            m.Items.Add(Ui.Item("Uygulama sabitle...", delegate
            {
                Microsoft.Win32.OpenFileDialog d = new Microsoft.Win32.OpenFileDialog();
                d.Filter = "Uygulama (*.exe)|*.exe";
                if (d.ShowDialog() != true) return;
                List<string> pins = Pins.ToList(); pins.Add(d.FileName);
                Config.Set("pins", string.Join("|", pins.ToArray()));
                signature = ""; RefreshApps();
            }));
            m.Items.Add(Ui.Item("Hava durumu şehri...", delegate
            {
                string city = Ui.Ask("Şehir", Config.Get("city", "Ankara"));
                if (string.IsNullOrEmpty(city)) return;
                try { if (!Weather.SetCity(city)) MessageBox.Show("Şehir bulunamadı.", "Tasky"); }
                catch (Exception e) { MessageBox.Show(e.Message, "Tasky"); }
            }));
            MenuItem startup = Ui.Item("Windows ile başlat", delegate { Program.SetStartup(!Program.StartsWithWindows); });
            startup.IsChecked = Program.StartsWithWindows;
            m.Items.Add(startup);
            m.Items.Add(Ui.Item("Tasky'yi küçült", Minimize));
            m.Items.Add(new Separator());

            MenuItem about = Ui.Item("About Tasky", null);
            about.Items.Add(Ui.Item("Tasky 9.0", null));
            about.Items.Add(Ui.Item("Stop Tasky", delegate { Application.Current.Shutdown(); }));
            m.Items.Add(about);
            return m;
        }
    }
}
