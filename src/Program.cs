using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

[assembly: AssemblyTitle("Cleaner Windows")]
[assembly: AssemblyDescription("Windows Deep Uninstaller & Root Cleaner")]
[assembly: AssemblyProduct("Cleaner Windows")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace CleanerWindows
{
    internal static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        private static void Main()
        {
            try
            {
                SetProcessDPIAware();
            }
            catch
            {
                // Ignore if DPI awareness is already applied by manifest or unsupported OS.
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);

            Application.ThreadException += delegate(object sender, System.Threading.ThreadExceptionEventArgs e)
            {
                ShowFatalError("Terjadi kesalahan pada antarmuka aplikasi.", e.Exception);
            };

            AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e)
            {
                Exception ex = e.ExceptionObject as Exception;
                ShowFatalError("Terjadi kesalahan tak terduga pada aplikasi.", ex);
            };

            Application.Run(new MainForm());
        }

        private static void ShowFatalError(string header, Exception ex)
        {
            string detail = ex != null ? ex.Message : "Kesalahan tidak diketahui.";
            MessageBox.Show(
                header + "\n\nDetail: " + detail,
                "Cleaner Windows - Kesalahan",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error
            );
        }
    }
}
