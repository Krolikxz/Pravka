using System;
using System.Drawing;
using System.Windows.Forms;

namespace Pravka
{
    internal sealed class Exclusions : Form
    {
        public Exclusions(Settings settings)
        {
            SuspendLayout();
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = "Словарь и исключения";
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.White;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = MaximizeBox = ShowInTaskbar = ShowIcon = false;
            ClientSize = new Size(486, 442);
            var tabs = new TabControl { Bounds = new Rectangle(18, 16, 450, 350),
                AccessibleName = Text, Font = Theme.Font(10, false) };
            Controls.Add(tabs);
            var excluded = new TabPage("Исключения") { BackColor = Color.White };
            var personal = new TabPage("Личные замены") { BackColor = Color.White };
            tabs.TabPages.Add(excluded);
            tabs.TabPages.Add(personal);

            Theme.Label(excluded, "Не менять слова", 19, 12, 405, 28, 12, Theme.Ink, true);
            Theme.Label(excluded, "Например, имена и сокращения. Разделяйте запятыми.", 20, 41, 405, 24, 9.5f, Theme.Muted);
            var words = Field(excluded, "Слова", settings.Exceptions, 71);
            Theme.Label(excluded, "Не работать в приложениях", 19, 116, 405, 28, 12, Theme.Ink, true);
            Theme.Label(excluded, "Укажите имена процессов, например telegram.exe, chrome.exe", 20, 146, 405, 24, 9.5f, Theme.Muted);
            var apps = Field(excluded, "Имена процессов", settings.ExcludedApps, 176);
            var undo = new Option(excluded, "Учитывать отмены до выхода", 220, settings.LearnFromUndo);
            Theme.Label(excluded, "После быстрой отмены не повторять замену слова. " +
                "Чтобы забыть отмены, выключите опцию и сохраните.", 19, 252, 405, 44, 9.5f, Theme.Muted);

            Theme.Label(personal, "Что заменить и на что", 19, 12, 405, 28, 12, Theme.Ink, true);
            const string sample = "По одной паре на строку, например апрв = аппрув. " +
                "В каждом слове от 2 до 40 русских букв.";
            Theme.Label(personal, sample, 19, 42, 405, 44, 9.5f, Theme.Muted);
            var pairs = new TextBox { Multiline = true, AcceptsReturn = true, WordWrap = false,
                ScrollBars = ScrollBars.Both, AccessibleName = personal.Text, AccessibleDescription = sample,
                Bounds = new Rectangle(22, 94, 400, 132), Font = Theme.Font(11, false),
                MaxLength = 0, Text = settings.Replacements.Text };
            personal.Controls.Add(pairs);
            Theme.Label(personal, "Замены работают вместе с опцией «Исправлять опечатки». " +
                "Регистр исходного слова сохраняется. Слова из исключений не меняются.",
                19, 233, 405, 70, 9.5f, Theme.Muted);

            var ok = new SoftButton(this, "Сохранить", 336, 382, 130, 39, Theme.Blue, Color.White);
            var cancel = new SoftButton(this, "Отмена", 217, 382, 108, 39, Theme.Pale, Theme.Blue);
            cancel.DialogResult = DialogResult.Cancel;
            AcceptButton = ok;
            CancelButton = cancel;
            ok.Click += delegate
            {
                PersonalReplacements replacements;
                string error;
                if (!PersonalReplacements.TryParse(pairs.Text, out replacements, out error))
                {
                    tabs.SelectedTab = personal;
                    MessageBox.Show(this, error, personal.Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    pairs.Focus();
                    return;
                }
                settings.Replacements = replacements;
                settings.Exceptions = words.Text.Trim();
                settings.ExcludedApps = apps.Text.Trim();
                settings.LearnFromUndo = undo.Checked;
                DialogResult = DialogResult.OK;
            };
            ResumeLayout(false);
        }

        private static TextBox Field(Control parent, string title, string text, int top)
        {
            var field = new TextBox { Bounds = new Rectangle(22, top, 400, 30), AccessibleName = title,
                Font = Theme.Font(11, false), Text = text, MaxLength = 4096 };
            parent.Controls.Add(field);
            return field;
        }
    }
}
