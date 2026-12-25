using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace Pravka
{
    internal sealed class MainWindow : Form
    {
        internal readonly TextBox Editor;
        internal readonly SoftButton UpdateButton;
        private readonly SoftButton state, check, copy, editorAction, sentenceAction;
        private readonly Label tip, scope;
        private readonly Settings settings;
        private readonly Action save;
        private readonly string hint;
        private bool paused;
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
            Theme.Label(this, "Правка", 77, 9, 98, 36, 18, Theme.Ink, true);
            Theme.Label(this, "v" + Program.Version, 176, 21, 100, 21, 9.5f, Theme.Muted);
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
            check = new SoftButton(editCard, "Исправить", 18, 174, 133, 38, Theme.Blue, Color.White);
            copy = new SoftButton(editCard, "Копировать", 161, 174, 136, 38, Theme.Pale, Theme.Blue);
            var clear = new SoftButton(editCard, "Очистить", 327, 174, 110, 38, Color.White, Theme.Muted);
            check.Enabled = copy.Enabled = clear.Enabled = false;
            Editor.TextChanged += delegate
            {
                editorRevision++;
                bool any = Editor.TextLength > 0;
                placeholder.Visible = !any && !Editor.Focused;
                sentenceAction.Visible = any;
                if (editorAction.Enabled) editorAction.Text = any ? "Разбор слова" : "Взять пример";
                check.Enabled = copy.Enabled = clear.Enabled = any;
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
            var vocabularyTip = new ToolTip();
            vocabularyTip.SetToolTip(vocabulary, vocabulary.AccessibleDescription);
            vocabulary.Disposed += delegate { vocabularyTip.Dispose(); };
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
            editorAction.Enabled = sentenceAction.Enabled = busy == null;
            editorAction.Text = busy == editorAction ? "Разбираю…" : Editor.TextLength > 0 ? "Разбор слова" : "Взять пример";
            sentenceAction.Text = busy == sentenceAction ? "Разбираю…" : "Разбор фразы";
        }

        private void AnalyzeSentence()
        {
            int revision = editorRevision, start = Editor.SelectionStart, length = Editor.SelectionLength;
            string sentence = SentenceAnalysis.SentenceAt(Editor.Text, start, length);
            if (sentence == null)
            {
                using (var help = new SentenceAnalysis(null)) help.ShowDialog(this);
                Editor.Focus();
                return;
            }
            var options = settings.Copy();
            SetAnalysisBusy(sentenceAction);
            ThreadPool.QueueUserWorkItem(delegate
            {
                var report = SentenceSyntax.Explain(sentence, options);
                try
                {
                    BeginInvoke(new Action(delegate
                    {
                        SetAnalysisBusy(null);
                        if (!ContainsFocus || editorRevision != revision || Editor.SelectionStart != start ||
                            Editor.SelectionLength != length || settings.Syntax != options.Syntax ||
                            settings.Spelling != options.Spelling || settings.Exceptions != options.Exceptions) return;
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
            tip.Text = paused ? "Проверка по кнопке доступна" : hint;
        }

        private void CheckText(object sender, EventArgs e)
        {
            string original = Editor.Text;
            var options = settings.Copy();
            IntPtr initial = paused ? IntPtr.Zero : InputLanguageSwitch.Active(Editor.Handle);
            check.Enabled = false;
            check.Text = "Проверяю…";
            ThreadPool.QueueUserWorkItem(delegate
            {
                string result;
                bool converted;
                using (var spelling = new WindowsSpelling())
                    result = new Corrector(spelling).Apply(original, options, true, true, out converted);
                try
                {
                    BeginInvoke(new Action(delegate
                    {
                        check.Enabled = Editor.TextLength != 0;
                        check.Text = "Исправить";
                        if (Editor.Text != original || settings.Replacements != options.Replacements ||
                            settings.Exceptions != options.Exceptions || settings.Spelling != options.Spelling) return;
                        if (result != original)
                        {
                            Editor.SelectAll();
                            Editor.SelectedText = result;
                        }
                        Editor.SelectionStart = Editor.TextLength;
                        if (!ContainsFocus || !Editor.Focus() || paused || result == original || Editor.Text != result ||
                            !InputLanguageSwitch.ShouldSwitch(settings, converted, initial)) return;
                        var target = Target.Current();
                        if (target != null && target.Focus == Editor.Handle)
                            InputLanguageSwitch.Request(target, initial);
                    }));
                }
                catch (InvalidOperationException) { } // Closed while checking.
            });
        }
    }
}
