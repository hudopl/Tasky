using System;
using System.Collections;
using System.Collections.Generic;
using System.Management;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

namespace Tasky
{
    // Ses (Core Audio)
    static class Audio
    {
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Enumerator { }

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IEnumerator
        {
            int EnumAudioEndpoints(int flow, int mask, out IntPtr list);
            int GetDefaultAudioEndpoint(int flow, int role, out IDevice device);
        }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDevice
        {
            int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o);
            int OpenPropertyStore(int access, out IStore store);
        }
        [StructLayout(LayoutKind.Sequential)] struct Key { public Guid fmt; public int pid; }
        [StructLayout(LayoutKind.Sequential)] struct Variant { public short vt, r1, r2, r3; public IntPtr p, p2; }
        [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IStore
        {
            int GetCount(out int count);
            int GetAt(int i, out Key key);
            int GetValue(ref Key key, out Variant value);
        }
        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IVolume
        {
            int RegisterControlChangeNotify(IntPtr n);
            int UnregisterControlChangeNotify(IntPtr n);
            int GetChannelCount(out int c);
            int SetMasterVolumeLevel(float db, IntPtr ctx);
            int SetMasterVolumeLevelScalar(float level, IntPtr ctx);
            int GetMasterVolumeLevel(out float db);
            int GetMasterVolumeLevelScalar(out float level);
        }
        [DllImport("ole32.dll")] static extern int PropVariantClear(ref Variant v);

        static IDevice Device()
        {
            IDevice d;
            ((IEnumerator)new Enumerator()).GetDefaultAudioEndpoint(0, 1, out d);
            return d;
        }
        static IVolume Endpoint()
        {
            Guid iid = typeof(IVolume).GUID; object o;
            Device().Activate(ref iid, 23, IntPtr.Zero, out o);
            return (IVolume)o;
        }
        public static double Get()
        {
            try { float v; Endpoint().GetMasterVolumeLevelScalar(out v); return v; }
            catch (Exception e) { Log.Write("volume: " + e.Message); return -1; }
        }
        public static void Set(double v)
        {
            try { Endpoint().SetMasterVolumeLevelScalar((float)v, IntPtr.Zero); }
            catch (Exception e) { Log.Write("volume: " + e.Message); }
        }
        public static string DeviceName()
        {
            try
            {
                IStore s; Device().OpenPropertyStore(0, out s);
                Key k = new Key(); k.fmt = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"); k.pid = 14;
                Variant v; s.GetValue(ref k, out v);
                string name = v.vt == 31 ? Marshal.PtrToStringUni(v.p) : null;
                PropVariantClear(ref v);
                return name ?? "Hoparlör";
            }
            catch { return "Hoparlör"; }
        }
    }

    // Parlaklik (WMI): genelde sadece laptop ekraninda calisir.
    static class Brightness
    {
        public static double Get()
        {
            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher("root\\WMI", "SELECT CurrentBrightness FROM WmiMonitorBrightness"))
                    foreach (ManagementObject o in s.Get()) return Convert.ToInt32(o["CurrentBrightness"]) / 100.0;
            }
            catch { }
            return -1;
        }
        public static void Set(double v)
        {
            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher("root\\WMI", "SELECT * FROM WmiMonitorBrightnessMethods"))
                    foreach (ManagementObject o in s.Get()) o.InvokeMethod("WmiSetBrightness", new object[] { (uint)1, (byte)Math.Round(v * 100) });
            }
            catch (Exception e) { Log.Write("brightness: " + e.Message); }
        }
    }

    // Wi-Fi ve Bluetooth ac/kapat (Windows.Devices.Radios)
    static class Radios
    {
        static Type RadioType { get { return Type.GetType("Windows.Devices.Radios.Radio, Windows.Devices.Radios, ContentType=WindowsRuntime", true); } }

        static List<object> Find(string kind)
        {
            Type t = RadioType;
            List<object> found = new List<object>();
            object list = Media.Await(t.GetMethod("GetRadiosAsync").Invoke(null, null), typeof(IReadOnlyList<>).MakeGenericType(t));
            if (list == null) return found;
            foreach (object r in (IEnumerable)list)
                if (t.GetProperty("Kind").GetValue(r, null).ToString() == kind) found.Add(r);
            return found;
        }
        // 1 acik, 0 kapali, -1 bilinmiyor
        public static int State(string kind)
        {
            try
            {
                List<object> r = Find(kind);
                if (r.Count == 0) return -1;
                return RadioType.GetProperty("State").GetValue(r[0], null).ToString() == "On" ? 1 : 0;
            }
            catch (Exception e) { Log.Write("radio: " + e.Message); return -1; }
        }
        public static void Toggle(string kind)
        {
            try
            {
                bool on = State(kind) == 1;
                Type state = Type.GetType("Windows.Devices.Radios.RadioState, Windows.Devices.Radios, ContentType=WindowsRuntime", true);
                Type access = Type.GetType("Windows.Devices.Radios.RadioAccessStatus, Windows.Devices.Radios, ContentType=WindowsRuntime", true);
                foreach (object r in Find(kind))
                    Media.Await(RadioType.GetMethod("SetStateAsync").Invoke(r, new object[] { Enum.Parse(state, on ? "Off" : "On") }), access);
            }
            catch (Exception e) { Log.Write("radio: " + e.Message); }
        }
        public static bool WifiConnected()
        {
            foreach (NetworkInterface n in NetworkInterface.GetAllNetworkInterfaces())
                if (n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 && n.OperationalStatus == OperationalStatus.Up) return true;
            return false;
        }
    }
}
