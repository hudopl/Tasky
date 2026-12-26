using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace Tasky
{
    // Win tusuna tek basina basilinca Tasky menusunu acar. Win+E, Win+D vb. aynen calisir.
    // Tasky kapaninca kanca da gider, Win tusu normale doner.
    static class WinKey
    {
        [StructLayout(LayoutKind.Sequential)] struct Data { public int vk, scan, flags, time; public IntPtr extra; }
        delegate IntPtr Proc(int code, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int id, Proc p, IntPtr module, int thread);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);

        static IntPtr hook;
        static Proc keep;
        static bool alone;
        static Action pressed;

        public static void Install(Action onPress)
        {
            pressed = onPress; keep = Handle;
            hook = SetWindowsHookEx(13, keep, GetModuleHandle(null), 0);
        }
        public static void Remove() { if (hook != IntPtr.Zero) UnhookWindowsHookEx(hook); hook = IntPtr.Zero; }

        static IntPtr Handle(int code, IntPtr w, IntPtr l)
        {
            if (code >= 0)
            {
                Data d = (Data)Marshal.PtrToStructure(l, typeof(Data));
                int msg = w.ToInt32();
                if ((d.flags & 0x10) == 0) // kendi urettigimiz tuslari yok say
                {
                    bool win = d.vk == 0x5B || d.vk == 0x5C;
                    bool down = msg == 0x100 || msg == 0x104;
                    if (down) alone = win;
                    else if (win && alone)
                    {
                        alone = false;
                        // Bos bir tus araya girince Windows baslat menusunu acmaz.
                        Native.keybd_event(0xE8, 0, 0, IntPtr.Zero);
                        Native.keybd_event(0xE8, 0, 2, IntPtr.Zero);
                        Native.keybd_event((byte)d.vk, 0, 3, IntPtr.Zero);
                        pressed();
                        return (IntPtr)1;
                    }
                }
            }
            return CallNextHookEx(hook, code, w, l);
        }
    }

    class StartMenu : Window
    {
        class App { public string Name, Path; }
        static List<App> all;
        static StartMenu current;
        static DateTime closedAt = DateTime.MinValue;
        readonly TextBox search = new TextBox();
        readonly ListBox list = new ListBox();
        bool closing;

        readonly DockWindow dock;
        GlassPanel glass;

        public static void Toggle(DockWindow owner)
        {
            if (current != null) { current.Dismiss(); return; }
            if ((DateTime.Now - closedAt).TotalMilliseconds < 250) return;
            current = new StartMenu(owner);
            current.Show(); current.Activate();
            Native.SetForegroundWindow(new WindowInteropHelper(current).Handle);
            current.search.Focus();
        }

        // AUMID -> uygulama adi (bildirimler icin).
        public static Dictionary<string, string> Names()
        {
            Load();
            Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (App a in all) map[a.Path] = a.Name;
            return map;
        }

        void Dismiss() { if (!closing) Close(); }

        static void Load()
        {
            if (all != null) return;
            List<App> found = new List<App>();
            try
            {
                dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
                dynamic folder = shell.NameSpace("shell:AppsFolder");
                foreach (dynamic item in folder.Items())
                {
                    App a = new App(); a.Name = (string)item.Name; a.Path = (string)item.Path;
                    found.Add(a);
                }
            }
            catch (Exception e) { Log.Write("apps: " + e.Message); }
            all = found.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        // Kontrol paneliyle ayni gorunum: cam zemin + yuvarlak kartlar.
        static Border Card(UIElement child)
        {
            Border b = new Border(); b.CornerRadius = new CornerRadius(18); b.Padding = new Thickness(10, 8, 10, 8);
            b.Margin = new Thickness(0, 8, 0, 0);
            b.Background = new SolidColorBrush(Color.FromArgb(18, 255, 255, 255));
            b.BorderBrush = new SolidColorBrush(Color.FromArgb(35, 255, 255, 255)); b.BorderThickness = new Thickness(1);
            b.Child = child;
            return b;
        }

        Border Tile(string glyph, string title, string sub, Action click)
        {
            StackPanel row = new StackPanel(); row.Orientation = Orientation.Horizontal;
            TextBlock icon = Ui.Glyph(glyph, 16); icon.Foreground = Brushes.White;
            row.Children.Add(Ui.Button(icon, 38, 38, new SolidColorBrush(Color.FromRgb(10, 132, 255)), click));
            StackPanel text = new StackPanel(); text.Margin = new Thickness(10, 0, 0, 0); text.VerticalAlignment = VerticalAlignment.Center;
            TextBlock a = Ui.Text(title, 13, true), c = Ui.Text(sub, 12, false);
            a.Foreground = Brushes.White; c.Foreground = Brushes.White;
            text.Children.Add(a); text.Children.Add(c); row.Children.Add(text);
            Border card = Card(row); card.Width = 174; card.Margin = new Thickness(0); card.Cursor = Cursors.Hand;
            card.MouseLeftButtonUp += delegate { Dismiss(); click(); };
            return card;
        }

        StartMenu(DockWindow owner)
        {
            dock = owner;
            Load();
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
            ShowInTaskbar = false; Topmost = true; ResizeMode = ResizeMode.NoResize;
            Width = 376; Height = Math.Min(540, SystemParameters.PrimaryScreenHeight - 130);
            Point at = owner.MenuPosition(Width, Height); Left = at.X; Top = at.Y;

            glass = new GlassPanel(30); Content = glass;
            Border shade = new Border(); shade.Background = new SolidColorBrush(Color.FromArgb(165, 20, 20, 36));
            glass.Content.Children.Add(shade);
            DockPanel p = new DockPanel(); p.Margin = new Thickness(10);
            glass.Content.Children.Add(p);

            StackPanel tiles = new StackPanel(); tiles.Orientation = Orientation.Horizontal;
            tiles.Children.Add(Tile("\uE8B7", "Dosyalar", "Gezgini aç", delegate { Start("explorer.exe", null); }));
            Border settings = Tile("\uE713", "Ayarlar", "Windows", delegate { Start("ms-settings:", null); });
            settings.Margin = new Thickness(8, 0, 0, 0); tiles.Children.Add(settings);
            DockPanel.SetDock(tiles, System.Windows.Controls.Dock.Top);
            p.Children.Add(tiles);

            Grid box = new Grid();
            TextBlock hint = Ui.Text("Uygulama ara", 15, false); hint.Foreground = new SolidColorBrush(Color.FromArgb(130, 255, 255, 255));
            hint.Margin = new Thickness(6, 0, 0, 0); hint.IsHitTestVisible = false;
            search.FontSize = 15; search.Padding = new Thickness(3, 3, 3, 3);
            search.Background = Brushes.Transparent; search.Foreground = Brushes.White;
            search.CaretBrush = Brushes.White; search.BorderThickness = new Thickness(0);
            search.TextChanged += delegate { hint.Visibility = search.Text.Length > 0 ? Visibility.Hidden : Visibility.Visible; Fill(); };
            box.Children.Add(search); box.Children.Add(hint);
            Border searchCard = Card(box);
            DockPanel.SetDock(searchCard, System.Windows.Controls.Dock.Top);
            p.Children.Add(searchCard);

            StackPanel power = new StackPanel(); power.Orientation = Orientation.Horizontal; power.HorizontalAlignment = HorizontalAlignment.Center;
            power.Children.Add(Power("\uE72E", "Kilitle", delegate { Start("rundll32.exe", "user32.dll,LockWorkStation"); }));
            power.Children.Add(Power("\uE708", "Uyku", delegate { Start("rundll32.exe", "powrprof.dll,SetSuspendState 0,1,0"); }));
            power.Children.Add(Power("\uE777", "Yeniden başlat", delegate { Confirm("Yeniden başlatılsın mı?", "/r /t 0"); }));
            power.Children.Add(Power("\uE7E8", "Kapat", delegate { Confirm("Bilgisayar kapatılsın mı?", "/s /t 0"); }));
            Border powerCard = Card(power);
            DockPanel.SetDock(powerCard, System.Windows.Controls.Dock.Bottom);
            p.Children.Add(powerCard);

            list.Background = Brushes.Transparent; list.BorderThickness = new Thickness(0);
            ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
            list.PreviewMouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                ListBoxItem item = ItemsControl.ContainerFromElement(list, (DependencyObject)e.OriginalSource) as ListBoxItem;
                if (item != null) Launch((App)item.Tag);
            };
            p.Children.Add(Card(list));

            PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Escape) { e.Handled = true; Dismiss(); }
                else if (e.Key == Key.Down || e.Key == Key.Up)
                {
                    e.Handled = true;
                    if (list.Items.Count == 0) return;
                    list.SelectedIndex = Math.Max(0, Math.Min(list.Items.Count - 1, list.SelectedIndex + (e.Key == Key.Down ? 1 : -1)));
                    list.ScrollIntoView(list.SelectedItem);
                }
                else if (e.Key == Key.Enter)
                {
                    e.Handled = true;
                    ListBoxItem item = list.SelectedItem as ListBoxItem;
                    if (item != null) Launch((App)item.Tag);
                }
            };
            Deactivated += delegate { Dismiss(); };
            Closing += delegate { closing = true; };
            Closed += delegate { current = null; closedAt = DateTime.Now; };
            Fill();
        }

        void Fill()
        {
            list.Items.Clear();
            string q = search.Text.Trim();
            foreach (App a in all.Where(x => x.Name.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0).Take(40))
            {
                StackPanel row = new StackPanel(); row.Orientation = Orientation.Horizontal;
                Image img = new Image(); img.Width = 28; img.Height = 28; img.Source = Native.Icon("shell:AppsFolder\\" + a.Path);
                TextBlock t = Ui.Text(a.Name, 14, false); t.Foreground = Brushes.White; t.Margin = new Thickness(12, 0, 0, 0); t.MaxWidth = 300;
                row.Children.Add(img); row.Children.Add(t);
                ListBoxItem item = new ListBoxItem(); item.Content = row; item.Tag = a; item.Padding = new Thickness(8, 5, 8, 5);
                ContextMenu menu = new ContextMenu();
                App chosen = a;
                menu.Items.Add(Ui.Item("Dock'a sabitle", delegate { dock.AddPin("app:" + chosen.Name + "*" + chosen.Path); }));
                item.ContextMenu = menu;
                list.Items.Add(item);
            }
            if (list.Items.Count > 0) list.SelectedIndex = 0;
        }

        void Launch(App a)
        {
            Dismiss();
            Start("explorer.exe", "shell:AppsFolder\\" + a.Path);
        }

        static void Start(string file, string args)
        {
            try { ProcessStartInfo s = new ProcessStartInfo(file, args ?? ""); s.UseShellExecute = true; Process.Start(s); }
            catch (Exception e) { Log.Write("start: " + e.Message); }
        }

        void Confirm(string question, string args)
        {
            Dismiss();
            if (MessageBox.Show(question, "Tasky", MessageBoxButton.YesNo) == MessageBoxResult.Yes) Start("shutdown.exe", args);
        }

        Border Power(string glyph, string tip, Action click)
        {
            TextBlock t = Ui.Glyph(glyph, 17); t.Foreground = Brushes.White;
            Border b = Ui.Button(t, 52, 40, new SolidColorBrush(Color.FromArgb(30, 255, 255, 255)), click);
            b.Margin = new Thickness(5, 0, 5, 0); b.ToolTip = tip;
            return b;
        }
    }
}
