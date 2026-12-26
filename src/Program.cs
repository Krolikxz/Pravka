using System;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("Правка")]
[assembly: AssemblyDescription("Автозамена и пунктуация для русского языка")]
[assembly: AssemblyProduct("Правка")]
[assembly: AssemblyVersion("1.9.0.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]

namespace Pravka
{
    internal static class Program
    {
        internal static readonly Version Installed = typeof(Program).Assembly.GetName().Version;
        internal static readonly string Version = Installed.ToString(Installed.Build == 0 ? 2 : 3);

        [STAThread]
        private static void Main(string[] args)
        {
            bool first;
            using (var signal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\Pravka.ShowWindow.1", out first))
            {
                bool restart = args.Length >= 2 && args[0] == "--updated";
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                if (restart)
                {
                    UpdateInstaller.Restart(args[1], signal, Array.IndexOf(args, "--paused") >= 0);
                    return;
                }
                if (!first)
                {
                    signal.Set();
                    return;
                }
                using (var app = new Tray(signal))
                {
                    if (Array.IndexOf(args, "--open") >= 0) app.Open();
                    else if (Array.IndexOf(args, "--quiet") < 0) app.Welcome();
                    Application.Run(app);
                }
            }
        }
    }
}
