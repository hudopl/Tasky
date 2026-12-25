using System;
using System.Globalization;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;

namespace Tasky
{
    // Spotify, tarayici vb. calan medyayi Windows medya oturumundan okur.
    static class Media
    {
        public static volatile string Title = "", Artist = "";
        public static volatile bool Playing;
        public static volatile BitmapImage Art;
        public static event Action Changed;
        static object manager;
        static int busy;
        static string artKey = "";
        static int artTries;

        public static void Key(byte vk) { Native.keybd_event(vk, 0, 1, IntPtr.Zero); Native.keybd_event(vk, 0, 3, IntPtr.Zero); }
        public static void Previous() { Key(0xB1); }
        public static void Toggle() { Key(0xB3); }
        public static void Next() { Key(0xB0); }

        static Type WinRT(string name, string ns) { return Type.GetType(ns + "." + name + ", " + ns + ", ContentType=WindowsRuntime", true); }
        static object Call(Type t, object o, string method) { return t.GetMethod(method, Type.EmptyTypes).Invoke(o, null); }
        static object Prop(Type t, object o, string name) { return t.GetProperty(name).GetValue(o, null); }

        internal static object Await(object op, Type result)
        {
            Assembly a = Assembly.Load("System.Runtime.WindowsRuntime, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089");
            foreach (MethodInfo m in a.GetType("System.WindowsRuntimeSystemExtensions").GetMethods())
            {
                ParameterInfo[] ps = m.GetParameters();
                if (m.Name != "AsTask" || !m.IsGenericMethod || ps.Length != 1 || ps[0].ParameterType.Name != "IAsyncOperation`1") continue;
                Task task = (Task)m.MakeGenericMethod(result).Invoke(null, new object[] { op });
                if (!task.Wait(3000)) return null;
                return task.GetType().GetProperty("Result").GetValue(task, null);
            }
            return null;
        }

        public static void Poll()
        {
            if (Interlocked.Exchange(ref busy, 1) == 1) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try { Read(); }
                catch (Exception e) { manager = null; Log.Write("media: " + e.Message); }
                finally { busy = 0; }
                if (Changed != null) Changed();
            });
        }

        static void Read()
        {
            const string ns = "Windows.Media.Control";
            Type mt = WinRT("GlobalSystemMediaTransportControlsSessionManager", ns);
            Type st = WinRT("GlobalSystemMediaTransportControlsSession", ns);
            Type pt = WinRT("GlobalSystemMediaTransportControlsSessionMediaProperties", ns);
            Type it = WinRT("GlobalSystemMediaTransportControlsSessionPlaybackInfo", ns);
            if (manager == null) manager = Await(mt.GetMethod("RequestAsync").Invoke(null, null), mt);
            if (manager == null) return;
            object session = Call(mt, manager, "GetCurrentSession");
            if (session == null) { Title = ""; Artist = ""; Playing = false; Art = null; artKey = ""; return; }
            object info = Call(st, session, "GetPlaybackInfo");
            Playing = Prop(it, info, "PlaybackStatus").ToString() == "Playing";
            object props = Await(Call(st, session, "TryGetMediaPropertiesAsync"), pt);
            if (props == null) return;
            Title = (string)Prop(pt, props, "Title");
            Artist = (string)Prop(pt, props, "Artist");
            string key = Title + "|" + Artist;
            if (key != artKey) { artKey = key; artTries = 0; Art = null; }
            if (Art != null || artTries >= 4) return;
            artTries++;
            object thumb = Prop(pt, props, "Thumbnail");
            if (thumb == null) return;
            Type refType = WinRT("IRandomAccessStreamReference", "Windows.Storage.Streams");
            Type streamType = WinRT("IRandomAccessStreamWithContentType", "Windows.Storage.Streams");
            object ras = Await(Call(refType, thumb, "OpenReadAsync"), streamType);
            if (ras == null) return;
            Assembly a = Assembly.Load("System.Runtime.WindowsRuntime, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089");
            foreach (MethodInfo m in a.GetType("System.IO.WindowsRuntimeStreamExtensions").GetMethods())
            {
                if (m.Name != "AsStreamForRead" || m.GetParameters().Length != 1) continue;
                using (Stream s = (Stream)m.Invoke(null, new object[] { ras }))
                {
                    MemoryStream copy = new MemoryStream();
                    s.CopyTo(copy); copy.Position = 0;
                    BitmapImage bi = new BitmapImage();
                    bi.BeginInit(); bi.CacheOption = BitmapCacheOption.OnLoad; bi.StreamSource = copy; bi.EndInit(); bi.Freeze();
                    Art = bi;
                }
                break;
            }
        }
    }

    // Hava durumu: open-meteo.com (anahtar gerekmez).
    static class Weather
    {
        public static volatile string Temp = "--°C", Text = "Yükleniyor", City = "Ankara";
        public static event Action Changed;

        public static void Fetch()
        {
            if (Config.Get("weather", "1") == "0") { Text = "Kapalı (ayar)"; return; }
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    City = Config.Get("city", "Ankara");
                    string lat = Config.Get("lat", "39.93"), lon = Config.Get("lon", "32.86");
                    string json = Download("https://api.open-meteo.com/v1/forecast?latitude=" + lat + "&longitude=" + lon + "&current=temperature_2m,weather_code");
                    Match t = Regex.Match(json, "\"temperature_2m\":(-?[0-9.]+)");
                    Match c = Regex.Match(json, "\"weather_code\":([0-9]+)");
                    if (t.Success) Temp = Math.Round(double.Parse(t.Groups[1].Value, CultureInfo.InvariantCulture)) + "°C";
                    if (c.Success) Text = Describe(int.Parse(c.Groups[1].Value));
                }
                catch (Exception e) { Text = "Bağlantı yok"; Log.Write("weather: " + e.Message); }
                if (Changed != null) Changed();
            });
        }

        // Sehir adindan koordinat bulur.
        public static bool SetCity(string name)
        {
            string json = Download("https://geocoding-api.open-meteo.com/v1/search?count=1&language=tr&name=" + Uri.EscapeDataString(name));
            Match lat = Regex.Match(json, "\"latitude\":(-?[0-9.]+)");
            Match lon = Regex.Match(json, "\"longitude\":(-?[0-9.]+)");
            Match n = Regex.Match(json, "\"name\":\"([^\"]+)\"");
            if (!lat.Success || !lon.Success) return false;
            Config.Set("city", n.Success ? n.Groups[1].Value : name);
            Config.Set("lat", lat.Groups[1].Value);
            Config.Set("lon", lon.Groups[1].Value);
            Fetch();
            return true;
        }

        static string Download(string url)
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            using (WebClient w = new WebClient()) { w.Encoding = Encoding.UTF8; return w.DownloadString(url); }
        }

        static string Describe(int c)
        {
            if (c == 0) return "Açık";
            if (c <= 2) return "Parçalı bulutlu";
            if (c == 3) return "Kapalı";
            if (c <= 48) return "Sisli";
            if (c <= 67) return "Yağmurlu";
            if (c <= 77) return "Karlı";
            if (c <= 82) return "Sağanak";
            if (c <= 86) return "Kar sağanağı";
            return "Fırtına";
        }
    }
}
