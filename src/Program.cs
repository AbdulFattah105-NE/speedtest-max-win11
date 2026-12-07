using System;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace SpeedTestMax
{
    public class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            RunInternal(null, null);
        }

        public static void RunFromPowerShell(string scriptPath, string iconPath)
        {
            RunInternal(scriptPath, iconPath);
        }

        private static void RunInternal(string scriptPath, string iconPath)
        {
            NativeApi.LauncherScriptPath = scriptPath;
            NativeApi.EnablePerMonitorDpi();

            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e)
            {
                try
                {
                    Exception ex = e.ExceptionObject as Exception;
                    MessageBox.Show("Unexpected error: " + (ex != null ? ex.Message : "Unknown"),
                        "SpeedTest Max", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                catch { }
            };

            Application app = Application.Current;
            bool createdApp = false;
            if (app == null)
            {
                app = new Application();
                createdApp = true;
            }

            app.ShutdownMode = ShutdownMode.OnMainWindowClose;
            app.DispatcherUnhandledException += delegate(object s, DispatcherUnhandledExceptionEventArgs e)
            {
                e.Handled = true;
            };

            app.Resources.MergedDictionaries.Add(Theme.BuildFluentDarkResources());

            MainWindow win = new MainWindow();
            if (!string.IsNullOrEmpty(iconPath) && File.Exists(iconPath))
            {
                try
                {
                    byte[] icoBytes = File.ReadAllBytes(iconPath);
                    using (MemoryStream ms = new MemoryStream(icoBytes))
                    {
                        BitmapDecoder dec = BitmapDecoder.Create(ms, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                        if (dec.Frames.Count > 0) win.Icon = dec.Frames[0];
                    }
                }
                catch { }
            }

            if (createdApp)
                app.Run(win);
            else
                win.ShowDialog();
        }
    }
}
