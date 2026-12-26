using System;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using AutomationType = System.Windows.Automation.ControlType;

namespace Pravka
{
    internal static partial class Tests
    {
        private static int total, failures;
        private static readonly Corrector engine = new Corrector(null);
        private static readonly Settings defaults = new Settings();

        private static void Equal(object expected, object actual, string label)
        {
            total++;
            if (Object.Equals(expected, actual)) return;
            Console.WriteLine("FAIL " + label + ": [" + actual + "] expected [" + expected + "]");
            failures++;
        }

        private static void ApplicationPreferences()
        {
            string file = Path.GetTempFileName();
            try
            {
                File.WriteAllLines(file, new[] { "apps=Example.exe", "layout=False", "words=слово" }, Encoding.UTF8);
                var previous = Preferences.Load(file);
                Equal(true, previous.LearnFromUndo, "undo learning default");
                Equal(true, previous.Syntax, "sentence agreement default");
                previous.Syntax = false;
                previous.LearnFromUndo = false;
                Equal("", previous.AllowedApps, "no permissions inferred from old settings");
                Equal(true, previous.Excluded("Example"), "legacy exclusion");
                const string editor = @"C:\Тест = пример\Editor.exe";
                previous.AllowedApps = editor + @"|C:\Tools\Example.exe";
                Preferences.Save(previous, file);
                var loaded = Preferences.Load(file);
                Equal(false, loaded.Copy().LearnFromUndo, "undo learning opt-out saved");
                Equal(false, loaded.Copy().Syntax, "sentence agreement opt-out saved");
                Equal(true, loaded.Permits(editor), "save full path including equals");
                Equal(false, loaded.Permits(@"C:\Tools\Example.exe"), "saved exclusion wins");
                Equal(true, loaded.ProtectedWord("слово"), "word exception preserved");
                var copy = loaded.Copy();
                copy.Exceptions = "ГУИ; имя,\r\nТест\tПример";
                Equal(true, copy.ProtectedWord("пример"), "case and separators in exceptions");
                Equal(false, copy.ProtectedWord("слово"), "new exceptions replace previous set");
                Equal(true, loaded.ProtectedWord("слово"), "copy keeps original index intact");
                copy.Exceptions = "";
                Equal(false, copy.ProtectedWord("имя"), "clear indexed exceptions");
                Equal(false, loaded.Layout, "other setting preserved");
                loaded.AllowedApps = "";
                Preferences.Save(loaded, file);
                Equal(false, Preferences.Load(file).Permits(editor), "revoked access stays revoked");
            }
            finally { File.Delete(file); }
        }

        private static void EditorTypes()
        {
            Equal(true, AccessibleField.IsEditorCandidate(AutomationType.Edit), "text field");
            Equal(true, AccessibleField.IsEditorCandidate(AutomationType.Document), "document");
            Equal(true, AccessibleField.IsEditorCandidate(AutomationType.Group), "rich editor candidate");
            Equal(false, AccessibleField.IsEditorCandidate(AutomationType.Text), "nested text event");
            Equal(false, AccessibleField.IsEditorCandidate(AutomationType.Pane), "container event");
            Equal(true, AccessibleField.IsRichEditor("Chrome", true, false), "editable content");
            Equal(false, AccessibleField.IsRichEditor("Chrome", true, true), "read-only group");
            Equal(false, AccessibleField.IsRichEditor("Chrome", true, null), "unknown editability");
            Equal(false, AccessibleField.IsRichEditor("Chrome", false, false), "unfocusable group");
            Equal(false, AccessibleField.IsRichEditor("WPF", true, false), "ordinary group");
        }

        private static void TechnicalText()
        {
            foreach (string token in new[] { "ключ=превет", "--имя=превет", "аргумент=«превет»",
                "модуль::превет", "$превет", "${превет}", "{превет}", "%превет%", "превет()",
                "`превет`", "`в течении дня`", "`Ghbdtn rfr ltkf`", "`начало ckjdj превет",
                "```\r\nпревет как дела\r\nckjdj\r\n```" })
            {
                Full(token, token);
                Live(token + " ", token + " ");
            }
            Full("проверь `превет ckjdj` и проетк", "Проверь `превет ckjdj` и проект.");
            Full("пример\r\n```\r\nв течении дня\r\n```\r\nспасиба", "Пример\r\n```\r\nв течении дня\r\n```\r\nСпасибо.");
            Full("в будующем обноивть проетк", "В будущем обновить проект.");
            Live("Значение=превет  ", "Значение=превет  ");
            Live("Код `пример ckjdj ", "Код `пример ckjdj ");
            Live("Код `пример превет  ", "Код `пример превет  ");
            Live("Код `пример` превет ", "Код `пример` привет ");
            Live("Пример.\n", "Пример.\n");
            Live("Проверь (превет ", "Проверь (привет ");
            Full("print(превет)", "print(превет)");
            Live("print(превет,", "print(превет,");
            Live("{jhjij ", "Хорошо ");
            Live("В течении дня=значение ", "В течении дня=значение ");
            bool converted;
            engine.Apply("Код `пример ckjdj ", defaults, false, true, out converted);
            Equal(false, converted, "no layout switch inside code");
        }

        private static void Switching()
        {
            var en = new IntPtr(0x04090409);
            var uk = new IntPtr(0x08090809);
            var ru = new IntPtr(0x04190419);
            var ruOther = new IntPtr(0x12340419);
            var de = new IntPtr(0x04070407);
            var options = new Settings();
            Equal(true, options.SwitchToRussian, "new default");
            Equal(ru, InputLanguageSwitch.RussianLayout(new[] { en, ruOther, de, ru }), "standard Russian");
            Equal(ruOther, InputLanguageSwitch.RussianLayout(new[] { en, ruOther }), "other Russian");
            Equal(IntPtr.Zero, InputLanguageSwitch.RussianLayout(new[] { en, de }), "no Russian");
            Equal(IntPtr.Zero, InputLanguageSwitch.RussianLayout(new IntPtr[0]), "no layouts");
            Equal(true, InputLanguageSwitch.ShouldSwitch(options, true, en), "English to Russian");
            Equal(true, InputLanguageSwitch.ShouldSwitch(options, true, uk), "regional English");
            Equal(false, InputLanguageSwitch.ShouldSwitch(options, false, en), "unchanged language");
            Equal(false, InputLanguageSwitch.ShouldSwitch(options, true, ru), "already Russian");
            Equal(false, InputLanguageSwitch.ShouldSwitch(options, true, de), "other language");
            Equal(false, InputLanguageSwitch.ShouldSwitch(options, true, IntPtr.Zero), "unknown layout");
            options.SwitchToRussian = false;
            Equal(false, InputLanguageSwitch.ShouldSwitch(options.Copy(), true, en), "switch disabled");
            bool converted;
            Equal("Слово ", engine.Apply("ckjdj ", options, false, true, out converted), "still correct");
            Equal(true, converted, "explicit layout conversion");
            options.SwitchToRussian = true;
            foreach (string input in new[] { "hello ", "слово ", "Карабль ", "текст  ", "имя@ckjdj.ru ", "ckjdj потом " })
            {
                engine.Apply(input, options, false, true, out converted);
                Equal(false, converted, "no automatic switch for " + input);
            }
            engine.Apply("Это Rjhf,km", options, true, true, out converted);
            Equal(true, converted, "manual conversion");
            options.Exceptions = "ckjdj";
            engine.Apply("ckjdj ", options, false, true, out converted);
            Equal(false, converted, "word excluded");
            options.Layout = false;
            Equal(false, InputLanguageSwitch.ShouldSwitch(options, true, en), "layout disabled");
            var original = new Snapshot("ckjdj ", true, 6, "native");
            var edit = Edit.Difference(original.Text, "Слово ");
            Equal(true, original.Confirms(new Snapshot("Слово ", true, 6, "native"), edit), "accepted");
            Equal(true, original.Confirms(new Snapshot("Слово\u00a0", true, 6, "native"), edit), "normalized space");
            Equal(false, original.Confirms(original, edit), "rejected");
            Equal(false, original.Confirms(null, edit), "no field");
            Equal(false, original.Confirms(new Snapshot("Слово ", true, 6, "other"), edit), "changed field");
            Equal(false, original.Confirms(new Snapshot("Слово ", true, 7, "native"), edit), "moved caret");
        }

        private static void InControl(TextBoxBase box)
        {
            using (box)
            {
                box.Multiline = true;
                box.WordWrap = false;
                box.Text = "До встречи.\r\nпревет ";
                box.Select(box.TextLength, 0);
                var field = new NativeField(box.Handle);
                Equal(true, NativeField.Handles(box.Handle), box.GetType().Name);
                var snapshot = field.Read();
                Equal(true, snapshot != null, "edit read");
                if (snapshot == null) return;
                Equal("превет ", snapshot.Text, "line at caret");
                Equal(true, snapshot.AtStart, "new line");
                var change = Edit.Difference(snapshot.Text, "Привет ");
                Equal(true, field.Replace(snapshot, change), "apply");
                Equal(true, box.Text.EndsWith("Привет "), "insert and keep delimiter");
                Equal(true, box.CanUndo, "undo possible");
                box.Undo();
                Equal(true, box.Text.EndsWith("превет "), "undo");
                box.Select(0, 3);
                Equal(null, field.Read(), "selection");
                MorphFieldChecks(box, field);
                box.Select(box.TextLength, 0);
                box.ReadOnly = true;
                Equal(null, field.Read(), "read only");
            }
        }

        private static int Host()
        {
            using (var box = new TextBox { Text = "превет " })
            using (var guard = new Timer { Interval = 7500 })
            {
                box.Select(box.TextLength, 0);
                guard.Tick += delegate { Application.ExitThread(); };
                guard.Start();
                box.HandleDestroyed += delegate { Application.ExitThread(); };
                Console.WriteLine(box.Handle.ToInt64().ToString(CultureInfo.InvariantCulture));
                Application.Run();
            }
            return 0;
        }

        private static void CrossProcess()
        {
            var start = new ProcessStartInfo(Application.ExecutablePath, "--host")
                { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true };
            using (var peer = Process.Start(start))
            {
                var hwnd = new IntPtr(Int64.Parse(peer.StandardOutput.ReadLine().Trim('\ufeff'), CultureInfo.InvariantCulture));
                try
                {
                    var field = new NativeField(hwnd);
                    var first = field.Read();
                    Equal(true, first != null, "other process");
                    if (first == null) return;
                    Equal("превет ", first.Text, "other process original");
                    var edit = Edit.Difference(first.Text, engine.Apply(first.Text, defaults, false, first.AtStart));
                    Equal(true, field.Replace(first, edit), "other process replace");
                    Equal("Привет ", field.Read().Text, "other process corrected");
                }
                finally
                {
                    IntPtr result;
                    Native.SendMessageTimeout(hwnd, 0x10, IntPtr.Zero, IntPtr.Zero, 2, 200, out result);
                    peer.WaitForExit(1000);
                }
            }
        }

        private static void Layout(Control control)
        {
            var handle = control.Handle;
            foreach (Control child in control.Controls) Layout(child);
            control.PerformLayout();
        }

        private static void Render(Form form, string name)
        {
            using (form)
            {
                Layout(form);
                using (var bitmap = new Bitmap(form.Width, form.Height))
                {
                    form.DrawToBitmap(bitmap, new Rectangle(0, 0, form.Width, form.Height));
                    bitmap.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, name + ".png"));
                }
            }
        }

        [STAThread]
        public static int Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            Application.EnableVisualStyles();
            if (args.Length != 0 && args[0] == "--host") return Host();
            Application.SetCompatibleTextRenderingDefault(false);
            if (args.Length != 0 && args[0] == "--live") return Interactive.Run();
            if (args.Length != 0 && args[0] == "--analysis") return AnalysisDialog();
            if (args.Length != 0 && args[0] == "--undo") return Interactive.Run(true);
            if (args.Length != 0 && args[0] == "--switch") return Interactive.SwitchLanguage(false);
            if (args.Length != 0 && args[0] == "--external") return Interactive.SwitchLanguage(true);
            if (args.Length != 0 && args[0] == "--approved") return Interactive.ApprovedEditor("--external");
            if (args.Length != 0 && args[0] == "--long-native") return Interactive.ApprovedEditor("--long-native-editor");
            if (args.Length != 0 && args[0] == "--long-native-editor") return Interactive.LongNativeEditor();
            if (args.Length != 0 && args[0] == "--long-rich") return Interactive.ApprovedEditor("--long-rich-editor");
            if (args.Length != 0 && args[0] == "--long-rich-editor") return Interactive.LongNativeEditor(true);
            if (args.Length != 0 && args[0] == "--long-wpf") return Interactive.ApprovedEditor("--long-wpf-editor");
            if (args.Length != 0 && args[0] == "--long-wpf-editor") return Interactive.LongWpfEditor();
            if (args.Length != 0 && args[0] == "--scope")
                return Interactive.ApprovedEditor("--fields-editor") | Interactive.ApprovedEditor("--denied-editor");
            if (args.Length != 0 && args[0] == "--fields-editor") return Interactive.Fields(true);
            if (args.Length != 0 && args[0] == "--denied-editor") return Interactive.Fields(false);
            if (args.Length != 0 && args[0] == "--uia") return Interactive.ApprovedEditor("--wpf-editor");
            if (args.Length != 0 && args[0] == "--wpf-editor") return Interactive.Accessibility();
            if (args.Length != 0 && args[0] == "--tray") return Interactive.TrayCycle();
            if (args.Length != 0 && args[0] == "--github")
            {
                try { return CheckGitHub(); }
                catch (Exception ex) { Console.WriteLine(ex.GetType().Name + ": " + ex.Message); return 1; }
            }
            Updates();
            ApplicationPreferences();
            MorphologyChecks();
            InflectionChecks();
            WordAnalysisChecks();
            SentenceAnalysisChecks();
            SyntaxChecks();
            PunctuationChecks();
            ClauseSequenceChecks();
            ReportedClauseChecks();
            ReportedAgreementChecks();
            AmbiguousSubjectChecks();
            CorrectionReviewChecks();
            ReviewHintChecks();
            PunctuationHintChecks();
            ReviewDialogChecks();
            LongPreviewChecks();
            ExternalSentenceChecks();
            ConjunctionChecks();
            Language();
            Context();
            PrecisionRules();
            MarkdownChecks();
            MarkdownLinksChecks();
            MarkdownInlineChecks();
            ProtectedInputChecks();
            ReflexiveEndings();
            TechnicalText();
            UndoLearning();
            EditorTypes();
            Switching();
            LayoutAndCase();
            PhraseSpacing();
            BuiltInDictionary();
            VocabularyChecks();
            PersonalChecks();
            InControl(new TextBox());
            InControl(new RichTextBox());
            using (var box = new TextBox { PasswordChar = '*', Text = "превет " })
            {
                box.Select(box.TextLength, 0);
                Equal(null, new NativeField(box.Handle).Read(), "password");
            }
            using (var spelling = new WindowsSpelling())
            {
                Console.WriteLine("Windows ru-RU: " + spelling.Available);
                Console.WriteLine("Windows example: автмообиль -> " + spelling.Suggest("автмообиль"));
                Equal("слово", spelling.Suggest("слово"), "valid word");
                var combined = new Corrector(spelling);
                VocabularyWithWindows(combined);
                foreach (string sentence in new[] { "При доборе сотрудников.", "Партия закончилась патом.",
                    "Ветер отвеет мякину.", "Увидел Александра Друзя.", "Мы стали сильнее." })
                    Equal(sentence, combined.Apply(sentence, defaults, true, true), "morphology + Windows " + sentence);
                Equal("Мне нравится учиться. Нужно созвониться.", combined.Apply(
                    "мне нравиться учиться. нужно созвонится", defaults, true, true), "reflexive with Windows");
                Console.WriteLine("Windows initial capital: Карабль -> " + spelling.Suggest("Карабль"));
                Console.WriteLine("Windows initial capital: Автмообиль -> " + spelling.Suggest("Автмообиль"));
                Equal("Корабль ", combined.Apply("Карабль ", defaults, false, true), "capital with spell checker");
                Equal("Вижу Корабль ", combined.Apply("Вижу Rjhf,km ", defaults, false, true), "layout with spell checker");
                Equal("Привет, как дела?", combined.Apply("Ghbdtn rfr ltkf", defaults, true, true), "mixed layout + punctuation");
                Equal("Hello world! This is an English message.", combined.Apply("Hello world! This is an English message.", defaults, true, true), "English message");
                Equal("Петров ", combined.Apply("Петров ", defaults, false, true), "valid Russian name");
                if (spelling.Available)
                {
                    Equal(true, spelling.IsRussian("корабль"), "Russian dictionary recognizer");
                    Equal(false, spelling.IsRussian("жжжжжщщщ"), "unknown token");
                    if (spelling.IsRussian("автомобиль"))
                        Equal("Вот автомобиль ", combined.Apply("Вот fdnjvj,bkm ", defaults, false, true), "layout using system dictionary");
                    if (spelling.IsRussian("Москва"))
                        Equal("Москва ", combined.Apply("Vjcrdf ", defaults, false, true), "proper name in wrong layout");
                    if (spelling.Suggest("Автмообиль") == "Автомобиль")
                    {
                        Equal("Вижу Автомобиль ", combined.Apply("Вижу Автмообиль ", defaults, false, true), "system title in sentence");
                        Equal("Автомобиль ", combined.Apply("Автмообиль ", defaults, false, true), "system title at start");
                    }
                }
                foreach (string input in new[] { "на самомделе", "насамом деле" })
                {
                    string typing = "";
                    foreach (string part in input.Split(' '))
                        typing = combined.Apply(typing + part + " ", defaults, false, true);
                    Equal("На самом деле ", typing, "word by word " + input);
                    Equal("На самом деле.", combined.Apply(input, defaults, true, true), "editor " + input);
                }
                Equal("В смысле?", combined.Apply("всмысле", defaults, true, true), "system spelling on");
                Equal("В смысле? ", combined.Apply("В смысле  ", defaults, false, true), "two spaces with system spelling");
            }
            CrossProcess();
            using (var logo = Icon.ExtractAssociatedIcon(Application.ExecutablePath))
            using (var paused = new Icon(Assembly.GetExecutingAssembly().GetManifestResourceStream("Paused.ico")))
            {
                Equal(true, paused.Width >= 16, "pause icon");
                var preview = new MainWindow(new Settings(), logo, true, true, delegate { }, delegate { });
                preview.Editor.Text = engine.Apply("превет как дела? я думаю что севодня всё будет харашо",
                    defaults, true, true);
                Render(preview, "Main");
                var sampleReview = CorrectionReview.Create(engine,
                    "Превет, Анна! Я знаю что ты уже в пути. Не забудь одеть пальто и оплатить за проезд.", defaults);
                Render(new ReviewDialog(sampleReview, 10000), "Review");
                var update = new UpdateWindow(logo, true);
                update.RenderStatus(null, false, false, true, null);
                Render(update, "Updates");
                Render(new AppSelection(new Settings()), "Applications");
                Render(new Exclusions(new Settings()), "Exclusions");
                RenderPersonal();
                var readings = Morphology.Analyze("стали");
                Render(new WordAnalysis("стали", readings, MorphContext.Preferred(readings, "из", null)), "WordAnalysis");
                Render(new SentenceAnalysis(SentenceSyntax.Explain("Новая программа работают.", new Settings())),
                    "SentenceAnalysis");
                Render(new SentenceAnalysis(SentenceSyntax.Explain("Книга которую ты дал лежит на столе.", new Settings())),
                    "ClausePunctuation");
                Render(new SentenceAnalysis(SentenceSyntax.Explain(LongSentence.Replace(",", "") + ".", defaults)),
                    "LongSentence");
            }
            Console.WriteLine("Checks: " + total + ", failures: " + failures);
            return failures == 0 ? 0 : 1;
        }
    }
}
