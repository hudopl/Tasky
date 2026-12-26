using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Tasky
{
    static class Native
    {
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int W, H; }
        [StructLayout(LayoutKind.Sequential)] public struct APPBARDATA { public int cbSize; public IntPtr hWnd; public int msg; public int edge; public RECT rc; public IntPtr lParam; }
        [StructLayout(LayoutKind.Sequential)] public struct BITMAPINFOHEADER { public int size, width, height; public short planes, bits; public int compression, sizeImage, xppm, yppm, used, important; }

        [DllImport("user32.dll")] public static extern bool SetLayeredWindowAttributes(IntPtr h, int key, byte alpha, int flags);
        public delegate bool EnumProc(IntPtr h, IntPtr p);
        [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc cb, IntPtr p);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder s, int max);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int max);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string cls, string title);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, int cmd);
        [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr h, int i, int v);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtr")] static extern IntPtr SetPtr64(IntPtr h, int i, IntPtr v);
        [DllImport("user32.dll", EntryPoint = "SetWindowLong")] static extern int SetPtr32(IntPtr h, int i, int v);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);
        [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, int flags, IntPtr extra);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] public static extern int GetSystemMetrics(int i);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool SystemParametersInfo(int action, int p, ref RECT r, int flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool SystemParametersInfo(int action, int p, StringBuilder s, int flags);
        [DllImport("shell32.dll")] public static extern IntPtr SHAppBarMessage(int msg, ref APPBARDATA d);
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int v, int size);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(int access, bool inherit, int pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr h, int flags, StringBuilder s, ref int size);

        [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellItemImageFactory { [PreserveSig] int GetImage(SIZE size, int flags, out IntPtr hbm); }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
        static extern void SHCreateItemFromParsingName(string path, IntPtr bc, [MarshalAs(UnmanagedType.LPStruct)] Guid iid, [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory item);
        [DllImport("gdi32.dll")] static extern int GetDIBits(IntPtr dc, IntPtr bmp, int start, int lines, byte[] bits, ref BITMAPINFOHEADER bi, int usage);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);

        public static void SetOwner(IntPtr h, IntPtr owner)
        {
            if (IntPtr.Size == 8) SetPtr64(h, -8, owner); else SetPtr32(h, -8, owner.ToInt32());
        }

        public static string ProcessPath(IntPtr hwnd)
        {
            int pid; GetWindowThreadProcessId(hwnd, out pid);
            IntPtr p = OpenProcess(0x1000, false, pid);
            if (p == IntPtr.Zero) return null;
            StringBuilder s = new StringBuilder(1024); int n = s.Capacity;
            bool ok = QueryFullProcessImageName(p, 0, s, ref n);
            CloseHandle(p);
            return ok ? s.ToString() : null;
        }

        static readonly Dictionary<string, ImageSource> icons = new Dictionary<string, ImageSource>();
        public static ImageSource Icon(string path)
        {
            ImageSource cached;
            if (icons.TryGetValue(path, out cached)) return cached;
            ImageSource result = null;
            try
            {
                IShellItemImageFactory f;
                SHCreateItemFromParsingName(path, IntPtr.Zero, new Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), out f);
                IntPtr hbm; SIZE sz = new SIZE(); sz.W = 96; sz.H = 96;
                if (f.GetImage(sz, 0x4, out hbm) == 0)
                {
                    BITMAPINFOHEADER bi = new BITMAPINFOHEADER();
                    bi.size = 40; bi.width = 96; bi.height = -96; bi.planes = 1; bi.bits = 32;
                    byte[] px = new byte[96 * 96 * 4];
                    IntPtr dc = GetDC(IntPtr.Zero);
                    GetDIBits(dc, hbm, 0, 96, px, ref bi, 0);
                    ReleaseDC(IntPtr.Zero, dc); DeleteObject(hbm);
                    result = BitmapSource.Create(96, 96, 96, 96, PixelFormats.Pbgra32, null, px, 96 * 4);
                    result.Freeze();
                }
            }
            catch (Exception e) { Log.Write("icon " + path + ": " + e.Message); }
            icons[path] = result;
            return result;
        }
    }

    static class Log
    {
        public static void Write(string s)
        {
            try { File.AppendAllText(Path.Combine(Config.Dir, "log.txt"), DateTime.Now + "  " + s + Environment.NewLine); }
            catch { }
        }
    }

    static class Config
    {
        public static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Tasky");
        static readonly Dictionary<string, string> data = new Dictionary<string, string>();
        static string FilePath { get { return Path.Combine(Dir, "settings.ini"); } }

        public static void Load()
        {
            Directory.CreateDirectory(Dir);
            if (!File.Exists(FilePath)) return;
            foreach (string line in File.ReadAllLines(FilePath, Encoding.UTF8))
            {
                int i = line.IndexOf('=');
                if (i > 0) data[line.Substring(0, i)] = line.Substring(i + 1);
            }
        }
        public static string Get(string key, string def) { string v; return data.TryGetValue(key, out v) ? v : def; }
        public static void Set(string key, string value)
        {
            data[key] = value;
            List<string> lines = new List<string>();
            foreach (KeyValuePair<string, string> kv in data) lines.Add(kv.Key + "=" + kv.Value);
            try { File.WriteAllLines(FilePath, lines.ToArray(), Encoding.UTF8); } catch (Exception e) { Log.Write(e.Message); }
        }
    }

    // Windows'un kendi taskbar'ini gizler ve cikista eski haline getirir.
    static class SystemTaskbar
    {
        static string StateFile { get { return Path.Combine(Config.Dir, "taskbar.state"); } }
        public static DateTime PeekUntil = DateTime.MinValue;

        static int GetState()
        {
            Native.APPBARDATA d = new Native.APPBARDATA(); d.cbSize = Marshal.SizeOf(d);
            return (int)Native.SHAppBarMessage(4, ref d);
        }
        static void SetState(int s)
        {
            Native.APPBARDATA d = new Native.APPBARDATA(); d.cbSize = Marshal.SizeOf(d);
            d.hWnd = Native.FindWindow("Shell_TrayWnd", null); d.lParam = (IntPtr)s;
            Native.SHAppBarMessage(10, ref d);
        }
        static void Apply(IntPtr h, bool show)
        {
            int ex = Native.GetWindowLong(h, -20);
            if (show)
            {
                Native.SetLayeredWindowAttributes(h, 0, 255, 2);
                Native.SetWindowLong(h, -20, ex & ~(0x80000 | 0x20));
                Native.ShowWindow(h, 5);
                return;
            }
            if ((ex & (0x80000 | 0x20)) != (0x80000 | 0x20))
            {
                Native.SetWindowLong(h, -20, ex | 0x80000 | 0x20);
                Native.SetLayeredWindowAttributes(h, 0, 0, 2);
            }
            if (Native.IsWindowVisible(h)) Native.ShowWindow(h, 0);
        }
        static void Show(bool show)
        {
            IntPtr main = Native.FindWindow("Shell_TrayWnd", null);
            if (main != IntPtr.Zero) Apply(main, show);
            IntPtr h = IntPtr.Zero;
            while ((h = Native.FindWindowEx(IntPtr.Zero, h, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero) Apply(h, show);
        }
        public static void Hide()
        {
            // Onceki cokme sonrasi dosya duruyorsa asil durumu koru.
            if (!File.Exists(StateFile)) File.WriteAllText(StateFile, GetState().ToString());
            SetState(1);
            Show(false);
        }
        public static void KeepHidden() { if (DateTime.Now > PeekUntil) Show(false); }
        public static void Peek() { PeekUntil = DateTime.Now.AddSeconds(8); Show(true); }
        public static void Restore()
        {
            // Hic gizlenmediyse kullanicinin ayarina dokunma.
            if (!File.Exists(StateFile)) { Show(true); return; }
            int s = 0;
            try { if (File.Exists(StateFile)) { int.TryParse(File.ReadAllText(StateFile), out s); File.Delete(StateFile); } }
            catch (Exception e) { Log.Write(e.Message); }
            SetState(s);
            Show(true);
        }
    }

    // Pencereler dock'un altinda kalmasin diye Windows'a "AppBar" olarak yer ayirtir.
    static class WorkArea
    {
        static IntPtr owner, shell;
        static int height;

        static Native.APPBARDATA Data()
        {
            Native.APPBARDATA d = new Native.APPBARDATA(); d.cbSize = Marshal.SizeOf(d);
            d.hWnd = owner; d.msg = 0x8001; d.edge = 3;
            return d;
        }
        public static void Reserve(IntPtr window, int bottomPixels)
        {
            owner = window; height = bottomPixels; shell = Native.FindWindow("Shell_TrayWnd", null);
            Native.APPBARDATA d = Data();
            Native.SHAppBarMessage(0, ref d);
            d.rc.R = Native.GetSystemMetrics(0); d.rc.B = Native.GetSystemMetrics(1); d.rc.T = d.rc.B - height;
            Native.SHAppBarMessage(2, ref d);
            d.rc.T = d.rc.B - height;
            Native.SHAppBarMessage(3, ref d);
        }
        // Sadece explorer yeniden baslarsa tekrar kaydol.
        public static void Keep()
        {
            IntPtr now = Native.FindWindow("Shell_TrayWnd", null);
            if (owner != IntPtr.Zero && now != IntPtr.Zero && now != shell) Reserve(owner, height);
        }
        public static void Full()
        {
            Native.RECT r = new Native.RECT();
            r.R = Native.GetSystemMetrics(0); r.B = Native.GetSystemMetrics(1);
            Native.SystemParametersInfo(0x2F, 0, ref r, 2);
        }
        public static void Restore()
        {
            if (owner == IntPtr.Zero) return;
            Native.APPBARDATA d = Data();
            Native.SHAppBarMessage(1, ref d);
            owner = IntPtr.Zero;
        }
    }
}
