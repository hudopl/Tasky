using System;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace Tasky
{
    class Theme
    {
        public string Name; public Color Tint; public double Blur; public bool Light;
        Theme(string name, byte a, byte r, byte g, byte b, double blur, bool light)
        { Name = name; Tint = Color.FromArgb(a, r, g, b); Blur = blur; Light = light; }

        public static readonly Theme[] All = {
            new Theme("Liquid Glass", 55, 190, 180, 210, 14, false),
            new Theme("Optical", 70, 70, 170, 175, 18, false),
            new Theme("Clear Glass", 25, 200, 220, 255, 4, false),
            new Theme("Deep Frost", 110, 90, 100, 130, 40, false),
            new Theme("Lagoon", 100, 30, 150, 175, 22, false),
            new Theme("Blush", 100, 210, 110, 135, 22, false),
            new Theme("Frost White", 190, 245, 245, 250, 35, true),
            new Theme("Beige", 180, 225, 205, 165, 30, true),
            new Theme("Obsidian", 205, 12, 12, 18, 30, false)
        };
        public static Theme Current
        {
            get { string n = Config.Get("theme", "Liquid Glass"); foreach (Theme t in All) if (t.Name == n) return t; return All[0]; }
        }
        public static event Action Changed;
        public static void Select(string name) { Config.Set("theme", name); if (Changed != null) Changed(); }
        public Brush Text { get { return new SolidColorBrush(Light ? Color.FromRgb(25, 25, 35) : Colors.White); } }
    }

    // Arkadaki duvar kagidinin bulanik kopyasini cizen cam panel.
    class GlassPanel : Grid
    {
        const double Pad = 40;
        static BitmapImage wallpaper;
        static string wallpaperKey;
        readonly Border blurred = new Border();
        readonly Border tint = new Border();
        readonly double radius;
        public readonly Grid Content = new Grid();

        public GlassPanel(double cornerRadius)
        {
            radius = cornerRadius;
            Canvas canvas = new Canvas();
            canvas.Children.Add(blurred);
            Children.Add(canvas);
            tint.CornerRadius = new CornerRadius(radius);
            tint.BorderThickness = new Thickness(1.2);
            LinearGradientBrush edge = new LinearGradientBrush();
            edge.StartPoint = new Point(0, 0); edge.EndPoint = new Point(0.3, 1);
            edge.GradientStops.Add(new GradientStop(Color.FromArgb(150, 255, 255, 255), 0));
            edge.GradientStops.Add(new GradientStop(Color.FromArgb(30, 255, 255, 255), 0.5));
            edge.GradientStops.Add(new GradientStop(Color.FromArgb(90, 255, 255, 255), 1));
            tint.BorderBrush = edge;
            Children.Add(tint);
            Children.Add(Content);
            SizeChanged += delegate { Clip = new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight), radius, radius); Refresh(); };
        }

        static void LoadWallpaper()
        {
            StringBuilder s = new StringBuilder(520);
            Native.SystemParametersInfo(0x73, s.Capacity, s, 0);
            string path = s.ToString();
            if (!File.Exists(path)) { wallpaper = null; wallpaperKey = null; return; }
            string key = path + File.GetLastWriteTimeUtc(path).Ticks;
            if (key == wallpaperKey) return;
            try
            {
                BitmapImage bi = new BitmapImage();
                bi.BeginInit();
                bi.CacheOption = BitmapCacheOption.OnLoad;
                bi.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
                bi.UriSource = new Uri(path);
                bi.EndInit(); bi.Freeze();
                wallpaper = bi; wallpaperKey = key;
            }
            catch (Exception e) { Log.Write("wallpaper: " + e.Message); wallpaper = null; }
        }

        public void Refresh()
        {
            if (ActualWidth <= 0 || PresentationSource.FromVisual(this) == null) return;
            Theme t = Theme.Current;
            tint.Background = new SolidColorBrush(t.Tint);
            LoadWallpaper();
            double w = ActualWidth + Pad * 2, h = ActualHeight + Pad * 2;
            blurred.Width = w; blurred.Height = h;
            Canvas.SetLeft(blurred, -Pad); Canvas.SetTop(blurred, -Pad);
            if (wallpaper == null) { blurred.Background = new SolidColorBrush(Color.FromArgb(170, 40, 40, 60)); return; }

            Window win = Window.GetWindow(this);
            Rect area = TransformToAncestor(win).TransformBounds(new Rect(-Pad, -Pad, w, h));
            double x = win.Left + area.X, y = win.Top + area.Y;
            double sw = SystemParameters.PrimaryScreenWidth, sh = SystemParameters.PrimaryScreenHeight;
            double scale = Math.Max(sw / wallpaper.Width, sh / wallpaper.Height);
            double offX = (wallpaper.Width * scale - sw) / 2, offY = (wallpaper.Height * scale - sh) / 2;
            ImageBrush b = new ImageBrush(wallpaper);
            b.ViewboxUnits = BrushMappingMode.Absolute;
            b.Viewbox = new Rect((x + offX) / scale, (y + offY) / scale, area.Width / scale, area.Height / scale);
            blurred.Background = b;
            BlurEffect fx = new BlurEffect(); fx.Radius = t.Blur;
            blurred.Effect = fx;
        }
    }
}
