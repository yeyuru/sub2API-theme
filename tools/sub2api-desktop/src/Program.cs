using System;
using System.IO;
using System.Threading;
using System.Windows;

namespace Sub2ApiDesktop
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            bool created;
            using (var mutex = new Mutex(true, "Sub2API.Desktop.BlueStar.Singleton", out created))
            {
                if (!created)
                {
                    MessageBox.Show("Sub2API 桌面控制台已经在运行。", "Sub2API", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs args)
                {
                    try
                    {
                        AppPaths.Ensure();
                        File.AppendAllText(Path.Combine(AppPaths.LogDirectory, "startup-error.log"), DateTime.Now.ToString("s") + Environment.NewLine + SecretFilter.Clean(Convert.ToString(args.ExceptionObject)) + Environment.NewLine);
                    }
                    catch { }
                };
                var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
                app.DispatcherUnhandledException += delegate(object sender, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs args)
                {
                    MessageBox.Show("操作失败：" + SecretFilter.Clean(args.Exception.Message), "Sub2API", MessageBoxButton.OK, MessageBoxImage.Error);
                    args.Handled = true;
                };
                app.Run(new MainWindow());
            }
        }
    }
}
