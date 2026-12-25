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
            Text = "Исключения";
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.White;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = MaximizeBox = ShowInTaskbar = ShowIcon = false;
            ClientSize = new Size(446, 396);
            Theme.Label(this, "Не менять слова", 19, 13, 410, 28, 12, Theme.Ink, true);
            Theme.Label(this, "Например, имена и сокращения. Разделяйте запятыми.", 20, 42, 410, 24, 9.5f, Theme.Muted);
            var words = Field("Слова", settings.Exceptions, 75);
            Theme.Label(this, "Не работать в приложениях", 19, 124, 410, 28, 12, Theme.Ink, true);
            Theme.Label(this, "Укажите имена процессов, например telegram.exe, chrome.exe", 20, 154, 410, 24, 9.5f, Theme.Muted);
            var apps = Field("Имена процессов", settings.ExcludedApps, 189);
            var undo = new Option(this, "Учитывать отмены до выхода", 239, settings.LearnFromUndo);
            Theme.Label(this, "После быстрой отмены не повторять замену слова. " +
                "Чтобы забыть отмены, выключите опцию и сохраните.", 19, 271, 410, 44, 9.5f, Theme.Muted);
            var ok = new SoftButton(this, "Сохранить", 293, 335, 130, 39, Theme.Blue, Color.White);
            var cancel = new SoftButton(this, "Отмена", 174, 335, 108, 39, Theme.Pale, Theme.Blue);
            cancel.DialogResult = DialogResult.Cancel;
            AcceptButton = ok;
            CancelButton = cancel;
            ok.Click += delegate
            {
                settings.Exceptions = words.Text.Trim();
                settings.ExcludedApps = apps.Text.Trim();
                settings.LearnFromUndo = undo.Checked;
                DialogResult = DialogResult.OK;
            };
            ResumeLayout(false);
        }

        private TextBox Field(string title, string text, int top)
        {
            var field = new TextBox { Bounds = new Rectangle(22, top, 400, 30), AccessibleName = title,
                Font = Theme.Font(11, false), Text = text, MaxLength = 4096 };
            Controls.Add(field);
            return field;
        }
    }
}
