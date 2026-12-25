using System;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Windows;
using Microsoft.Win32;

namespace Tasky
{
    static class Program
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        public static bool StartsWithWindows
        {
            get { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue("Tasky") != null; }
        }
        public static void SetStartup(bool on)
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (on) k.SetValue("Tasky", "\"" + Assembly.GetExecutingAssembly().Location + "\"");
                else k.DeleteValue("Tasky", false);
            }
        }

        static void Cleanup() { WorkArea.Restore(); SystemTaskbar.Restore(); }

        [STAThread]
        static void Main(string[] args)
        {
            Config.Load();
            string arg = args.Length > 0 ? args[0] : "";
            int parent;
            if (arg == "--guard")
            {
                if (args.Length > 1 && int.TryParse(args[1], out parent)) Guard.Run(parent);
                return;
            }
            if (arg == "--update")
            {
                if (args.Length > 1) Updater.Run(args[1]);
                return;
            }
            bool first;
            Mutex mutex = new Mutex(true, "Tasky.Single", out first);
            EventWaitHandle stop = new EventWaitHandle(false, EventResetMode.AutoReset, "Tasky.Stop");

            if (arg == "--stop" || arg == "--restore")
            {
                if (!first) stop.Set();
                else SystemTaskbar.Restore(); // calismiyorsa (cokmus olabilir) taskbar'i geri getir
                return;
            }
            if (!first) return;

            Application app = new Application();
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            app.DispatcherUnhandledException += delegate(object s, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
            {
                Log.Write(e.Exception.ToString()); e.Handled = true;
            };
            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e)
            {
                Log.Write(e.ExceptionObject.ToString()); Cleanup();
            };
            app.SessionEnding += delegate { Cleanup(); };
            ThreadPool.RegisterWaitForSingleObject(stop, delegate
            {
                app.Dispatcher.BeginInvoke(new Action(app.Shutdown));
            }, null, -1, true);

            try
            {
                SystemTaskbar.Hide();
                // Bilgisayar acilinca otomatik baslasin (menuden kapatilabilir).
                if (Config.Get("startup.init", "") != "1") { SetStartup(true); Config.Set("startup.init", "1"); }
                app.Startup += delegate
                {
                    Process.Start(Assembly.GetExecutingAssembly().Location, "--guard " + Process.GetCurrentProcess().Id);
                    new DockWindow().Show(); Widget.Restore();
                };
                app.Run();
            }
            catch (Exception e) { Log.Write(e.ToString()); MessageBox.Show(e.Message, "Tasky"); }
            finally { Cleanup(); GC.KeepAlive(mutex); }
        }
    }
}
