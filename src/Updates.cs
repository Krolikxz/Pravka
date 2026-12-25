using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Pravka
{
    internal sealed class UpdateWindow : Form
    {
        internal readonly Option Automatic;
        internal readonly SoftButton ActionButton, Details;
        private readonly Label title, note;
        internal bool Installing;

        internal UpdateWindow(Icon icon, bool automatic)
        {
            SuspendLayout();
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = Theme.Font(10, false);
            Text = "Обновления";
            Icon = icon;
            ClientSize = new Size(492, 287);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.Paper;
            var card = new Card(this, 20, 18, 452, 195);
            Theme.Label(card, "Правка   ·   v" + Program.Version, 18, 12, 405, 24, 10, Theme.Blue, true);
            title = Theme.Label(card, "", 17, 41, 420, 37, 15, Theme.Ink, true);
            note = Theme.Label(card, "", 18, 79, 418, 62, 10, Theme.Muted);
            Automatic = new Option(card, "Проверять обновления автоматически", 148, automatic);
            Details = new SoftButton(this, "Открыть GitHub", 20, 229, 160, 39, Color.White, Theme.Blue);
            ActionButton = new SoftButton(this, "Проверить", 194, 229, 278, 39, Theme.Blue, Color.White);
            FormClosing += (s, e) => { if (Installing && e.CloseReason == CloseReason.UserClosing) e.Cancel = true; };
            ResumeLayout(false);
        }

        internal void RenderStatus(Release available, bool checking, bool installing, bool checkedOnce, string error)
        {
            if (installing)
                Display("Устанавливаем обновление", "Загружаем и проверяем архив с GitHub. После установки «Правка» перезапустится.", "Обновление…", false, true);
            else if (checking)
                Display("Проверяем обновления", "Ищем последнюю стабильную версию на GitHub.", "Проверяем…", true, false);
            else if (error != null)
                Display("Обновление не выполнено", error, "Повторить", false, false);
            else if (available != null)
                Display("Доступна версия " + available.Number, "После установки «Правка» перезапустится. Настройки и исключения сохранятся.", "Установить и перезапустить", false, false);
            else
                Display(checkedOnce ? "Установлена актуальная версия" : "Обновления с GitHub",
                    "Автопроверка при запуске и каждые 12 часов. Скачивание и установка — только по вашей команде.",
                    checkedOnce ? "Проверить ещё раз" : "Проверить сейчас", false, false);
        }

        private void Display(string heading, string description, string action, bool checking, bool installing)
        {
            Installing = installing;
            title.Text = heading;
            note.Text = description;
            ActionButton.Text = action;
            ActionButton.Enabled = !checking && !installing;
            Automatic.Enabled = Details.Enabled = !installing;
        }
    }

    internal sealed partial class Tray
    {
        private readonly ToolStripMenuItem updateItem = new ToolStripMenuItem("Проверить обновления");
        private readonly Timer checkTimer = new Timer();
        private UpdateWindow updates;
        private Release available;
        private bool checking, installing, checkedOnce;
        private string error;
        private const int Interval = 12 * 60 * 60 * 1000;

        private void ScheduleUpdates()
        {
            checkTimer.Interval = 20000;
            checkTimer.Tick += delegate
            {
                checkTimer.Interval = Interval;
                if (settings.AutoUpdates) CheckUpdates(false);
            };
            checkTimer.Enabled = settings.AutoUpdates;
        }

        private void ShowUpdates(bool manual)
        {
            if (updates != null) { updates.Activate(); return; }
            using (var dialog = new UpdateWindow(normal, settings.AutoUpdates))
            {
                updates = dialog;
                dialog.Automatic.CheckedChanged += delegate
                {
                    settings.AutoUpdates = dialog.Automatic.Checked;
                    checkTimer.Enabled = settings.AutoUpdates;
                    Save();
                    if (settings.AutoUpdates && available == null) CheckUpdates(false);
                };
                dialog.Details.Click += delegate
                {
                    try { Process.Start(available == null ? Release.Releases : available.Page); }
                    catch (System.ComponentModel.Win32Exception)
                    {
                        MessageBox.Show(dialog, "Не удалось открыть GitHub в браузере.", "Правка");
                    }
                };
                dialog.ActionButton.Click += delegate
                {
                    if (available == null) CheckUpdates(true);
                    else InstallUpdate();
                };
                RefreshUpdates();
                if (available == null && (manual || (settings.AutoUpdates && !checkedOnce))) CheckUpdates(manual);
                if (window == null || !window.Visible)
                {
                    dialog.StartPosition = FormStartPosition.CenterScreen;
                    dialog.ShowInTaskbar = true;
                    dialog.ShowDialog();
                }
                else dialog.ShowDialog(window);
                updates = null;
            }
        }

        private void RefreshUpdates()
        {
            string label = available == null ? "Обновления" : "Обновить до " + available.Number;
            updateItem.Text = available == null ? "Проверить обновления" : label;
            if (window != null && !window.IsDisposed)
            {
                window.UpdateButton.Text = label;
                window.UpdateButton.BackColor = available == null ? Theme.Pale : Theme.Blue;
                window.UpdateButton.ForeColor = available == null ? Theme.Blue : Color.White;
            }
            if (updates == null) return;
            updates.RenderStatus(available, checking, installing, checkedOnce, error);
        }

        private async void CheckUpdates(bool manual)
        {
            if (checking || installing || disposed) return;
            checking = true;
            error = null;
            RefreshUpdates();
            try
            {
                var latest = await Task.Run(() => Release.Latest());
                if (disposed || (!manual && !settings.AutoUpdates)) return;
                checkedOnce = true;
                var previous = available;
                available = latest.Version > Program.Installed ? latest : null;
                if (available != null && (previous == null || previous.Version != latest.Version) &&
                    updates == null && settings.AutoUpdates)
                    tray.ShowBalloonTip(7000, "Доступна Правка " + available.Number,
                        "Нажмите, чтобы открыть окно обновления.", ToolTipIcon.Info);
            }
            catch (Exception ex)
            {
                if (!disposed)
                {
                    // A transient check error should never turn a retry into an install.
                    available = null;
                    error = Failure(ex);
                }
            }
            finally
            {
                checking = false;
                if (!disposed) RefreshUpdates();
            }
        }

        private static string Failure(Exception e)
        {
            if (e is WebException)
                return "Не удалось получить данные с GitHub. Проверьте подключение и повторите попытку.";
            if (e is InvalidDataException || e is BadImageFormatException || e is FileLoadException)
                return "Версия или содержимое архива не прошли проверку. Откройте страницу выпуска на GitHub.";
            if (e is UnauthorizedAccessException)
                return "Нет прав на запись в папку программы. Перенесите «Правку» в доступную для записи папку.";
            return "Проверьте доступ к файлу программы. Обновление также можно скачать вручную с GitHub.";
        }

        private async void InstallUpdate()
        {
            if (checking || installing || available == null || updates == null) return;
            if (window != null && !window.IsDisposed && window.Editor.TextLength != 0 &&
                MessageBox.Show(updates, "При перезапуске текст в поле проверки будет очищен. Продолжить?",
                    "Обновление Правки", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                    MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;

            var release = available;
            bool pausedBefore = live.Paused;
            bool suspended = false;
            installing = true;
            tray.ContextMenuStrip = null;
            RefreshUpdates();
            try
            {
                byte[] package = await Task.Run(() => release.Fetch());
                if (disposed) return;
                string path = Application.ExecutablePath;
                live.Update(settings, true);
                if (hasShortcut) Native.UnregisterHotKey(messages.Handle, 1);
                suspended = true;
                await Task.Run(() => UpdateInstaller.Install(path, Program.Installed, release, package,
                    file => UpdateInstaller.Start(file, pausedBefore)));
                if (disposed) return;
                updates.Installing = false;
                updates.Close();
                messages.BeginInvoke(new Action(ExitThread));
            }
            catch (Exception ex)
            {
                if (disposed) return;
                if (suspended)
                {
                    live.Update(settings, pausedBefore);
                    if (hasShortcut) hasShortcut = Native.RegisterHotKey(messages.Handle, 1, 0x4003, (int)Keys.F8);
                }
                tray.ContextMenuStrip = menu;
                installing = false;
                available = null;
                error = Failure(ex);
                RefreshUpdates();
            }
        }
    }
}
