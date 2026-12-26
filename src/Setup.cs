using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Tasky
{
    // Ilk acilista gelen "Tasky Kur" ekrani.
    class Setup : Window
    {
        public Setup()
        {
            Title = "Tasky Kur";
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize; Topmost = true;
            Width = 440; SizeToContent = SizeToContent.Height; WindowStartupLocation = WindowStartupLocation.CenterScreen;

            Border card = new Border(); card.CornerRadius = new CornerRadius(32); card.Padding = new Thickness(30);
            card.Background = new LinearGradientBrush(Color.FromRgb(40, 90, 190), Color.FromRgb(90, 55, 160), 45);
            card.BorderBrush = new SolidColorBrush(Color.FromArgb(120, 255, 255, 255)); card.BorderThickness = new Thickness(1.5);
            card.MouseLeftButtonDown += delegate { DragMove(); };
            StackPanel p = new StackPanel();

            p.Children.Add(White(Ui.Text("Tasky Kur", 30, true)));
            TextBlock intro = Note("Taskbar yerine Tasky. İzinleri seç, gerisini Tasky halletsin. Çıkmak istersen: dock > sağ tık > About Tasky > Stop Tasky.");
            intro.Margin = new Thickness(0, 6, 0, 14); p.Children.Add(intro);

            CheckBox notify = Option(p, "Bildirim izni", "Bildirimleri sağ altta baloncuk olarak gösterir ve Windows'un bildirim penceresini gizler. Bunun için Windows'un bildirim dosyası okunur. İçerik kaydedilmez, hiçbir yere gönderilmez.");
            CheckBox startup = Option(p, "Otomatik başlatma izni", "Bilgisayar açılınca Tasky kendiliğinden başlar.");
            p.Children.Add(Note("Tasky çalışırken Windows taskbar'ını gizler ve Win tuşu Tasky menüsünü açar."));

            TextBlock go = White(Ui.Text("Kur ve başlat", 15, true)); go.HorizontalAlignment = HorizontalAlignment.Center;
            go.Foreground = new SolidColorBrush(Color.FromRgb(40, 70, 160));
            Border ok = Ui.Button(go, 376, 46, Brushes.White, delegate
            {
                Config.Set("notify", notify.IsChecked == true ? "1" : "0");
                Program.SetStartup(startup.IsChecked == true);
                Config.Set("setup.done", "1");
                DialogResult = true;
            });
            ok.Margin = new Thickness(0, 20, 0, 0); p.Children.Add(ok);
            TextBlock cancel = Note("Vazgeç"); cancel.HorizontalAlignment = HorizontalAlignment.Center;
            cancel.Margin = new Thickness(0, 12, 0, 0); cancel.Cursor = Cursors.Hand;
            cancel.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; };
            cancel.MouseLeftButtonUp += delegate { DialogResult = false; };
            p.Children.Add(cancel);
            card.Child = p; Content = card;
        }

        static TextBlock White(TextBlock t) { t.Foreground = Brushes.White; return t; }
        static TextBlock Note(string s)
        {
            TextBlock t = White(Ui.Text(s, 12.5, false)); t.TextWrapping = TextWrapping.Wrap; t.Opacity = 0.85;
            return t;
        }
        static CheckBox Option(Panel parent, string title, string detail)
        {
            CheckBox c = new CheckBox(); c.IsChecked = true; c.Margin = new Thickness(0, 0, 0, 12);
            StackPanel s = new StackPanel(); s.Width = 340; s.Margin = new Thickness(8, -2, 0, 0);
            s.Children.Add(White(Ui.Text(title, 15, true))); s.Children.Add(Note(detail));
            c.Content = s; parent.Children.Add(c);
            return c;
        }
    }
}
