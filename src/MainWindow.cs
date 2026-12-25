using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading;
using System.Windows.Forms;

namespace Pravka
{
    internal static class Theme
    {
        internal static readonly Color Ink = Color.FromArgb(26, 36, 61);
        internal static readonly Color Muted = Color.FromArgb(86, 101, 128);
        internal static readonly Color Blue = Color.FromArgb(49, 88, 218);
        internal static readonly Color Pale = Color.FromArgb(236, 241, 255);
        internal static readonly Color Paper = Color.FromArgb(244, 246, 251);
        internal static readonly Color Border = Color.FromArgb(219, 225, 238);

        internal static Font Font(float size, bool bold)
        {
            return new Font(bold ? "Segoe UI Semibold" : "Segoe UI", size);
        }

        internal static Label Label(Control parent, string text, int x, int y, int width, int height,
            float size, Color color, bool bold = false)
        {
            var label = new Label { Text = text, AutoSize = false, BackColor = Color.Transparent,
                ForeColor = color, TextAlign = ContentAlignment.MiddleLeft, Font = Font(size, bold),
                Bounds = new Rectangle(x, y, width, height), UseMnemonic = false };
            parent.Controls.Add(label);
            return label;
        }

        internal static GraphicsPath Outline(int w, int h, int r)
        {
            int d = r * 2;
            var path = new GraphicsPath();
            path.AddArc(0, 0, d, d, 180, 90);
            path.AddArc(w - d - 1, 0, d, d, 270, 90);
            path.AddArc(w - d - 1, h - d - 1, d, d, 0, 90);
            path.AddArc(0, h - d - 1, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    internal sealed class Card : Panel
    {
        public Color Stroke = Theme.Border;
        public Card(Control parent, int x, int y, int w, int h)
        {
            Bounds = new Rectangle(x, y, w, h);
            DoubleBuffered = true;
            BackColor = Color.White;
            parent.Controls.Add(this);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent.BackColor);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = Theme.Outline(Width, Height, (int)(12 * e.Graphics.DpiX / 96)))
            using (var pen = new Pen(Stroke))
            {
                e.Graphics.FillPath(Brushes.White, path);
                e.Graphics.DrawPath(pen, path);
            }
        }
    }

    internal sealed class SoftButton : Button
    {
        private bool hover;
        public SoftButton(Control parent, string text, int x, int y, int w, int h, Color fill, Color ink)
        {
            Text = text;
            Bounds = new Rectangle(x, y, w, h);
            BackColor = fill;
            ForeColor = ink;
            Font = Theme.Font(10, true);
            Cursor = Cursors.Hand;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            DoubleBuffered = true;
            parent.Controls.Add(this);
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent.BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var fill = !Enabled ? Theme.Paper : hover ? ControlPaint.Dark(BackColor, 0.045f) : BackColor;
            using (var path = Theme.Outline(Width, Height, Height / 4))
            using (var brush = new SolidBrush(fill))
                g.FillPath(brush, path);
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, Enabled ? ForeColor : Theme.Muted,
                TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
            if (Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(ClientRectangle, -4, -4));
        }
    }

    internal sealed class Option : CheckBox
    {
        public Option(Control parent, string title, int y, bool value)
        {
            Bounds = new Rectangle(20, y, 412, 31);
            Checked = value;
            Text = title;
            Font = Theme.Font(10.5f, false);
            Cursor = Cursors.Hand;
            DoubleBuffered = true;
            parent.Controls.Add(this);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Color.White);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int radius = (int)Math.Round(10 * g.DpiX / 96), pad = Math.Max(2, radius / 4);
            int w = radius * 2, x = Width - radius * 4, y = (Height - w) / 2;
            TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, x - 5, Height), Enabled ? Theme.Ink : Theme.Muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            using (var track = new SolidBrush(!Enabled ? Theme.Border : Checked ? Theme.Blue : Color.FromArgb(142, 154, 178)))
            {
                g.FillEllipse(track, x, y, w, w);
                g.FillEllipse(track, x + w - 2, y, w, w);
                g.FillRectangle(track, x + radius, y, w - 2, w);
                g.FillEllipse(Brushes.White, x + pad + (Checked ? w - 2 : 0), y + pad, w - 2 * pad, w - 2 * pad);
            }
            if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, ClientRectangle);
        }
    }

    internal sealed class MainWindow : Form
    {
        internal readonly TextBox Editor;
        internal readonly SoftButton UpdateButton;
        private readonly SoftButton state, check, copy, sample;
        private readonly Label tip, scope;
        private readonly Settings settings;
        private readonly Action save;
        private readonly string hint;
        private bool paused;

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
            Theme.Label(editCard, "Проверка текста", 17, 10, 248, 32, 12, Theme.Ink, true);
            sample = new SoftButton(editCard, "Взять пример", 309, 10, 128, 32, Color.White, Theme.Blue);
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
                bool any = Editor.TextLength > 0;
                placeholder.Visible = !any && !Editor.Focused;
                sample.Visible = !any;
                check.Enabled = copy.Enabled = clear.Enabled = any;
                copy.Text = "Копировать";
            };
            sample.Click += delegate
            {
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
            var exceptions = new SoftButton(rules, "Исключения", 322, 10, 119, 32, Color.White, Theme.Blue);
            exceptions.Click += delegate
            {
                using (var dialog = new Exclusions(settings))
                    if (dialog.ShowDialog(this) == DialogResult.OK) save();
            };
            var spelling = new Option(rules, "Исправлять опечатки", 43, settings.Spelling);
            var layout = new Option(rules, "Исправлять раскладку EN → RU", 74, settings.Layout);
            var switchLayout = new Option(rules, "Переключать клавиатуру на русский", 105, settings.SwitchToRussian);
            switchLayout.Enabled = layout.Checked;
            var windows = new Option(rules, dictionary ? "Использовать словарь Windows" :
                "Словарь Windows недоступен", 136, settings.Windows && dictionary);
            var capitals = new Option(rules, "Начинать предложение с заглавной", 167, settings.Capitals);
            var punctuation = new Option(rules, "Расставлять запятые и пробелы", 198, settings.Punctuation);
            var period = new Option(rules, "Точка или «?» по двойному пробелу", 229, settings.DoubleSpace);
            windows.Enabled = (spelling.Checked || layout.Checked) && dictionary;
            period.Enabled = punctuation.Checked;
            spelling.CheckedChanged += delegate
            {
                settings.Spelling = spelling.Checked;
                windows.Enabled = (spelling.Checked || layout.Checked) && dictionary;
                save();
            };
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
                        if (Editor.Text != original) return;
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
            ClientSize = new Size(446, 315);
            Theme.Label(this, "Не менять слова", 19, 13, 410, 28, 12, Theme.Ink, true);
            Theme.Label(this, "Например, имена и сокращения. Разделяйте запятыми.", 20, 42, 410, 24, 9.5f, Theme.Muted);
            var words = Field("Слова", settings.Exceptions, 75);
            Theme.Label(this, "Не работать в приложениях", 19, 124, 410, 28, 12, Theme.Ink, true);
            Theme.Label(this, "Укажите имена процессов, например telegram.exe, chrome.exe", 20, 154, 410, 24, 9.5f, Theme.Muted);
            var apps = Field("Имена процессов", settings.ExcludedApps, 189);
            var ok = new SoftButton(this, "Сохранить", 293, 254, 130, 39, Theme.Blue, Color.White);
            var cancel = new SoftButton(this, "Отмена", 174, 254, 108, 39, Theme.Pale, Theme.Blue);
            cancel.DialogResult = DialogResult.Cancel;
            AcceptButton = ok;
            CancelButton = cancel;
            ok.Click += delegate
            {
                settings.Exceptions = words.Text.Trim();
                settings.ExcludedApps = apps.Text.Trim();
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
