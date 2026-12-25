using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace Tasky
{
    // Tasky kucultulunce sol alt kosede duran yari saydam logo.
    class LogoWindow : Window
    {
        IntPtr handle;

        public LogoWindow(Action open)
        {
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
            ShowInTaskbar = false; Topmost = true; ResizeMode = ResizeMode.NoResize; ShowActivated = false;
            Width = 52; Height = 52;
            Left = 12; Top = SystemParameters.PrimaryScreenHeight - Height - 12;
            Cursor = Cursors.Hand; ToolTip = "Tasky'yi aç"; Opacity = 0.6;

            Border tile = new Border(); tile.CornerRadius = new CornerRadius(16); tile.BorderThickness = new Thickness(1.2);
            tile.BorderBrush = new SolidColorBrush(Color.FromArgb(150, 255, 255, 255));
            tile.Background = new LinearGradientBrush(Color.FromRgb(70, 160, 255), Color.FromRgb(150, 100, 240), 45);
            // Logo: "T" harfi ve altinda kucuk bir dock.
            Grid g = new Grid();
            TextBlock t = Ui.Text("T", 26, true); t.Foreground = Brushes.White;
            t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 0, 0, 8);
            Border dock = new Border(); dock.Width = 28; dock.Height = 5; dock.CornerRadius = new CornerRadius(2.5);
            dock.Background = Brushes.White; dock.VerticalAlignment = VerticalAlignment.Bottom; dock.Margin = new Thickness(0, 0, 0, 7);
            g.Children.Add(t); g.Children.Add(dock);
            tile.Child = g;
            Content = tile;

            MouseEnter += delegate { Opacity = 1; };
            MouseLeave += delegate { Opacity = 0.6; };
            MouseLeftButtonUp += delegate { open(); };
            SourceInitialized += delegate
            {
                handle = new WindowInteropHelper(this).Handle;
                Native.SetWindowLong(handle, -20, Native.GetWindowLong(handle, -20) | 0x80);
            };
        }

        public void StayOnTop() { Native.SetWindowPos(handle, (IntPtr)(-1), 0, 0, 0, 0, 0x13); }
    }
}
