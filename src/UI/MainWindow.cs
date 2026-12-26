using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Pravka
{
    internal sealed class MainWindow : Form
    {
        internal readonly TextBox Editor;
        internal readonly SoftButton UpdateButton;
        private readonly SoftButton state, check, reviewButton, copy, clear, editorAction, sentenceAction;
        private readonly Label tip, scope;
        private readonly Settings settings;
        private readonly Action save;
        private readonly string hint;
        private bool paused, editorBusy;
        private int editorRevision;

        public MainWindow(Settings options, Icon icon, bool hasShortcut, bool dictionary, Action toggle, Action onSave)
        {
            SuspendLayout();
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            settings = options;
            save = onSave;
            Text = "Правка";
            BackColor = Theme.Paper;
            Font = Theme.Font(10, false);
            ClientSize = new Size(492, 643);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            Icon = icon;

            var logo = new PictureBox { Bounds = new Rectangle(22, 18, 44, 44),
                Image = icon.ToBitmap(), SizeMode = PictureBoxSizeMode.Zoom };
            logo.Disposed += delegate { logo.Image.Dispose(); };
            Controls.Add(logo);
            Theme.Label(this, "Правка", 77, 9, 104, 36, 18, Theme.Ink, true);
            Theme.Label(this, "v" + Program.Version, 183, 21, 100, 21, 9.5f, Theme.Muted);
            scope = Theme.Label(this, "", 79, 42, 238, 23, 9.5f, Theme.Muted);
            state = new SoftButton(this, "", 322, 20, 150, 38, Theme.Pale, Theme.Blue);
            state.Click += delegate { toggle(); };

            var editCard = new Card(this, 20, 81, 452, 231);
            Theme.Label(editCard, "Проверка текста", 17, 10, 164, 32, 12, Theme.Ink, true);
            sentenceAction = new SoftButton(editCard, "Разбор фразы", 183, 10, 126, 32, Color.White, Theme.Blue);
            sentenceAction.Visible = false;
            sentenceAction.Click += delegate { AnalyzeSentence(); };
            editorAction = new SoftButton(editCard, "Взять пример", 309, 10, 128, 32, Color.White, Theme.Blue);
            var input = new Card(editCard, 18, 52, 416, 106);
            Editor = new TextBox { Multiline = true, AcceptsReturn = true, WordWrap = true, MaxLength = 10000,
                BorderStyle = BorderStyle.None, ScrollBars = ScrollBars.Vertical, Font = Theme.Font(11.5f, false),
                ForeColor = Theme.Ink, BackColor = Color.White, Bounds = new Rectangle(12, 10, 394, 86),
                AccessibleName = "Сообщение для проверки" };
            input.Controls.Add(Editor);
            var placeholder = Theme.Label(input, "Введите сообщение или вставьте текст", 9, 9, 370, 26, 11, Theme.Muted);
            placeholder.BackColor = Color.White;
            placeholder.Cursor = Cursors.IBeam;
            placeholder.BringToFront();
            placeholder.Click += delegate { Editor.Focus(); };
            Editor.GotFocus += delegate { placeholder.Visible = false; input.Stroke = Theme.Blue; input.Invalidate(); };
            Editor.LostFocus += delegate { placeholder.Visible = Editor.TextLength == 0; input.Stroke = Theme.Border; input.Invalidate(); };
            check = new SoftButton(editCard, "Исправить", 18, 174, 101, 38, Theme.Blue, Color.White);
            reviewButton = new SoftButton(editCard, "Проверить", 125, 174, 98, 38, Theme.Pale, Theme.Blue);
            reviewButton.AccessibleDescription = "Посмотреть предложения и выбрать правки";
            check.AccessibleDescription = "Сразу исправить весь текст";
            copy = new SoftButton(editCard, "Копировать", 229, 174, 111, 38, Theme.Pale, Theme.Blue);
            clear = new SoftButton(editCard, "Очистить", 346, 174, 88, 38, Color.White, Theme.Muted);
            check.Enabled = reviewButton.Enabled = copy.Enabled = clear.Enabled = false;
            Editor.TextChanged += delegate
            {
                editorRevision++;
                bool any = Editor.TextLength > 0;
                placeholder.Visible = !any && !Editor.Focused;
                sentenceAction.Visible = any;
                if (editorAction.Enabled) editorAction.Text = any ? "Разбор слова" : "Взять пример";
                check.Enabled = reviewButton.Enabled = copy.Enabled = clear.Enabled = any && !editorBusy;
                copy.Text = "Копировать";
            };
            editorAction.Click += delegate
            {
                if (Editor.TextLength > 0) { AnalyzeWord(); return; }
                Editor.Text = "превет как дела? я думаю что севодня всё будет харашо";
                Editor.SelectionStart = Editor.TextLength;
                Editor.Focus();
            };
            clear.Click += delegate { Editor.Clear(); Editor.Focus(); };
            copy.Click += delegate
            {
                try { Clipboard.SetText(Editor.Text); copy.Text = "Скопировано"; }
                catch (System.Runtime.InteropServices.ExternalException) { copy.Text = "Повторить"; }
            };
            check.Click += CheckText;
            reviewButton.Click += CheckText;

            var rules = new Card(this, 20, 326, 452, 267);
            Theme.Label(rules, "Автоисправление", 17, 10, 174, 32, 12, Theme.Ink, true);
            var apps = new SoftButton(rules, "Приложения", 195, 10, 124, 32, Theme.Pale, Theme.Blue);
            apps.Click += delegate
            {
                using (var dialog = new AppSelection(settings))
                    if (dialog.ShowDialog(this) == DialogResult.OK) save();
            };
            var vocabulary = new SoftButton(rules, "Словарь", 322, 10, 119, 32, Color.White, Theme.Blue);
            vocabulary.AccessibleDescription = "Исключения и личные замены";
            var actionTip = new ToolTip();
            actionTip.SetToolTip(vocabulary, vocabulary.AccessibleDescription);
            actionTip.SetToolTip(check, check.AccessibleDescription);
            actionTip.SetToolTip(reviewButton, reviewButton.AccessibleDescription);
            Disposed += delegate { actionTip.Dispose(); };
            vocabulary.Click += delegate
            {
                using (var dialog = new Exclusions(settings))
                    if (dialog.ShowDialog(this) == DialogResult.OK) save();
            };
            var spelling = new Option(rules, "Исправлять опечатки", 43, settings.Spelling);
            var syntax = new Option(rules, "Проверять согласование и падежи", 70, settings.Syntax);
            syntax.Enabled = spelling.Checked;
            var layout = new Option(rules, "Исправлять раскладку EN → RU", 97, settings.Layout);
            var switchLayout = new Option(rules, "Переключать клавиатуру на русский", 124, settings.SwitchToRussian);
            switchLayout.Enabled = layout.Checked;
            var windows = new Option(rules, dictionary ? "Использовать словарь Windows" :
                "Словарь Windows недоступен", 151, settings.Windows && dictionary);
            var capitals = new Option(rules, "Начинать предложение с заглавной", 178, settings.Capitals);
            var punctuation = new Option(rules, "Расставлять запятые и пробелы", 205, settings.Punctuation);
            var period = new Option(rules, "Точка или «?» по двойному пробелу", 232, settings.DoubleSpace);
            foreach (var option in new[] { spelling, syntax, layout, switchLayout, windows, capitals, punctuation, period })
                option.Height = 27;
            windows.Enabled = (spelling.Checked || layout.Checked) && dictionary;
            period.Enabled = punctuation.Checked;
            spelling.CheckedChanged += delegate
            {
                settings.Spelling = spelling.Checked;
                syntax.Enabled = spelling.Checked;
                windows.Enabled = (spelling.Checked || layout.Checked) && dictionary;
                save();
            };
            syntax.CheckedChanged += delegate { settings.Syntax = syntax.Checked; save(); };
            layout.CheckedChanged += delegate
            {
                settings.Layout = layout.Checked;
                switchLayout.Enabled = layout.Checked;
                windows.Enabled = (spelling.Checked || layout.Checked) && dictionary;
                save();
            };
            switchLayout.CheckedChanged += delegate { settings.SwitchToRussian = switchLayout.Checked; save(); };
            windows.CheckedChanged += delegate { settings.Windows = windows.Checked; save(); };
            capitals.CheckedChanged += delegate { settings.Capitals = capitals.Checked; save(); };
            punctuation.CheckedChanged += delegate
            {
                settings.Punctuation = punctuation.Checked;
                period.Enabled = punctuation.Checked;
                save();
            };
            period.CheckedChanged += delegate { settings.DoubleSpace = period.Checked; save(); };
            hint = hasShortcut ? "Ctrl + Alt + F8   ·   Пауза и продолжение" : "Пауза доступна в меню значка";
            tip = Theme.Label(this, hint, 32, 601, 283, 30, 9.5f, Theme.Muted);
            UpdateButton = new SoftButton(this, "Обновления", 317, 600, 155, 32, Theme.Pale, Theme.Blue);
            SetPaused(false);
            ResumeLayout(false);
        }

        private void SetAnalysisBusy(SoftButton busy)
        {
            editorBusy = busy != null;
            check.Enabled = reviewButton.Enabled = copy.Enabled = clear.Enabled = !editorBusy && Editor.TextLength > 0;
            editorAction.Enabled = sentenceAction.Enabled = !editorBusy;
            check.Text = busy == check ? "Проверяю…" : "Исправить";
            reviewButton.Text = busy == reviewButton ? "Проверяю…" : "Проверить";
            editorAction.Text = busy == editorAction ? "Разбираю…" : Editor.TextLength > 0 ? "Разбор слова" : "Взять пример";
            sentenceAction.Text = busy == sentenceAction ? "Разбираю…" : "Разбор фразы";
        }

        private void AnalyzeSentence()
        {
            var request = new EditorRequest(this);
            string sentence = SentenceAnalysis.SentenceAt(request.Original, request.Start, request.Length);
            if (sentence == null)
            {
                using (var help = new SentenceAnalysis(null)) help.ShowDialog(this);
                Editor.Focus();
                return;
            }
            SetAnalysisBusy(sentenceAction);
            ThreadPool.QueueUserWorkItem(delegate
            {
                var report = SentenceSyntax.Explain(sentence, request.Options);
                try
                {
                    BeginInvoke(new Action(delegate
                    {
                        SetAnalysisBusy(null);
                        if (!ContainsFocus || !request.Current) return;
                        using (var dialog = new SentenceAnalysis(report)) dialog.ShowDialog(this);
                        Editor.Focus();
                    }));
                }
                catch (InvalidOperationException) { } // Closed during analysis.
            });
        }

        private void AnalyzeWord()
        {
            string previous, earlier;
            string word = WordAnalysis.WordAt(Editor.Text, Editor.SelectionStart, Editor.SelectionLength,
                out previous, out earlier);
            if (word == null)
            {
                using (var help = new WordAnalysis(null, null)) help.ShowDialog(this);
                Editor.Focus();
                return;
            }
            SetAnalysisBusy(editorAction);
            ThreadPool.QueueUserWorkItem(delegate
            {
                var readings = Morphology.Available ? Morphology.Analyze(word) : null;
                var preferred = MorphContext.Preferred(readings, previous, earlier);
                try
                {
                    BeginInvoke(new Action(delegate
                    {
                        SetAnalysisBusy(null);
                        string currentPrevious, currentEarlier;
                        if (!ContainsFocus || WordAnalysis.WordAt(Editor.Text, Editor.SelectionStart, Editor.SelectionLength,
                            out currentPrevious, out currentEarlier) != word ||
                            previous != currentPrevious || earlier != currentEarlier) return;
                        using (var dialog = new WordAnalysis(word, readings, preferred)) dialog.ShowDialog(this);
                        Editor.Focus();
                    }));
                }
                catch (InvalidOperationException) { } // Closed while looking up the word.
            });
        }

        public void SetPaused(bool paused)
        {
            this.paused = paused;
            scope.Text = paused ? "Автозамена на паузе" : settings.Scope;
            state.Text = paused ? "▶  Продолжить" : "Ⅱ  На паузу";
            state.AccessibleName = paused ? "На паузе. Продолжить" : "Автозамена работает. Приостановить";
            state.BackColor = paused ? Theme.Pale : Color.FromArgb(216, 245, 234);
            state.ForeColor = paused ? Theme.Blue : Color.FromArgb(12, 108, 78);
            tip.Text = paused ? "Ручная проверка доступна" : hint;
        }

        private bool SameRules(Settings options)
        {
            return settings.Replacements == options.Replacements && settings.Exceptions == options.Exceptions &&
                settings.Spelling == options.Spelling && settings.Syntax == options.Syntax &&
                settings.Windows == options.Windows && settings.Layout == options.Layout &&
                settings.SwitchToRussian == options.SwitchToRussian && settings.Capitals == options.Capitals &&
                settings.Punctuation == options.Punctuation && settings.DoubleSpace == options.DoubleSpace;
        }

        // Snapshot taken on the UI thread. The worker uses only Original and
        // Options. Both the return from the worker and the modal confirmation
        // must still correspond to the same editor revision and selection.
        internal sealed class EditorRequest
        {
            private readonly MainWindow owner;
            private readonly int revision;
            internal readonly int Start, Length;
            internal readonly string Original;
            internal readonly Settings Options;

            internal EditorRequest(MainWindow window)
            {
                owner = window;
                revision = owner.editorRevision;
                Original = owner.Editor.Text;
                Start = owner.Editor.SelectionStart;
                Length = owner.Editor.SelectionLength;
                Options = owner.settings.Copy();
            }

            internal bool Current
            {
                get
                {
                    return !owner.IsDisposed && !owner.Disposing && !owner.Editor.IsDisposed &&
                        owner.editorRevision == revision && owner.Editor.SelectionStart == Start &&
                        owner.Editor.SelectionLength == Length && owner.Editor.Text == Original && owner.SameRules(Options);
                }
            }

            internal bool Confirm(CorrectionReview review, DialogResult response)
            {
                if (response != DialogResult.OK || !Current || review.Original != Original ||
                    !owner.ReplaceText(Original, review.Result())) return false;
                if (review.ExclusionCount > 0)
                {
                    owner.settings.Exceptions = review.Exceptions;
                    owner.save();
                }
                return true;
            }
        }

        private bool ReplaceText(string original, string result)
        {
            if (Editor.Text != original) return false;
            if (original == result) return true;
            if (Editor.MaxLength > 0 && result.Length > Editor.MaxLength)
            {
                MessageBox.Show(this, "После исправления получится больше " + Editor.MaxLength +
                    " символов. Сократите текст или выберите меньше правок по кнопке «Проверить».",
                    "Текст сохранён без изменений", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return false;
            }

            // EM_REPLACESEL with undo enabled keeps the whole operation
            // reversible in one step, without writing to the clipboard.
            int start = Editor.SelectionStart, length = Editor.SelectionLength;
            IntPtr data = Marshal.StringToHGlobalUni(result);
            try
            {
                Editor.SelectAll();
                IntPtr ignored;
                Native.SendMessageTimeout(Editor.Handle, 0xc2, new IntPtr(1), data, 0x23, 100, out ignored);
            }
            finally { Marshal.FreeHGlobal(data); }
            if (Editor.Text == result) return true;
            if (Editor.Text != original) Editor.Text = original;
            Editor.Select(start, length);
            MessageBox.Show(this, "Не удалось применить правки. Исходный текст сохранён.",
                "Правка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }

        private async void CheckText(object sender, EventArgs e)
        {
            if (editorBusy || Editor.TextLength == 0) return;
            bool preview = sender == reviewButton;
            var request = new EditorRequest(this);
            IntPtr initial = paused || preview ? IntPtr.Zero : InputLanguageSwitch.Active(Editor.Handle);
            // Avoid tabbing into a settings control when disabling the active button.
            if (ContainsFocus && Editor.Focus()) Editor.Select(request.Start, request.Length);
            SetAnalysisBusy(preview ? reviewButton : check);
            try
            {
                string result = null;
                bool converted = false;
                CorrectionReview review = null;
                try
                {
                    await Task.Run(delegate
                    {
                        using (var spelling = new WindowsSpelling())
                        {
                            var engine = new Corrector(spelling);
                            if (preview) review = CorrectionReview.Create(engine, request.Original, request.Options);
                            else result = engine.Apply(request.Original, request.Options, true, true, out converted);
                        }
                    });
                }
                catch (Exception)
                {
                    if (request.Current && ContainsFocus)
                        MessageBox.Show(this, "Не удалось проверить текст. Исходный текст сохранён.",
                            "Правка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (!request.Current || !ContainsFocus) return;
                if (preview)
                {
                    using (var dialog = new ReviewDialog(review, Editor.MaxLength))
                        request.Confirm(review, dialog.ShowDialog(this));
                    return;
                }
                if (!ReplaceText(request.Original, result)) return;
                if (!Editor.Focused || paused || result == request.Original ||
                    !InputLanguageSwitch.ShouldSwitch(settings, converted, initial)) return;
                var target = Target.Current();
                if (target != null && target.Focus == Editor.Handle) InputLanguageSwitch.Request(target, initial);
            }
            finally
            {
                if (!IsDisposed && !Disposing) SetAnalysisBusy(null);
            }
        }
    }
}
