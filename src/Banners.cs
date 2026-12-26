using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Win32;

namespace Tasky
{
    // Windows'un kendi bildirim penceresini uygulama bazinda kapatir, cikista eski haline getirir.
    static class Banners
    {
        const string Root = @"Software\Microsoft\Windows\CurrentVersion\Notifications\Settings";
        static string State { get { return Path.Combine(Config.Dir, "banners.state"); } }

        public static void Hide(string aumid)
        {
            if (string.IsNullOrEmpty(aumid)) return;
            try
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Root + "\\" + aumid))
                {
                    object old = k.GetValue("ShowBanner");
                    if (old is int && (int)old == 0) return;
                    File.AppendAllText(State, aumid + "|" + (old is int ? (int)old : -1) + Environment.NewLine);
                    k.SetValue("ShowBanner", 0, RegistryValueKind.DWord);
                }
            }
            catch (Exception e) { Log.Write("banner: " + e.Message); }
        }
        public static void HideAll()
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Root))
                if (k != null) foreach (string name in k.GetSubKeyNames()) Hide(name);
        }
        public static void Restore()
        {
            try
            {
                if (!File.Exists(State)) return;
                foreach (string line in File.ReadAllLines(State))
                {
                    int i = line.LastIndexOf('|');
                    if (i < 1) continue;
                    using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Root + "\\" + line.Substring(0, i)))
                    {
                        int old = int.Parse(line.Substring(i + 1));
                        if (old < 0) k.DeleteValue("ShowBanner", false); else k.SetValue("ShowBanner", old, RegistryValueKind.DWord);
                    }
                }
                File.Delete(State);
            }
            catch (Exception e) { Log.Write("banner restore: " + e.Message); }
        }
    }
}
