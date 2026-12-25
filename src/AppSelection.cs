using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Pravka
{
    internal sealed class AppSelection : Form
    {
        private readonly Settings settings;
        private readonly ListBox selected;
        private readonly Label empty;

        internal AppSelection(Settings options)
        {
            settings = options;
            SuspendLayout();
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = Theme.Font(10, false);
            Text = "Приложения для автозамены";
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.White;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = MaximizeBox = ShowInTaskbar = ShowIcon = false;
            ClientSize = new Size(560, 390);
            Theme.Label(this, "Где исправлять текст", 20, 12, 510, 34, 14, Theme.Ink, true);
            Theme.Label(this, "Встроенный редактор доступен всегда. В других программах «Правка» проверяет только активное поле. Выбор браузера действует на все вкладки.",
                21, 48, 520, 63, 10, Theme.Muted);
            var running = new SoftButton(this, "Выбрать открытое приложение…", 22, 115, 354, 36, Theme.Pale, Theme.Blue);
            var menu = new ContextMenuStrip { ShowImageMargin = false };
            Disposed += delegate { menu.Dispose(); };
            running.Click += delegate
            {
                menu.Items.Clear();
                foreach (string path in RunningApps())
                {
                    string label = Path.GetFileName(path) + "   ·   " + Path.GetDirectoryName(path);
                    menu.Items.Add(label.Replace("&", "&&"), null, delegate { Add(path); });
                }
                if (menu.Items.Count == 0) menu.Items.Add("Нет доступных приложений").Enabled = false;
                menu.Show(running, 0, running.Height);
            };
            var browse = new SoftButton(this, "Выбрать EXE…", 390, 115, 148, 36, Theme.Pale, Theme.Blue);
            browse.Click += delegate
            {
                using (var picker = new OpenFileDialog { Filter = "Приложения (*.exe)|*.exe", CheckFileExists = true,
                    Multiselect = true, RestoreDirectory = true, Title = "Выберите приложения для автозамены" })
                    if (picker.ShowDialog(this) == DialogResult.OK)
                        foreach (string path in picker.FileNames) Add(path);
            };
            selected = new ListBox { Bounds = new Rectangle(22, 165, 516, 123), BackColor = Theme.Paper,
                HorizontalScrollbar = true, IntegralHeight = false, AccessibleName = "Разрешённые приложения",
                BorderStyle = BorderStyle.None, ForeColor = Theme.Ink, Sorted = true };
            Controls.Add(selected);
            foreach (string path in settings.AllowedApps.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries))
                selected.Items.Add(path);
            empty = Theme.Label(this, "Пока только в окне «Правки»", 22, 165, 516, 123, 11, Theme.Muted);
            empty.TextAlign = ContentAlignment.MiddleCenter;
            empty.BackColor = Theme.Paper;
            empty.Visible = selected.Items.Count == 0;
            selected.Visible = selected.Items.Count != 0;
            Theme.Label(this, "Исключения имеют приоритет. Разрешение привязано к пути EXE.",
                20, 292, 525, 26, 9.5f, Theme.Muted);
            var remove = new SoftButton(this, "Убрать", 22, 332, 105, 38, Theme.Pale, Theme.Blue);
            remove.Enabled = false;
            selected.SelectedIndexChanged += delegate { remove.Enabled = selected.SelectedIndex >= 0; };
            remove.Click += delegate
            {
                if (selected.SelectedIndex >= 0) selected.Items.RemoveAt(selected.SelectedIndex);
                empty.Visible = selected.Items.Count == 0;
                selected.Visible = selected.Items.Count != 0;
            };
            var cancel = new SoftButton(this, "Отмена", 268, 332, 119, 38, Color.White, Theme.Blue);
            var ok = new SoftButton(this, "Сохранить", 400, 332, 138, 38, Theme.Blue, Color.White);
            ok.Click += delegate
            {
                settings.AllowedApps = String.Join("|", selected.Items.Cast<string>());
                DialogResult = DialogResult.OK;
            };
            cancel.DialogResult = DialogResult.Cancel;
            AcceptButton = ok;
            CancelButton = cancel;
            ResumeLayout(false);
        }

        private void Add(string path)
        {
            if (Target.Restricted(Path.GetFileNameWithoutExtension(path)) ||
                String.Equals(path, Application.ExecutablePath, StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show(this, "Автозамена в этом приложении недоступна.", Text);
                return;
            }
            if (!selected.Items.Cast<string>().Contains(path, StringComparer.OrdinalIgnoreCase))
                selected.Items.Add(path);
            empty.Visible = false;
            selected.Visible = true;
            if (settings.Excluded(Path.GetFileNameWithoutExtension(path)))
                MessageBox.Show(this, "Программа есть в исключениях. Чтобы включить автозамену, уберите её из исключений.", Text);
        }

        private static IEnumerable<string> RunningApps()
        {
            var paths = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var process in Process.GetProcesses())
            using (process)
            {
                try
                {
                    if (process.MainWindowHandle == IntPtr.Zero || Target.Restricted(process.ProcessName)) continue;
                    string path = process.MainModule.FileName;
                    if (!String.Equals(path, Application.ExecutablePath, StringComparison.OrdinalIgnoreCase))
                        paths.Add(path);
                }
                catch (InvalidOperationException) { }
                catch (System.ComponentModel.Win32Exception) { }
            }
            return paths;
        }
    }
}
