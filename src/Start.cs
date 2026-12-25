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

        public static void Toggle(string side)
        {
            if (current != null) { current.Dismiss(); return; }
            if ((DateTime.Now - closedAt).TotalMilliseconds < 250) return;
            current = new StartMenu(side);
            current.Show(); current.Activate();
            Native.SetForegroundWindow(new WindowInteropHelper(current).Handle);
            current.search.Focus();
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

        StartMenu(string side)
        {
            Load();
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
            ShowInTaskbar = false; Topmost = true; ResizeMode = ResizeMode.NoResize;
            Width = 420; Height = 520;
            double sw = SystemParameters.PrimaryScreenWidth, sh = SystemParameters.PrimaryScreenHeight;
            Left = side == "left" ? 100 : side == "right" ? sw - Width - 108 : (sw - Width) / 2;
            Top = side == "bottom" ? Math.Max(8, sh - Height - 100) : (sh - Height) / 2;

            Border card = new Border(); card.CornerRadius = new CornerRadius(26); card.Padding = new Thickness(14);
            card.Background = new SolidColorBrush(Color.FromArgb(238, 24, 24, 38));
            card.BorderBrush = new SolidColorBrush(Color.FromArgb(80, 255, 255, 255)); card.BorderThickness = new Thickness(1);
            DockPanel p = new DockPanel();

            search.FontSize = 16; search.Padding = new Thickness(8, 6, 8, 6); search.Margin = new Thickness(0, 0, 0, 10);
            search.Background = new SolidColorBrush(Color.FromRgb(45, 45, 62)); search.Foreground = Brushes.White;
            search.CaretBrush = Brushes.White; search.BorderThickness = new Thickness(0);
            search.TextChanged += delegate { Fill(); };
            DockPanel.SetDock(search, System.Windows.Controls.Dock.Top);
            p.Children.Add(search);

            StackPanel power = new StackPanel(); power.Orientation = Orientation.Horizontal;
            power.HorizontalAlignment = HorizontalAlignment.Center; power.Margin = new Thickness(0, 10, 0, 0);
            power.Children.Add(Power("\uE713", "Ayarlar", delegate { Start("ms-settings:", null); }));
            power.Children.Add(Power("\uE72E", "Kilitle", delegate { Start("rundll32.exe", "user32.dll,LockWorkStation"); }));
            power.Children.Add(Power("\uE708", "Uyku", delegate { Start("rundll32.exe", "powrprof.dll,SetSuspendState 0,1,0"); }));
            power.Children.Add(Power("\uE777", "Yeniden başlat", delegate { Confirm("Yeniden başlatılsın mı?", "/r /t 0"); }));
            power.Children.Add(Power("\uE7E8", "Kapat", delegate { Confirm("Bilgisayar kapatılsın mı?", "/s /t 0"); }));
            DockPanel.SetDock(power, System.Windows.Controls.Dock.Bottom);
            p.Children.Add(power);

            list.Background = Brushes.Transparent; list.BorderThickness = new Thickness(0);
            ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
            list.PreviewMouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                ListBoxItem item = ItemsControl.ContainerFromElement(list, (DependencyObject)e.OriginalSource) as ListBoxItem;
                if (item != null) Launch((App)item.Tag);
            };
            p.Children.Add(list);
            card.Child = p; Content = card;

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
