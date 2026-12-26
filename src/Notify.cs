using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Xml;

namespace Tasky
{
    // Windows'un bildirim veritabanini SALT OKUNUR acar: ikon sayaclari ve baloncuk icin.
    // Icerik yalnizca ekranda gosterilir, kaydedilmez, hicbir yere gonderilmez.
    class Note { public uint Id; public string App, Aumid, Title, Body; }

    static class Notify
    {
        // winsqlite3.dll Windows'un kendi icinde gelir.
        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.StdCall)] static extern int sqlite3_open_v2(byte[] file, out IntPtr db, int flags, IntPtr vfs);
        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.StdCall)] static extern int sqlite3_close(IntPtr db);
        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.StdCall)] static extern int sqlite3_busy_timeout(IntPtr db, int ms);
        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.StdCall)] static extern int sqlite3_prepare_v2(IntPtr db, byte[] sql, int len, out IntPtr stmt, IntPtr tail);
        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.StdCall)] static extern int sqlite3_step(IntPtr stmt);
        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.StdCall)] static extern int sqlite3_finalize(IntPtr stmt);
        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.StdCall)] static extern long sqlite3_column_int64(IntPtr stmt, int col);
        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.StdCall)] static extern IntPtr sqlite3_column_blob(IntPtr stmt, int col);
        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.StdCall)] static extern int sqlite3_column_bytes(IntPtr stmt, int col);

        static readonly object gate = new object();
        static Dictionary<uint, Note> items = new Dictionary<uint, Note>();
        static readonly HashSet<uint> known = new HashSet<uint>();
        static readonly HashSet<uint> seen = new HashSet<uint>();
        static Dictionary<string, string> names;
        static bool primed;
        static int busy;
        static string lastError;
        static DateTime retryAt = DateTime.MinValue;
        public static event Action<Note> Arrived;

        // Arayuz thread'inden cagrilir.
        public static void Poll()
        {
            if (Config.Get("notify", "0") != "1" || DateTime.Now < retryAt) return;
            if (names == null) names = StartMenu.Names();
            if (Interlocked.Exchange(ref busy, 1) == 1) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try { Read(); }
                catch (Exception e)
                {
                    string text = "notify db: " + e.GetType().Name + " " + e.Message;
                    if (text != lastError) { lastError = text; Log.Write(text); }
                    retryAt = DateTime.Now.AddMinutes(1);
                }
                finally { busy = 0; }
            });
        }

        static byte[] Utf8(string s) { return Encoding.UTF8.GetBytes(s + "\0"); }

        static string Column(IntPtr stmt, int col)
        {
            IntPtr p = sqlite3_column_blob(stmt, col);
            int n = sqlite3_column_bytes(stmt, col);
            if (p == IntPtr.Zero || n <= 0) return "";
            byte[] b = new byte[n];
            Marshal.Copy(p, b, 0, n);
            return Encoding.UTF8.GetString(b);
        }

        static void Read()
        {
            string file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Windows\Notifications\wpndatabase.db");
            IntPtr db, stmt = IntPtr.Zero;
            int rc = sqlite3_open_v2(Utf8(file), out db, 1, IntPtr.Zero);
            Dictionary<uint, Note> found = new Dictionary<uint, Note>();
            try
            {
                if (rc != 0) throw new IOException("acilamadi, sqlite " + rc);
                sqlite3_busy_timeout(db, 500);
                rc = sqlite3_prepare_v2(db, Utf8("SELECT n.Id, h.PrimaryId, n.Payload FROM Notification n JOIN NotificationHandler h ON n.HandlerId = h.RecordId WHERE n.Type = 'toast' ORDER BY n.ArrivalTime DESC LIMIT 60"), -1, out stmt, IntPtr.Zero);
                if (rc != 0) throw new IOException("sorgu calismadi, sqlite " + rc);
                while ((rc = sqlite3_step(stmt)) == 100)
                {
                    Note note = new Note();
                    note.Id = (uint)sqlite3_column_int64(stmt, 0);
                    note.Aumid = Column(stmt, 1);
                    string name;
                    note.App = names.TryGetValue(note.Aumid, out name) ? name : Fallback(note.Aumid);
                    if (Parse(Column(stmt, 2), note)) found[note.Id] = note;
                }
                if (rc != 101) throw new IOException("okuma yarim kaldi, sqlite " + rc);
            }
            finally
            {
                if (stmt != IntPtr.Zero) sqlite3_finalize(stmt);
                sqlite3_close(db);
            }

            lock (gate) items = found;
            if (!primed) { Banners.HideAll(); Log.Write("notify: calisiyor, " + found.Count + " bildirim"); }
            foreach (Note n in found.Values.OrderBy(x => x.Id))
            {
                if (!known.Add(n.Id)) continue;
                Banners.Hide(n.Aumid);
                if (primed && Arrived != null) Arrived(n);
            }
            primed = true;
        }

        static string Fallback(string aumid)
        {
            string s = aumid.Split('!')[0];
            int i = s.IndexOf('_');
            if (i > 0) s = s.Substring(0, i);
            return s.Substring(s.LastIndexOfAny(new char[] { '.', '\\' }) + 1);
        }

        static bool Parse(string payload, Note note)
        {
            try
            {
                XmlDocument x = new XmlDocument(); x.XmlResolver = null;
                x.LoadXml(payload.TrimStart('\uFEFF').TrimEnd('\0'));
                List<string> lines = new List<string>();
                foreach (XmlNode t in x.SelectNodes("//binding//text")) lines.Add(t.InnerText);
                if (lines.Count == 0) return false;
                note.Title = lines[0];
                note.Body = string.Join("\n", lines.Skip(1).ToArray());
                return true;
            }
            catch (XmlException) { return false; }
        }

        public static string Simple(string s) { return s.Replace(" ", "").ToLowerInvariant(); }
        public static bool Same(string a, string b)
        {
            a = Simple(a); b = Simple(b);
            return a.Length > 2 && b.Length > 2 && (a.Contains(b) || b.Contains(a));
        }

        static List<uint> For(AppEntry app)
        {
            string exe = Path.GetFileNameWithoutExtension(app.Path);
            lock (gate)
                return items.Where(x => !seen.Contains(x.Key) && (Same(x.Value.App, app.Name) || (!app.Path.StartsWith("shell:") && Same(x.Value.App, exe)))).Select(x => x.Key).ToList();
        }
        public static int Count(AppEntry app) { return For(app).Count; }
        public static void Seen(AppEntry app) { foreach (uint id in For(app)) seen.Add(id); }
    }
}
