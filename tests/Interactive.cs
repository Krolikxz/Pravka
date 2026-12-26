using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace Pravka
{
    // Explicit smoke test. Never runs as part of the ordinary background build.
    // Targets this test's own editor only, while it has keyboard focus.
    internal static class Interactive
    {
        // Launch a second copy of this test program. Allow only that exact
        // executable for the duration of this test. Never save test settings.
        public static int ApprovedEditor(string mode)
        {
            var settings = new Settings { AllowedApps = Application.ExecutablePath };
            if (mode == "--denied-editor")
                settings.AllowedApps = Path.Combine(Application.StartupPath, "Other", Path.GetFileName(Application.ExecutablePath));
            using (var live = new LiveCorrection(settings))
            using (var child = Process.Start(new ProcessStartInfo(Application.ExecutablePath, mode)
                { UseShellExecute = false }))
            using (var context = new ApplicationContext())
            using (var timer = new Timer { Interval = 100 })
            {
                int ticks = 0;
                int timeout = mode.StartsWith("--long-", StringComparison.Ordinal) ? 220 : 180;
                timer.Tick += delegate { if (child.HasExited || ++ticks == timeout) context.ExitThread(); };
                timer.Start();
                Application.Run(context);
                return child.HasExited ? child.ExitCode : 1;
            }
        }

        // Change focus inside the same process, including controls that must
        // never be edited. The second pass uses an unapproved executable path.
        public static int Fields(bool permitted)
        {
            using (var window = new Form { Text = "Проверка доступа к полям", Width = 380, Height = 190 })
            using (var timer = new Timer { Interval = 330 })
            {
                var normal = new TextBox { Multiline = true, Dock = DockStyle.Top, Height = 44 };
                var password = new TextBox { PasswordChar = '*', Dock = DockStyle.Top };
                var readOnly = new TextBox { ReadOnly = true, Dock = DockStyle.Top };
                var second = new TextBox { Multiline = true, Dock = DockStyle.Top, Height = 44 };
                window.Controls.AddRange(new Control[] { second, readOnly, password, normal });
                string longText = Tests.LongSentence.Replace(",", "") + ".";
                var fields = new[] { normal, normal, password, readOnly, second, normal, normal, normal,
                    password, readOnly, second, normal, normal };
                var input = new[] { "превет ", "превет ", "превет ", "превет ", "на самомделе ",
                    "В смысле  ", "Rjhf,", "Карабль!", longText, longText, longText, longText, longText };
                var expected = new[] { "Привет ", "превет ", "превет ", "превет ", "На самом деле ",
                    "В смысле? ", "Rjhf,", "Корабль!", longText, longText, longText, Tests.LongSentence + ".", longText };
                int step = 0, failures = 0, startupTicks = 0, focusedTicks = 0;
                bool verify = false;
                window.Shown += delegate { window.Activate(); normal.Focus(); timer.Start(); };
                timer.Tick += delegate
                {
                    var box = fields[step];
                    var target = Target.Current();
                    if (!box.Focused || target == null || target.Window != window.Handle ||
                        target.Focus != box.Handle || !Native.KeysReleased())
                    {
                        if (step == 0 && !verify && ++startupTicks < 16) return;
                        Console.WriteLine("Stopped: field test lost focus.");
                        window.Close();
                        return;
                    }
                    // The Windows focus notification precedes the asynchronous
                    // subscription in the parent process.
                    if (step == 0 && !verify && ++focusedTicks < 4) return;
                    if (!verify)
                    {
                        if ((step == 1 || step == 12) && permitted) box.Undo();
                        else
                        {
                            box.Text = input[step];
                            if (step == 10) box.Select(0, box.TextLength);
                            else box.Select(box.TextLength, 0);
                        }
                        verify = true;
                        return;
                    }
                    bool ok = box.Text == (permitted ? expected[step] : input[step]);
                    Console.WriteLine("Allowed={0} case {1}: {2}", permitted, step + 1, ok ? "OK" : "FAIL");
                    if (!ok)
                    {
                        Console.WriteLine("Observed length {0}, selection {1}, undo {2}",
                            box.TextLength, box.SelectionLength, box.CanUndo);
                        failures++;
                    }
                    verify = false;
                    if (++step == fields.Length) window.Close();
                    else fields[step].Focus();
                };
                Application.Run(window);
                return step == fields.Length && failures == 0 ? 0 : 1;
            }
        }

        private static InputLanguage English()
        {
            foreach (InputLanguage language in InputLanguage.InstalledInputLanguages)
                if (language.Culture.TwoLetterISOLanguageName == "en") return language;
            throw new InvalidOperationException("The switch test needs an installed English layout.");
        }

        // --external uses only the resident executable. --switch uses the local
        // worker restricted to this preview and also exercises the opt-out.
        public static int SwitchLanguage(bool external)
        {
            string[] input = { "hello", "Карабль", "ckjdj", "Rjhf,km", "ghbdtn", "ckjdj" };
            string[] expected = { "hello ", "Корабль ", "Слово ", "Корабль ", "Привет ", "Слово." };
            bool[] russian = { false, false, true, true, false, true };
            int count = external ? 4 : input.Length;
            var settings = new Settings();
            var english = English();
            var ru = InputLanguageSwitch.RussianLayout(InputLanguageSwitch.Installed());
            if (ru == IntPtr.Zero) throw new InvalidOperationException("Russian layout unavailable");
            int step = 0, failures = 0;
            bool letter = false;
            using (var logo = Icon.ExtractAssociatedIcon(Application.ExecutablePath))
            using (var live = external ? null : new LiveCorrection(settings, true))
            using (var window = new MainWindow(settings, logo, false, true, delegate { }, delegate { }))
            using (var timer = new Timer { Interval = 500 })
            {
                var box = window.Editor;
                var prior = InputLanguage.CurrentInputLanguage;
                window.Shown += delegate
                {
                    window.Activate();
                    box.Focus();
                    prior = InputLanguage.CurrentInputLanguage;
                    if (live != null) live.Preview = box.Handle;
                    timer.Start();
                };
                window.FormClosing += delegate
                {
                    timer.Stop();
                    if (InputLanguage.CurrentInputLanguage.Handle != prior.Handle)
                        InputLanguage.CurrentInputLanguage = prior;
                };
                timer.Tick += delegate
                {
                    timer.Stop();
                    var target = Target.Current();
                    if (!box.Focused || target == null || target.Window != window.Handle ||
                        target.Focus != box.Handle || !Native.KeysReleased())
                    {
                        Console.WriteLine("Stopped: test editor does not have exclusive focus.");
                        failures++;
                        window.Close();
                        return;
                    }
                    if (letter)
                    {
                        Console.WriteLine("Next key F: [{0}]", box.Text);
                        if (!String.Equals(box.Text, "Слово а", StringComparison.OrdinalIgnoreCase)) failures++;
                        letter = false;
                    }
                    else if (step > 0)
                    {
                        int i = step - 1;
                        var active = InputLanguageSwitch.Active(box.Handle);
                        Console.WriteLine("{0} -> [{1}] HKL={2:X8}", input[i], box.Text, active.ToInt64());
                        if (box.Text != expected[i] || active != (russian[i] ? ru : english.Handle)) failures++;
                        if (i == 2 && ru.ToInt64() == 0x04190419)
                        {
                            // Deliver a physical key code to the test box, not a Unicode character.
                            Native.PostMessage(box.Handle, 0x100, new IntPtr(0x46), new IntPtr(0x210001));
                            Native.PostMessage(box.Handle, 0x101, new IntPtr(0x46), new IntPtr(unchecked((int)0xc0210001)));
                            letter = true;
                            timer.Start();
                            return;
                        }
                    }
                    if (step == count) { window.Close(); return; }
                    InputLanguage.CurrentInputLanguage = english;
                    if (InputLanguageSwitch.Active(box.Handle) != english.Handle)
                    {
                        Console.WriteLine("Could not select English in the test editor.");
                        failures++;
                        window.Close();
                        return;
                    }
                    settings.SwitchToRussian = step != 4;
                    if (live != null) live.Update(settings, false);
                    box.Text = input[step];
                    box.Select(box.TextLength, 0);
                    step++;
                    if (step == 6)
                    {
                        foreach (Control panel in window.Controls)
                            foreach (Control child in panel.Controls)
                                if (child is Button && child.Text == "Исправить") ((Button)child).PerformClick();
                    }
                    else SendKeys.SendWait(" ");
                    timer.Start();
                };
                Application.Run(window);
            }
            return step == count && failures == 0 ? 0 : 1;
        }

        public static int TrayCycle()
        {
            int step = 0, code = 1;
            using (var signal = new System.Threading.AutoResetEvent(false))
            using (var tray = new Tray(signal, true))
            using (var timer = new Timer { Interval = 450 })
            {
                timer.Tick += delegate
                {
                    if (step == 0 || step == 2)
                    {
                        if (Application.OpenForms.Count != 0) { tray.ExitThread(); return; }
                        Console.WriteLine("Tray only");
                        signal.Set();
                    }
                    else
                    {
                        if (Application.OpenForms.Count != 1 || !(Application.OpenForms[0] is MainWindow))
                        { tray.ExitThread(); return; }
                        Console.WriteLine("Main window shown");
                        tray.Toggle();
                        Application.OpenForms[0].Close();
                    }
                    step++;
                    if (step == 4)
                    {
                        code = 0;
                        timer.Stop();
                        tray.ExitThread();
                    }
                };
                timer.Start();
                Application.Run(tray);
            }
            Console.WriteLine("Tray exit: " + code);
            return code;
        }

        public static int Accessibility()
        {
            string[] input = { "превет", "Карабль", "Вижу Автмообиль", "Хочу дорабоать",
                "Так же хотелось бы", "Это ckjdj", "Rjhf,km" };
            string[] expected = { "Привет ", "Корабль ", "Вижу Автомобиль ", "Хочу доработать ",
                "Также хотелось бы ", "Это слово ", "Корабль " };
            var box = new System.Windows.Controls.TextBox {
                Text = "превет", Margin = new System.Windows.Thickness(16), FontSize = 20 };
            var other = new System.Windows.Controls.TextBox {
                Margin = new System.Windows.Thickness(16), FontSize = 20 };
            var panel = new System.Windows.Controls.StackPanel();
            panel.Children.Add(box);
            panel.Children.Add(other);
            var window = new System.Windows.Window {
                Title = "Проверка Правки · WPF", Content = panel, Width = 380, Height = 188,
                WindowStartupLocation = System.Windows.WindowStartupLocation.CenterScreen };
            int step = 0, code = 1, failures = 0;
            bool moved = false;
            IntPtr handle = IntPtr.Zero;
            var previous = InputLanguage.CurrentInputLanguage;
            var english = English();
            var ru = InputLanguageSwitch.RussianLayout(InputLanguageSwitch.Installed());
            window.Closing += delegate { InputLanguage.CurrentInputLanguage = previous; };
            var timer = new System.Windows.Threading.DispatcherTimer {
                Interval = TimeSpan.FromMilliseconds(680) };
            window.ContentRendered += delegate
            {
                handle = new System.Windows.Interop.WindowInteropHelper(window).Handle;
                window.Activate();
                box.Focus();
                box.CaretIndex = box.Text.Length;
                timer.Start();
            };
            timer.Tick += delegate
            {
                timer.Stop();
                if (step > 0 && !moved)
                {
                    IntPtr active = InputLanguageSwitch.Active(handle);
                    Console.WriteLine("WPF {0}: {1} HKL={2:X8}", step,
                        box.Text == expected[step - 1] ? "OK" : "FAIL", active.ToInt64());
                    if (active != (step > input.Length - 2 ? ru : english.Handle)) failures++;
                    if (box.Text != expected[step - 1]) failures++;
                    if (step == 2)
                    {
                        box = other;
                        box.Focus();
                        moved = true;
                        timer.Start();
                        return;
                    }
                }
                moved = false;
                if (step == input.Length)
                {
                    if (failures == 0) code = 0;
                    window.Close();
                    return;
                }
                var target = Target.Current();
                if (!box.IsKeyboardFocused || target == null || target.Window != handle ||
                    target.Focus != handle || NativeField.Handles(handle) || !Native.KeysReleased())
                {
                    Console.WriteLine("Stopped: WPF test editor does not have exclusive focus.");
                    window.Close();
                    return;
                }
                InputLanguage.CurrentInputLanguage = english;
                box.Text = input[step];
                box.CaretIndex = box.Text.Length;
                step++;
                SendKeys.SendWait(" ");
                timer.Start();
            };
            window.ShowDialog();
            return code;
        }

        // The parent runs the real worker. The child only supplies text to its
        // own controls and inspects the result, including the caret and suffix.
        private sealed class LongEditorChecks
        {
            private const string Prefix = "Первая фраза. ", Tail = "Следующая фраза.";
            private const string Expected = Prefix + Tests.LongSentence + ". " + Tail;
            private int step, ticks, phase;
            private readonly string name;
            internal int Code = 1;
            internal LongEditorChecks(string framework) { name = framework; }

            private bool Fail(string error)
            {
                Console.WriteLine("{0} long case {1}: FAIL ({2})", name, step + 1, error);
                return false;
            }

            internal bool Tick(IntPtr window, IntPtr field, bool focused, string value, int caret, int selection,
                bool wrapped, string firstField, Action<string, int> prepare, Action<char> insert, Action move)
            {
                var target = Target.Current();
                ticks++;
                if (!focused || target == null || target.Window != window || target.Focus != field)
                {
                    if (step == 0 && phase == 0 && ticks < 32) return true;
                    return Fail("lost focus");
                }
                if (step > 0 && firstField != Expected) return Fail("inactive field changed");
                bool doubleSpace = step == 1;
                string body = step == 2 ? Tests.LongSentence : Tests.LongSentence.Replace(",", "");
                string head = Prefix + body + (doubleSpace ? " " : "");
                string initial = head + (doubleSpace ? "" : " ") + Tail;
                if (phase == 0)
                {
                    // Allow time for the worker to subscribe to each new field.
                    if (ticks < 4) return true;
                    prepare(initial, head.Length);
                    phase = 1;
                    ticks = 0;
                    return true;
                }
                if (phase == 1)
                {
                    if (ticks < 2) return true;
                    if (!wrapped || value != initial || caret != head.Length || selection != 0 ||
                        !Native.KeysReleased()) return Fail("invalid editor state before delimiter");
                    insert(doubleSpace ? ' ' : '.');
                    phase = 2;
                    ticks = 0;
                    return true;
                }
                if (ticks < 4) return true;
                int expectedCaret = Prefix.Length + Tests.LongSentence.Length + (doubleSpace ? 2 : 1);
                if (value != Expected || caret != expectedCaret || selection != 0)
                {
                    if (ticks < 12) return true;
                    return Fail(String.Format("text matches={0}, length={1}/{2}, caret={3}/{4}, selection={5}",
                        value == Expected, value.Length, Expected.Length, caret, expectedCaret, selection));
                }
                Console.WriteLine("{0} long case {1}: OK ({2}, {3} chars, caret {4})", name, step + 1,
                    step == 0 ? "period" : doubleSpace ? "double space" : "already correct", value.Length, caret);
                if (++step == 3) { Code = 0; return false; }
                if (step == 1) move();
                ticks = phase = 0;
                return true;
            }
        }

        public static int LongNativeEditor(bool rich = false)
        {
            string framework = rich ? "RichEdit" : "WinForms";
            using (var window = new Form { Text = "Проверка Правки · " + framework + " · Длинный текст",
                Width = 470, Height = 430, StartPosition = FormStartPosition.CenterScreen })
            using (var timer = new Timer { Interval = 180 })
            {
                TextBoxBase first = rich ? (TextBoxBase)new RichTextBox() : new TextBox();
                TextBoxBase second = rich ? (TextBoxBase)new RichTextBox() : new TextBox();
                first.Multiline = second.Multiline = first.WordWrap = second.WordWrap = true;
                first.Height = second.Height = 180;
                first.Dock = DockStyle.Top;
                second.Dock = DockStyle.Bottom;
                window.Controls.AddRange(new Control[] { first, second });
                var box = first;
                var checks = new LongEditorChecks(framework);
                window.Shown += delegate { window.Activate(); box.Focus(); timer.Start(); };
                timer.Tick += delegate
                {
                    int caret = box.SelectionStart;
                    bool more = checks.Tick(window.Handle, box.Handle, box.Focused, box.Text, caret, box.SelectionLength,
                        caret > 0 && box.GetLineFromCharIndex(caret - 1) > 0, first.Text,
                        (text, position) => { box.Text = text; box.Select(position, 0); },
                        c => Native.PostMessage(box.Handle, 0x102, new IntPtr(c), IntPtr.Zero),
                        () => { box = second; box.Focus(); });
                    if (!more) { timer.Stop(); window.Close(); }
                };
                Application.Run(window);
                return checks.Code;
            }
        }

        public static int LongWpfEditor()
        {
            var panel = new System.Windows.Controls.StackPanel();
            var first = new System.Windows.Controls.TextBox { TextWrapping = System.Windows.TextWrapping.Wrap,
                AcceptsReturn = true, FontSize = 16, Height = 180 };
            var second = new System.Windows.Controls.TextBox { TextWrapping = System.Windows.TextWrapping.Wrap,
                AcceptsReturn = true, FontSize = 16, Height = 180 };
            panel.Children.Add(first);
            panel.Children.Add(second);
            var box = first;
            var window = new System.Windows.Window { Title = "Проверка Правки · WPF · Длинный текст",
                Content = panel, Width = 470, Height = 420,
                WindowStartupLocation = System.Windows.WindowStartupLocation.CenterScreen };
            var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(180) };
            var checks = new LongEditorChecks("WPF");
            IntPtr handle = IntPtr.Zero;
            window.ContentRendered += delegate
            {
                handle = new System.Windows.Interop.WindowInteropHelper(window).Handle;
                window.Activate();
                box.Focus();
                timer.Start();
            };
            timer.Tick += delegate
            {
                int caret = box.CaretIndex;
                bool more = checks.Tick(handle, handle, box.IsKeyboardFocused, box.Text, caret, box.SelectionLength,
                    caret > 0 && box.GetLineIndexFromCharacterIndex(caret - 1) > 0, first.Text,
                    (text, position) => { box.Text = text; box.Select(position, 0); },
                    c => { box.SelectedText = c.ToString(); box.Select(caret + 1, 0); },
                    () => { box = second; box.Focus(); });
                if (!more) { timer.Stop(); window.Close(); }
            };
            window.ShowDialog();
            timer.Stop();
            return checks.Code;
        }

        public static int Run(bool undoOnly = false)
        {
            var settings = new Settings { SwitchToRussian = false };
            int step = 0, failures = 0, startupTicks = 0;
            string[] start = { "превет", "Привет как", "Привет, как дела ", "превет", "автмообиль",
                "всмысле", "В смысле ", "Я незнаю", "Мы досихпор", "Сними",
                "на самомделе", "насамом деле", "Я на самомделе", "Ни вкоем случае",
                "ckjdj", "Это ckjdj", "Rjhf,km", "Карабль", "Вижу Карабль", "Автмообиль",
                "Вижу Автмообиль", "Hello world", "name@ckjdj.ru", "Привет rfr", "дорабоать", "В течении дня",
                "Он стл", "Сел на стл", "Код `пример ckjdj", "Можно подключится", "Мне нравиться",
                "Он учиться", "Он учиться в школе", "Он учиться хочет",
                "При повторном доборе", "Партия закончилась патом", "Можно зарегистрируется",
                "В течении двух недель", "Приложения обновиться ", "Школьная пора заканчивается",
                "Они работает", "Они работает ", "Новая проект ", "Согласно нового договора ",
                "Оплаты не требуется ", "Сервер перезагрузили ", "Год учились ", "Я то же приду",
                "Когда я вернусь мы поговорим ", "Книга которую ты дал лежит на столе ",
                "Солнце село и птицы замолчали ", "Он вошёл и сел ", "Возьми хотя бы зонт ",
                Tests.LongSentence.Replace(",", "") + " ", Tests.LongSentence.Replace(",", "") + ".",
                "Когда я понял что он не придёт я решил что пора уходить ",
                "Я знаю что он придёт и что она останется " };
            string[] expected = { "Привет ", "Привет, как ", "Привет, как дела? ", "превет ", "Автомобиль ",
                "В смысле ", "В смысле? ", "Я не знаю ", "Мы до сих пор ", "Сними ",
                "На самом деле ", "На самом деле ", "Я на самом деле ", "Ни в коем случае ",
                "Слово ", "Это слово ", "Корабль ", "Корабль ", "Вижу Корабль ", "Автомобиль ",
                "Вижу Автомобиль ", "Hello world ", "name@ckjdj.ru ", "Привет, как ", "Доработать ", "В течение дня ",
                "Он стал ", "Сел на стул ", "Код `пример ckjdj ", "Можно подключиться ", "Мне нравится ",
                "Он учиться ", "Он учится в школе ", "Он учиться хочет ",
                "При повторном доборе ", "Партия закончилась патом ", "Можно зарегистрироваться ",
                "В течение двух недель ", "Приложения обновятся. ", "Школьная пора заканчивается ",
                "Они работает ", "Они работают. ", "Новый проект. ", "Согласно новому договору. ",
                "Оплаты не требуется. ", "Сервер перезагрузили. ", "Год учились. ", "Я тоже приду ",
                "Когда я вернусь, мы поговорим. ", "Книга, которую ты дал, лежит на столе. ",
                "Солнце село, и птицы замолчали. ", "Он вошёл и сел. ", "Возьми хотя бы зонт. ",
                Tests.LongSentence + ". ", Tests.LongSentence + ". ",
                "Когда я понял, что он не придёт, я решил, что пора уходить. ",
                "Я знаю, что он придёт и что она останется. " };
            if (undoOnly)
            {
                start = new[] { "Он стл", null, "Он стл", "Сел на стл", "Он стл", "Он стл" };
                expected = new[] { "Он стал ", "Он стл ", "Он стл ", "Сел на стул ", "Он стал ", "Он стал " };
            }
            using (var logo = Icon.ExtractAssociatedIcon(Application.ExecutablePath))
            using (var live = new LiveCorrection(settings, true))
            using (var window = new MainWindow(settings, logo, false, true, delegate { }, delegate { }))
            using (var timer = new Timer { Interval = 400 })
            {
                var box = window.Editor;
                window.Shown += delegate
                {
                    window.Activate();
                    box.Focus();
                    live.Preview = box.Handle;
                    timer.Start();
                };
                timer.Tick += delegate
                {
                    timer.Stop();
                    if (step > 0)
                    {
                        Console.WriteLine("Live {0}: [{1}]", step, box.Text);
                        if (box.Text != expected[step - 1]) failures++;
                        if (!undoOnly && step == 3)
                        {
                            using (var image = new Bitmap(window.Width, window.Height))
                            {
                                window.DrawToBitmap(image, new Rectangle(0, 0, image.Width, image.Height));
                                image.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Live.png"));
                            }
                        }
                    }
                    if (step == start.Length)
                    {
                        window.Close();
                        return;
                    }
                    bool undo = start[step] == null;
                    if (!undo)
                    {
                        if (undoOnly) settings.LearnFromUndo = step != 4;
                        live.Update(settings, !undoOnly && step == 3);
                        window.SetPaused(live.Paused);
                        box.Text = start[step];
                        box.Select(box.TextLength, 0);
                    }
                    Target target = Target.Current();
                    if (!box.Focused || target == null || target.Window != window.Handle ||
                        target.Focus != box.Handle || !Native.KeysReleased())
                    {
                        if (step == 0 && ++startupTicks < 8) { timer.Start(); return; }
                        Console.WriteLine("Stopped: editor focus={0}, active test window={1}, " +
                            "target field={2}, modifiers and mouse released={3}", box.Focused,
                            target != null && target.Window == window.Handle,
                            target != null && target.Focus == box.Handle, Native.KeysReleased());
                        failures++;
                        window.Close();
                        return;
                    }
                    step++;
                    // Send the Ctrl+Z character to this box only, independently
                    // of the current keyboard layout.
                    if (undo) Native.PostMessage(box.Handle, 0x102, new IntPtr(0x1a), IntPtr.Zero);
                    else Native.PostMessage(box.Handle, 0x102, new IntPtr(' '), IntPtr.Zero);
                    timer.Start();
                };
                Application.Run(window);
            }
            return failures == 0 && step == expected.Length ? 0 : 1;
        }
    }
}
