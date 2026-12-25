using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Правка")]
[assembly: AssemblyDescription("Автозамена и пунктуация для русского языка")]
[assembly: AssemblyProduct("Правка")]
[assembly: AssemblyVersion("1.6.0.0")]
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

    internal static class Preferences
    {
        private static readonly string Folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Pravka");
        private static readonly string FileName = Path.Combine(Folder, "settings.ini");
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        public static Settings Load() { return Load(FileName); }

        internal static Settings Load(string file)
        {
            var settings = new Settings();
            try
            {
                if (!File.Exists(file)) return settings;
                foreach (string line in File.ReadAllLines(file, Encoding.UTF8))
                {
                    int i = line.IndexOf('=');
                    if (i < 0) continue;
                    string value = line.Substring(i + 1);
                    switch (line.Substring(0, i))
                    {
                        case "spelling": settings.Spelling = value != "False"; break;
                        case "windows": settings.Windows = value != "False"; break;
                        case "layout": settings.Layout = value != "False"; break;
                        case "switchToRussian": settings.SwitchToRussian = value != "False"; break;
                        case "autoUpdates": settings.AutoUpdates = value != "False"; break;
                        case "capitals": settings.Capitals = value != "False"; break;
                        case "punctuation": settings.Punctuation = value != "False"; break;
                        case "doubleSpace": settings.DoubleSpace = value != "False"; break;
                        case "words": settings.Exceptions = value; break;
                        case "apps": settings.ExcludedApps = value; break;
                        case "allowedPaths": settings.AllowedApps = value; break;
                    }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return settings;
        }

        public static void Save(Settings s)
        {
            Directory.CreateDirectory(Folder);
            Save(s, FileName);
        }

        internal static void Save(Settings s, string file)
        {
            File.WriteAllLines(file, new[] {
                "spelling=" + s.Spelling, "windows=" + s.Windows, "layout=" + s.Layout, "capitals=" + s.Capitals,
                "switchToRussian=" + s.SwitchToRussian, "punctuation=" + s.Punctuation, "doubleSpace=" + s.DoubleSpace,
                "autoUpdates=" + s.AutoUpdates, "words=" + s.Exceptions, "apps=" + s.ExcludedApps,
                "allowedPaths=" + s.AllowedApps
            }, Encoding.UTF8);
        }

        public static bool AutoStart
        {
            get
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKey))
                    return key != null && key.GetValue("Pravka") != null;
            }
            set
            {
                using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (value) key.SetValue("Pravka", "\"" + Application.ExecutablePath + "\" --quiet");
                    else key.DeleteValue("Pravka", false);
                }
            }
        }
    }

    internal sealed partial class Tray : ApplicationContext
    {
        private sealed class HotkeyWindow : Control
        {
            public Action Toggle;
            protected override void WndProc(ref Message m)
            {
                if (m.Msg == 0x312 && (int)m.WParam == 1) Toggle();
                else base.WndProc(ref m);
            }
        }

        private readonly Settings settings = Preferences.Load();
        private readonly HotkeyWindow messages = new HotkeyWindow();
        private readonly ContextMenuStrip menu = new ContextMenuStrip();
        private readonly NotifyIcon tray = new NotifyIcon();
        private readonly Icon normal = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        private readonly Icon paused = new Icon(Assembly.GetExecutingAssembly().GetManifestResourceStream("Paused.ico"));
        private readonly LiveCorrection live;
        private readonly ToolStripMenuItem pause, autoStart;
        private readonly RegisteredWaitHandle wait;
        private bool hasShortcut;
        private MainWindow window;
        private bool disposed;

        public Tray(EventWaitHandle signal, bool previewOnly = false, bool startPaused = false)
        {
            live = new LiveCorrection(settings, previewOnly, startPaused);
            messages.Toggle = Toggle;
            hasShortcut = Native.RegisterHotKey(messages.Handle, 1, 0x4003, (int)Keys.F8);
            var open = new ToolStripMenuItem("Открыть Правку", null, delegate { Open(); });
            open.Font = new Font(menu.Font, FontStyle.Bold);
            pause = new ToolStripMenuItem("", null, delegate { Toggle(); });
            if (hasShortcut) pause.ShortcutKeyDisplayString = "Ctrl+Alt+F8";
            autoStart = new ToolStripMenuItem("Запускать вместе с Windows", null, delegate
            {
                try { Preferences.AutoStart = !Preferences.AutoStart; }
                catch (Exception) { MessageBox.Show("Не удалось изменить автозапуск.", "Правка"); }
            });
            menu.Items.Add(open);
            menu.Items.Add("Приложения для автозамены…", null, delegate
            {
                using (var dialog = new AppSelection(settings))
                {
                    dialog.StartPosition = FormStartPosition.CenterScreen;
                    if (dialog.ShowDialog() == DialogResult.OK) Save();
                }
            });
            menu.Items.Add(pause);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(updateItem);
            updateItem.Click += delegate { ShowUpdates(true); };
            menu.Items.Add(autoStart);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Выйти", null, delegate { ExitThread(); });
            menu.Opening += delegate
            {
                try { autoStart.Checked = Preferences.AutoStart; }
                catch (Exception) { autoStart.Enabled = false; }
            };
            tray.ContextMenuStrip = menu;
            tray.MouseClick += delegate(object sender, MouseEventArgs e) { if (e.Button == MouseButtons.Left) Open(); };
            tray.BalloonTipClicked += delegate { if (available == null) Open(); else ShowUpdates(false); };
            RefreshState();
            tray.Visible = true;
            if (!previewOnly) ScheduleUpdates();
            wait = ThreadPool.RegisterWaitForSingleObject(signal, delegate
            {
                try { messages.BeginInvoke(new Action(Open)); }
                catch (InvalidOperationException) { }
            }, null, Timeout.Infinite, false);
        }

        public void Welcome()
        {
            tray.ShowBalloonTip(4500, "Правка включена", settings.AllowedApps.Length == 0 ?
                "Автозамена работает в окне «Правки». В разделе «Приложения» выберите другие редакторы." :
                "Автозамена работает в выбранных приложениях.", ToolTipIcon.Info);
        }

        public void Open()
        {
            if (updates != null) { updates.Activate(); return; }
            if (window == null || window.IsDisposed)
            {
                bool dictionary = live.DictionaryAvailable;
                if (!live.DictionaryChecked)
                    using (var probe = new WindowsSpelling()) dictionary = probe.Available;
                window = new MainWindow(settings, normal, hasShortcut, dictionary, Toggle, Save);
                window.UpdateButton.Click += delegate { ShowUpdates(false); };
                RefreshUpdates();
                window.FormClosed += delegate { live.Preview = IntPtr.Zero; };
                window.SetPaused(live.Paused);
                window.Show();
                live.Preview = window.Editor.Handle;
            }
            if (window.WindowState == FormWindowState.Minimized) window.WindowState = FormWindowState.Normal;
            window.Activate();
        }

        private void Save()
        {
            live.Update(settings, live.Paused);
            RefreshState();
            try { Preferences.Save(settings); }
            catch (Exception)
            {
                MessageBox.Show("Правила изменены до выхода. Не удалось сохранить настройки в LocalAppData.", "Правка");
            }
        }

        internal void Toggle()
        {
            if (installing) return;
            live.Update(settings, !live.Paused);
            RefreshState();
        }

        private void RefreshState()
        {
            tray.Icon = live.Paused ? paused : normal;
            tray.Text = "Правка " + Program.Version + " · " + (live.Paused ? "На паузе" : settings.Scope);
            pause.Text = live.Paused ? "Продолжить" : "Приостановить";
            if (window != null && !window.IsDisposed) window.SetPaused(live.Paused);
        }

        protected override void Dispose(bool disposing)
        {
            // Both the WinForms message loop and the owning using block can
            // dispose the context. Never recreate the hotkey window on exit.
            if (disposing && !disposed)
            {
                disposed = true;
                checkTimer.Dispose();
                if (updates != null) updates.Dispose();
                wait.Unregister(null);
                if (hasShortcut && messages.IsHandleCreated) Native.UnregisterHotKey(messages.Handle, 1);
                live.Dispose();
                if (window != null) window.Dispose();
                tray.Visible = false;
                tray.Dispose();
                menu.Dispose();
                messages.Dispose();
                normal.Dispose();
                paused.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
