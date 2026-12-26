using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Tasky
{
    static class Ui
    {
        public static TextBlock Text(string s, double size, bool bold)
        {
            TextBlock t = new TextBlock();
            t.Text = s; t.FontSize = size;
            t.FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
            t.FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal;
            t.TextTrimming = TextTrimming.CharacterEllipsis;
            t.VerticalAlignment = VerticalAlignment.Center;
            return t;
        }
        public static TextBlock Glyph(string code, double size)
        {
            TextBlock t = Text(code, size, false);
            t.FontFamily = new FontFamily("Segoe MDL2 Assets");
            t.HorizontalAlignment = HorizontalAlignment.Center;
            return t;
        }
        // Tiklanabilir yuvarlak alan.
        public static Border Button(UIElement child, double w, double h, Brush background, Action click)
        {
            Border b = new Border();
            b.Width = w; b.Height = h; b.CornerRadius = new CornerRadius(h / 2);
            b.Background = background; b.Child = child; b.Cursor = Cursors.Hand;
            b.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; };
            b.MouseEnter += delegate { b.Opacity = 0.75; };
            b.MouseLeave += delegate { b.Opacity = 1; };
            b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; click(); };
            return b;
        }
        public static StackPanel Controls(Brush fg, out TextBlock playIcon)
        {
            StackPanel p = new StackPanel(); p.Orientation = Orientation.Horizontal;
            TextBlock prev = Glyph("\uE892", 14), play = Glyph("\uE768", 14), next = Glyph("\uE893", 14);
            prev.Foreground = fg; next.Foreground = fg; play.Foreground = Brushes.White;
            p.Children.Add(Button(prev, 32, 32, Brushes.Transparent, Media.Previous));
            p.Children.Add(Button(play, 36, 36, new SolidColorBrush(Color.FromRgb(10, 132, 255)), Media.Toggle));
            p.Children.Add(Button(next, 32, 32, Brushes.Transparent, Media.Next));
            playIcon = play;
            return p;
        }
        public static MenuItem Item(string header, Action click)
        {
            MenuItem m = new MenuItem(); m.Header = header;
            if (click != null) m.Click += delegate { click(); };
            return m;
        }
        public static string Ask(string title, string initial)
        {
            Window w = new Window();
            w.Title = title; w.Width = 320; w.SizeToContent = SizeToContent.Height;
            w.WindowStartupLocation = WindowStartupLocation.CenterScreen; w.Topmost = true; w.ResizeMode = ResizeMode.NoResize;
            StackPanel p = new StackPanel(); p.Margin = new Thickness(12);
            TextBox box = new TextBox(); box.Text = initial;
            Button ok = new Button(); ok.Content = "Tamam"; ok.IsDefault = true; ok.Margin = new Thickness(0, 10, 0, 0);
            ok.Click += delegate { w.DialogResult = true; };
            p.Children.Add(box); p.Children.Add(ok); w.Content = p;
            w.Loaded += delegate { box.Focus(); box.SelectAll(); };
            return w.ShowDialog() == true ? box.Text.Trim() : null;
        }
    }
}
