using System;
using System.Drawing;
using System.Windows.Forms;

namespace Pravka
{
    // This dialog owns no live settings or editor reference. Only an explicit
    // confirmation lets the caller take the result and any staged exclusions.
    internal sealed class ReviewDialog : Form
    {
        private readonly CorrectionReview review;
        private readonly int maxLength;
        private readonly CheckedListBox choices;
        private readonly Label category, status;
        private readonly TextBox reason, preview;
        private readonly SoftButton exclude, apply;
        private bool updating;

        internal ReviewDialog(CorrectionReview review, int maxLength)
        {
            this.review = review;
            this.maxLength = maxLength;
            SuspendLayout();
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = "Проверка текста";
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.Paper;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = ShowInTaskbar = ShowIcon = false;
            if (review.Choices.Length == 0)
            {
                ClientSize = new Size(432, 138);
                Theme.Label(this, "Правок нет", 19, 10, 390, 35, 15, Theme.Ink, true);
                Theme.Label(this, "По включённым правилам замечаний нет.", 20, 45, 390, 26, 10.5f, Theme.Muted);
                var close = new SoftButton(this, "Закрыть", 292, 83, 120, 38, Theme.Blue, Color.White);
                close.DialogResult = DialogResult.Cancel;
                AcceptButton = CancelButton = close;
                ResumeLayout(false);
                return;
            }

            ClientSize = new Size(696, 540);
            Theme.Label(this, "Выберите правки", 19, 10, 350, 34, 15, Theme.Ink, true);
            Theme.Label(this, "В текст попадут только отмеченные правки. Советы можно включить вручную.",
                20, 45, 656, 25, 10.5f, Theme.Muted);

            var left = new Card(this, 20, 82, 320, 236);
            choices = new CheckedListBox {
                Bounds = new Rectangle(12, 12, 296, 168), BorderStyle = BorderStyle.None, IntegralHeight = false,
                BackColor = Color.White, ForeColor = Theme.Ink, Font = Theme.Font(11, false),
                CheckOnClick = true, HorizontalScrollbar = true, AccessibleName = "Предложенные правки",
                AccessibleDescription = "Стрелки для перемещения, пробел для изменения выбора."
            };
            left.Controls.Add(choices);
            var reset = new SoftButton(left, "Как в «Исправить»", 12, 190, 166, 34, Theme.Pale, Theme.Blue);
            var clear = new SoftButton(left, "Снять все", 188, 190, 120, 34, Color.White, Theme.Blue);

            var right = new Card(this, 352, 82, 324, 236);
            category = Theme.Label(right, "", 14, 8, 296, 32, 11, Theme.Blue, true);
            reason = ReadOnlyText(right, "Вариант и объяснение", new Rectangle(16, 45, 292, 134), 10.5f);
            exclude = new SoftButton(right, "В исключения", 14, 190, 296, 34, Theme.Pale, Theme.Blue);

            var bottom = new Card(this, 20, 330, 656, 140);
            Theme.Label(bottom, "Результат", 14, 7, 620, 30, 11, Theme.Ink, true);
            preview = ReadOnlyText(bottom, "Текст после выбранных правок", new Rectangle(16, 41, 624, 85), 11);
            status = Theme.Label(this, "", 20, 481, 376, 44, 10, Theme.Muted);
            var cancel = new SoftButton(this, "Отмена", 406, 485, 116, 38, Color.White, Theme.Blue);
            apply = new SoftButton(this, "Применить", 532, 485, 144, 38, Theme.Blue, Color.White);
            cancel.DialogResult = DialogResult.Cancel;
            apply.DialogResult = DialogResult.OK;
            CancelButton = cancel;
            AcceptButton = apply;

            choices.BeginUpdate();
            foreach (var change in review.Choices)
                choices.Items.Add((change.Optional ? "Совет · " : "") + Caption(change), change.Included);
            choices.EndUpdate();
            choices.SelectedIndex = 0;
            choices.SelectedIndexChanged += delegate { if (!updating) ShowChoice(choices.SelectedIndex); };
            choices.ItemCheck += OnChoice;
            reset.Click += delegate { SetChoices(true); };
            clear.Click += delegate { SetChoices(false); };
            exclude.Click += delegate
            {
                int index = choices.SelectedIndex;
                if (index < 0) return;
                if (!review.ToggleException(review.Choices[index]))
                {
                    MessageBox.Show(this, "В словаре нет места для нового исключения. Сократите список слов.",
                        "Исключения", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                SetChoices(null);
            };
            ShowChoice(0);
            ResumeLayout(false);
        }

        private static TextBox ReadOnlyText(Control parent, string title, Rectangle bounds, float size)
        {
            var box = new TextBox { Multiline = true, ReadOnly = true, WordWrap = true, HideSelection = false,
                BorderStyle = BorderStyle.None, ScrollBars = ScrollBars.Vertical, Font = Theme.Font(size, false),
                BackColor = Color.White, ForeColor = Theme.Ink, AccessibleName = title, Bounds = bounds };
            parent.Controls.Add(box);
            return box;
        }

        private string Caption(ReviewChange change)
        {
            if (change.Advice != null) return "Заглавная буква в «" + change.Before + "»";
            if (change.Optional && change.Before.Length > 0 && change.After == "," + change.Before + ",")
                return "Запятые вокруг «" + change.Before.Trim() + "»";
            string label;
            if (change.Before == "" || change.After == "")
            {
                string action = change.Before != "" ? "Убрать пробел" :
                    change.After == " " ? "Пробел" : change.After == "," ? "Запятая" :
                    change.After == "." ? "Точка" : change.After == "?" ? "Вопросительный знак" : change.Category;
                // Keep a full word accepted by the sentence rules. For longer
                // tokens, mark the omitted prefix and keep a surrogate pair intact.
                int start = change.Start;
                while (start > 0 && change.Start - start < 40 && !Char.IsWhiteSpace(review.Original[start - 1])) start--;
                if (start > 0 && start < change.Start && Char.IsSurrogatePair(review.Original, start - 1)) start--;
                string left = review.Original.Substring(start, change.Start - start);
                if (start > 0 && !Char.IsWhiteSpace(review.Original[start - 1])) left = "…" + left;
                label = left.Length == 0 ? action : action + " после «" + left + "»";
            }
            else label = change.Before + "  →  " + change.After;
            return label;
        }

        private void OnChoice(object sender, ItemCheckEventArgs e)
        {
            if (updating) return;
            var edit = review.Choices[e.Index];
            if (edit.BlockedBy != null) e.NewValue = CheckState.Unchecked;
            else edit.Selected = e.NewValue == CheckState.Checked;
            // CheckedListBox raises ItemCheck before it updates its own state.
            ShowChoice(e.Index);
        }

        private void SetChoices(bool? automatic)
        {
            updating = true;
            choices.BeginUpdate();
            try
            {
                for (int i = 0; i < review.Choices.Length; i++)
                {
                    var item = review.Choices[i];
                    if (automatic.HasValue) item.Selected = automatic.Value && !item.Optional;
                    if (choices.GetItemChecked(i) != item.Included) choices.SetItemChecked(i, item.Included);
                }
            }
            finally
            {
                choices.EndUpdate();
                updating = false;
            }
            ShowChoice(choices.SelectedIndex);
        }

        private void ShowChoice(int index)
        {
            if (index < 0) return;
            var edit = review.Choices[index];
            category.Text = (edit.Optional ? "Совет · " : "") + edit.Category;
            reason.Text = Caption(edit) + Environment.NewLine + Environment.NewLine +
                (edit.BlockedBy == null ? edit.Reason : "Слово «" + edit.BlockedBy +
                "» будет добавлено в исключения после применения. Эта правка пропущена.");
            exclude.Enabled = edit.BlockedBy != null || edit.ExceptionWord != null;
            exclude.Text = edit.BlockedBy != null ? "Убрать из исключений" : "В исключения";
            exclude.AccessibleDescription = edit.BlockedBy != null ? "Вернуть проверку слова «" + edit.BlockedBy + "»." :
                exclude.Enabled ? "Слово «" + edit.ExceptionWord + "». Для всех вхождений." :
                    "Добавить можно только отдельное слово.";
            int start, length, count = 0;
            string result = review.Result(edit, out start, out length);
            if (preview.Text != result) preview.Text = result;
            preview.Select(start, length);
            preview.ScrollToCaret();
            foreach (var item in review.Choices) if (item.Included) count++;
            bool fits = result.Length <= maxLength;
            status.Text = fits ? "Выбрано " + count + " из " + review.Choices.Length +
                (review.ExclusionCount == 0 ? "" : "   ·   Новых исключений " + review.ExclusionCount) :
                "Результат длиннее " + maxLength + " символов. Снимите часть отметок.";
            status.ForeColor = fits ? Theme.Muted : Color.FromArgb(154, 57, 34);
            apply.Enabled = fits && (count > 0 || review.ExclusionCount > 0);
        }
    }
}
