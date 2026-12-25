using System;
using System.Drawing;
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
}
