using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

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

        private static void Live(string input, string expected)
        {
            var result = engine.Apply(input, defaults, false, true);
            Equal(expected, result, input);
            var edit = Edit.Difference(input, result);
            if (input != expected)
            {
                Equal(true, edit != null, "applicable " + input);
                if (edit != null)
                    Equal(expected, input.Substring(0, input.Length - edit.OldText.Length) + edit.NewText, "patch");
            }
        }

        private static void Full(string input, string expected)
        {
            var result = engine.Apply(input, defaults, true, true);
            Equal(expected, result, input);
            Equal(expected, engine.Apply(expected, defaults, true, true), "idempotent " + input);
        }

        private static void Language()
        {
            Live("всмысле ", "В смысле ");
            Live("ВсмЫсле ", "ВсмЫсле ");
            Live("Всмысле?", "В смысле?");
            Live("ВСМЫСЛЕ!", "В СМЫСЛЕ!");
            Live("Это всмысле ", "Это в смысле ");
            Live("А всмысле ", "А в смысле ");
            Live("В смысле  ", "В смысле? ");
            Live("всмысле  ", "В смысле? ");
            Live("всмысли ", "В смысле ");
            Live("Я незнаю ", "Я не знаю ");
            Live("Я не знаю восколько ", "Я не знаю, во сколько ");
            Live("Я не знаю во сколько ", "Я не знаю, во сколько ");
            Live("Я досихпор ", "Я до сих пор ");
            Live("Я впринципе ", "Я в принципе ");
            Live("Попробуй ещераз ", "Попробуй ещё раз ");
            Live("Я врятли ", "Я вряд ли ");
            Live("У тебя чтоли ", "У тебя что ли ");
            Live("Давай подругому ", "Давай по-другому ");
            Live("Всё попрежнему ", "Всё по-прежнему ");
            Live("Всёравно ", "Всё равно ");
            Live("Какойнибудь ", "Какой-нибудь ");
            Live("Посмотри @всмысле ", "Посмотри @всмысле ");
            Live("https://пример.рф/всмысле ", "https://пример.рф/всмысле ");
            Live("Метка всмысле_2 ", "Метка всмысле_2 ");
            Live("Имя всмысле.рф ", "Имя всмысле.рф ");
            Live("Адрес всмысле@example.org ", "Адрес всмысле@example.org ");
            foreach (string valid in new[] { "тоже", "также", "зато", "чтобы", "сначала", "насчёт",
                "вовремя", "оттого", "несмотря", "сними", "передней", "передним", "назавтра",
                "сума", "сутра", "снами", "нечего", "неплохо", "незачем", "налету", "неважно" })
                Equal(valid, engine.Apply(valid, new Settings { Punctuation = false, Capitals = false },
                    false, true), "do not split " + valid);
            Live("Зато ", "Зато ");
            Live("Чтобы ", "Чтобы ");
            Full("всмысле", "В смысле?");
            Full("всмысле слова", "В смысле слова.");
            Full("я незнаю восколько ты придёшь", "Я не знаю, во сколько ты придёшь.");
            Full("восколько встречаемся", "Во сколько встречаемся?");
            Full("я досихпор незнаю", "Я до сих пор не знаю.");
            Full("я всетаки немогу прийти", "Я всё-таки не могу прийти.");
            Full("впринципе я непричём", "В принципе я ни при чём.");
            Full("Я тоже хочу сначала попробовать", "Я тоже хочу сначала попробовать.");
            Equal("всмысле ", engine.Apply("всмысле ", new Settings { Exceptions = "всмысле" }, false, true), "phrase exception");
            Equal("всмысле ", engine.Apply("всмысле ", new Settings { Spelling = false, Capitals = false }, false, true), "spelling off");
            Live("превет ", "Привет ");
            Live("привет ", "Привет ");
            Live("Привет как ", "Привет, как ");
            Live("Привет, как дела  ", "Привет, как дела? ");
            Live("Привет, как дела\u00a0 ", "Привет, как дела? ");
            Live("Скажи, пожалуйста как ", "Скажи, пожалуйста, как ");
            Live("Нет спасибо ", "Нет, спасибо ");
            Live("Я позвоню когда ", "Я позвоню, когда ");
            Live("Спасибо большое  ", "Спасибо большое. ");
            Live("Договорились  ", "Договорились. ");
            Live("Привет ,", "Привет,");
            Live("Привет,как ", "Привет, как ");
            Live("првиет!", "Привет!");
            Live("СПАСИБА.", "СПАСИБО.");
            Live("Я думаю что ", "Я думаю, что ");
            Live("Я знаю, что ", "Я знаю, что ");
            Live("Я принёс то что ", "Я принёс то что ");
            Live("Я приду если ", "Я приду, если ");
            Live("Даже если ", "Даже если ");
            Live("Спасибо что ", "Спасибо, что ");
            Live("Я ушёл потому что ", "Я ушёл, потому что ");
            Live("Хочу но ", "Хочу, но ");
            Live("Я хочу чтобы ", "Я хочу, чтобы ");
            Live("Уже здесь. спасиба ", "Уже здесь. Спасибо ");
            Live("Не знаю когда ", "Не знаю, когда ");
            Live("В тексте раставляются ", "В тексте расставляются ");
            Live("Тут ктото ", "Тут кто-то ");
            Live("И досвидания!", "И до свидания!");
            Live("Привет, @превет ", "Привет, @превет ");
            Live("https://пример.рф/превет ", "https://пример.рф/превет ");
            Live("Имя_превет ", "Имя_превет ");
            Live("превет123 ", "превет123 ");
            Live("превет@example.com ", "превет@example.com ");
            Live("слово-превет ", "слово-превет ");
            Live("Hello world  ", "Hello world  ");
            Live("👋 превет ", "👋 привет ");
            Live("   ", "   ");
            Live("", "");
            Live("Пока!  ", "Пока!  ");
            Live("превет\u00a0", "Привет\u00a0");
            Full("превет как дела", "Привет, как дела?");
            Full("я думаю что севодня всё будет харашо", "Я думаю, что сегодня всё будет хорошо.");
            Full("где ты сейчас", "Где ты сейчас?");
            Full("я знаю что ты придёшь. спасиба!", "Я знаю, что ты придёшь. Спасибо!");
            Full("превет,мир!", "Привет, мир!");
            Full("завтро позвоню потому что уже поздно", "Завтра позвоню, потому что уже поздно.");
            Full("я люблю море но не люблю жару", "Я люблю море, но не люблю жару.");
            Full("как у тебя дела", "Как у тебя дела?");
            Full("скажи пожалуйста где ты", "Скажи, пожалуйста, где ты?");
            Full("превет как дела? я думаю что севодня всё будет харашо",
                "Привет, как дела? Я думаю, что сегодня всё будет хорошо.");
            Full("первая строка\r\nвторая строка", "Первая строка\r\nВторая строка.");
            Full("вот https://домен.рф/превет", "Вот https://домен.рф/превет");
            Equal("привет ", engine.Apply("превет ", defaults, false, false), "cut off prefix");
            var options = new Settings { Spelling = false, Capitals = false, DoubleSpace = false };
            Equal("превет  ", engine.Apply("превет  ", options, false, true), "options");
            options.Punctuation = false;
            Equal("я знаю что ", engine.Apply("я знаю что ", options, false, true), "commas disabled");
            options = new Settings { Exceptions = "превет, тест", ExcludedApps = "Foo, bar.exe" };
            Equal("превет ", engine.Apply("превет ", options, false, true), "exceptions");
            Equal(true, options.Excluded("foo"), "exclude process");
            Equal(true, options.Excluded("Bar"), "exclude exe");
            Equal(false, options.Excluded("Bar2"), "exact name");
            Equal(true, WindowsSpelling.OneEdit("автмообиль", "автомобиль"), "transpose");
            Equal(true, WindowsSpelling.OneEdit("мессто", "место"), "delete");
            Equal(true, WindowsSpelling.OneEdit("тт", "тут"), "insert");
            Equal(true, WindowsSpelling.OneEdit("малоко", "молоко"), "replace");
            Equal(false, WindowsSpelling.OneEdit("малако", "молоко"), "ambiguous");
            Equal(null, Edit.Difference("ух😀 ", "Ах😀 "), "emoji guard");
            foreach (char c in " \u00a0.,:;!?") Equal(true, LiveCorrection.IsDelimiter(c), "delimiter " + c);
            foreach (char c in "ABCЯё1\r\n\t-") Equal(false, LiveCorrection.IsDelimiter(c), "not delimiter " + c);
            Equal(false, LiveCorrection.EndsWord("Rjhf,"), "comma within a layout mistake");
            Equal(true, LiveCorrection.EndsWord("Rjhf,km "), "layout token complete");
            Equal(true, LiveCorrection.EndsWord("превет,"), "Russian comma");
            Equal(true, LiveCorrection.EndsWord("превет!"), "Russian exclamation");
            var app = new Settings();
            const string chosen = @"C:\Example\TextEditor.exe";
            Equal(false, app.Permits(chosen), "opt in first");
            app.AllowedApps = chosen + @"|C:\Example\Another.exe|C:\Example\keepass.exe";
            Equal(true, app.Copy().Permits(chosen.ToLowerInvariant()), "permitted path");
            Equal(false, app.Permits(@"D:\Example\TextEditor.exe"), "different executable");
            Equal(false, app.Permits("TextEditor.exe"), "bare name");
            Equal(false, app.Permits(@"C:\Example\keepass.exe"), "blocked by default");
            app.ExcludedApps = "texteditor";
            Equal(false, app.Permits(chosen), "exclusions first");
            Equal(true, app.Permits(@"C:\Example\Another.exe"), "second path");
            app.AllowedApps = @"C:TextEditor.exe|\TextEditor.exe";
            app.ExcludedApps = "";
            Equal(false, app.Permits(@"C:TextEditor.exe"), "drive-relative name");
            Equal(false, app.Permits(@"\TextEditor.exe"), "root-relative name");
        }

        private static void ApplicationPreferences()
        {
            string file = Path.GetTempFileName();
            try
            {
                File.WriteAllLines(file, new[] { "apps=Example.exe", "layout=False", "words=слово" }, Encoding.UTF8);
                var previous = Preferences.Load(file);
                Equal("", previous.AllowedApps, "no permissions inferred from old settings");
                Equal(true, previous.Excluded("Example"), "legacy exclusion");
                const string editor = @"C:\Тест = пример\Editor.exe";
                previous.AllowedApps = editor + @"|C:\Tools\Example.exe";
                Preferences.Save(previous, file);
                var loaded = Preferences.Load(file);
                Equal(true, loaded.Permits(editor), "save full path including equals");
                Equal(false, loaded.Permits(@"C:\Tools\Example.exe"), "saved exclusion wins");
                Equal(true, loaded.ProtectedWord("слово"), "word exception preserved");
                Equal(false, loaded.Layout, "other setting preserved");
                loaded.AllowedApps = "";
                Preferences.Save(loaded, file);
                Equal(false, Preferences.Load(file).Permits(editor), "revoked access stays revoked");
            }
            finally { File.Delete(file); }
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

        private static void LayoutAndCase()
        {
            Live("Карабль ", "Корабль ");
            Live("Вижу Карабль ", "Вижу Корабль ");
            Live("Вижу карабль ", "Вижу корабль ");
            Live("Вижу КАРАБЛЬ!", "Вижу КОРАБЛЬ!");
            Live("Карабли ", "Корабли ");
            Live("Мой КаРаБль ", "Мой КаРаБль ");
            Live("ckjdj ", "Слово ");
            Live("Это ckjdj ", "Это слово ");
            Live("Ckjdj ", "Слово ");
            Live("CKJDJ ", "СЛОВО ");
            Live("ckjdj, ", "Слово, ");
            Live("Rjhf,km ", "Корабль ");
            Live("rjhf,km ", "Корабль ");
            Live("Там Rjhf,km! ", "Там Корабль! ");
            Live("Там RJHF<KM ", "Там КОРАБЛЬ ");
            Live("Там Rfhf,km ", "Там Корабль ");
            Live("Ghbdtn ", "Привет ");
            Live("Привет rfr ", "Привет, как ");
            Live("Привет, как ltkf  ", "Привет, как дела? ");
            Live("Я k.,k. ", "Я люблю ");
            Live("Я k.,k.!", "Я люблю!");
            Live("ctujlyz ", "Сегодня ");
            Live("Cgfcb,j ", "Спасибо ");
            Live("Тест ckjdj\u00a0", "Тест слово\u00a0");
            Live("ckjdj после ", "ckjdj после ");
            Live("Rjhf,km затем ckjdj ", "Rjhf,km затем слово ");
            Full("Ghbdtn rfr ltkf", "Привет, как дела?");
            Full("Карабль и ckjdj", "Корабль и слово.");
            Full("Это Rjhf,km, а это ckjdj", "Это Корабль, а это слово.");
            Full("ckjdj. Rjhf,km!", "Слово. Корабль!");
            Full("Карабль. карабль.", "Корабль. Корабль.");
            foreach (string input in new[] {
                "hello", "Hello", "world", "Windows", "hello world", "Microsoft", "GitHub", "OpenAI",
                "iPhone", "HTML", "CPU", "her", "hey", "the", "test", "just", "it", "in", "RjHf,km",
                "ckjdj.com", "https://example.com/ckjdj", "name@ckjdj.ru", "ckjdj@example.com", "@ckjdj",
                "#ckjdj", "ckjdj_1", "ckjdj2", "id-ckjdj", @"C:\ckjdj", "ckjdj.txt", "foo.ckjdj",
                "a/ckjdj", "ckjdjБ", "Пckjdj", "file_Карабль", "Карабль.рф", "Карабль@example.com" })
            {
                Live(input + " ", input + " ");
                Equal(input, engine.Apply(input, defaults, true, true), "unchanged token " + input);
            }
            var options = new Settings { Capitals = false, Punctuation = false, Windows = false };
            Equal("слово", engine.Apply("ckjdj", options, true, true), "layout offline");
            Equal("Корабль", engine.Apply("Rjhf,km", options, true, true), "layout punctuation key");
            Equal("Корабль", engine.Apply("Карабль", options, true, true), "title offline");
            Equal("ckjdj ", engine.Apply("ckjdj ", options, false, false), "cut off layout");
            options.Exceptions = "Карабль, ckjdj";
            Equal("Карабль ckjdj", engine.Apply("Карабль ckjdj", options, true, true), "user exclusions");
            options.Exceptions = "корабль";
            Equal("Rjhf,km", engine.Apply("Rjhf,km", options, true, true), "target exclusion");
            options.Exceptions = "";
            options.Layout = false;
            Equal("ckjdj Rjhf,km Корабль", engine.Apply("ckjdj Rjhf,km Карабль", options, true, true), "layout disabled");
            options.Spelling = false;
            options.Layout = true;
            Equal("слово Карабль", engine.Apply("ckjdj Карабль", options, true, true), "independent options");
            Equal(null, Edit.Difference("ckjdj ", "a "), "no Latin output in live edits");
            Equal(null, Edit.Difference("@ckjdj ", "слово "), "identifier guard");
        }

        private static void PhraseSpacing()
        {
            Live("на самомделе ", "На самом деле ");
            Live("насамом деле ", "На самом деле ");
            Live("Это на самомделе ", "Это на самом деле ");
            Live("Это насамом деле!", "Это на самом деле!");
            Live("На самомделе,", "На самом деле,");
            Live("НА САМОМДЕЛЕ ", "НА САМОМ ДЕЛЕ ");
            Live("НАСАМОМ ДЕЛЕ ", "НА САМОМ ДЕЛЕ ");
            Live("Я на\u00a0самомделе ", "Я на\u00a0самом деле ");
            Live("На самомделе  ", "На самом деле. ");
            Live("Мы до сихпор ", "Мы до сих пор ");
            Live("Мы досих пор ", "Мы до сих пор ");
            Live("Проверь на всякийслучай ", "Проверь на всякий случай ");
            Live("В томчисле ", "В том числе ");
            Live("По крайнеймере ", "По крайней мере ");
            Live("Ни вкоемслучае ", "Ни в коем случае ");
            Live("Вто же время ", "В то же время ");
            Live("В тоже время ", "В то же время ");
            Live("С днемрождения!", "С днём рождения!");
            Live("Это на самом деле ", "Это на самом деле ");
            Live("Это насамомделе ", "Это на самом деле ");
            Live("Только самомделе ", "Только самомделе ");
            Live("Я тоже ", "Я тоже ");
            Live("Я наса момделе ", "Я наса момделе ");
            Live("Это на, самомделе ", "Это на, самомделе ");
            Live("Это на\r\nсамомделе ", "Это на\r\nСамомделе ");
            Live("Это на самомДеле ", "Это на самомДеле ");
            Live("Это @на самомделе ", "Это @на самомделе ");
            Live("Это на самомделе.рф ", "Это на самомделе.рф ");
            Live("Это на самомделе_1 ", "Это на самомделе_1 ");
            Live("Это на самомделе было ", "Это на самомделе было ");
            Full("на самомделе всё хорошо", "На самом деле всё хорошо.");
            Full("насамом деле всё хорошо", "На самом деле всё хорошо.");
            Full("я думаю что на самомделе всё так", "Я думаю, что на самом деле всё так.");
            Full("это насамом деле так. мы до сихпор ждём", "Это на самом деле так. Мы до сих пор ждём.");
            Full("это «на самомделе»", "Это «на самом деле»");
            var options = new Settings { Capitals = false, Punctuation = false };
            Equal("на самом деле", engine.Apply("на самомделе", options, true, true), "manual lower case");
            Equal("на самом деле ", engine.Apply("насамом деле ", options, false, true), "live lower case");
            Equal("на\r\nсамомделе", engine.Apply("на\r\nсамомделе", options, true, true), "line break");
            Equal("на\tсамомделе", engine.Apply("на\tсамомделе", options, true, true), "tab");
            Equal("на  самомделе", engine.Apply("на  самомделе", options, true, true), "existing double space");
            Equal("на самомделе ", engine.Apply("на самомделе ", options, false, false), "partial first token");
            options.Exceptions = "самомделе";
            Equal("на самомделе ", engine.Apply("на самомделе ", options, false, true), "except last part");
            options.Exceptions = "насамом";
            Equal("насамом деле ", engine.Apply("насамом деле ", options, false, true), "except first part");
            options.Exceptions = "";
            options.Spelling = false;
            Equal("на самомделе ", engine.Apply("на самомделе ", options, false, true), "live spelling off");
            Equal("насамом деле", engine.Apply("насамом деле", options, true, true), "manual spelling off");
        }

        private static int CheckMissingSpaces(string phrase, Settings options)
        {
            string[] words = phrase.Split(' ');
            if (words.Length < 3 || phrase.Contains("-")) return 0;
            // Each bit represents a space that remained in the input. Omit the
            // fully joined and the fully spaced forms, both tested separately.
            int allSpaces = (1 << (words.Length - 1)) - 1;
            for (int mask = 1; mask < allSpaces; mask++)
            {
                string input = words[0];
                for (int i = 1; i < words.Length; i++)
                    input += ((mask & (1 << (i - 1))) == 0 ? "" : " ") + words[i];
                Equal(phrase, engine.Apply(input, options, true, true), "whole phrase " + input);
                Equal(phrase + " ", engine.Apply(input + " ", options, false, true), "live phrase " + input);
                Equal(true, Edit.Difference(input + " ", phrase + " ") != null, "applicable phrase " + input);
            }
            return allSpaces - 1;
        }

        private static void BuiltInDictionary()
        {
            var options = new Settings { Capitals = false, Punctuation = false };
            int count = 0;
            int variants = 0;
            var phrases = new HashSet<string>();
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("ru.txt"))
            using (var reader = new StreamReader(stream, Encoding.UTF8))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (line.Length == 0 || line.StartsWith("#")) continue;
                    string[] parts = line.Split('=');
                    if (phrases.Add(parts[0])) variants += CheckMissingSpaces(parts[0], options);
                    Equal(parts[0], engine.Apply(parts[0], options, true, true), "unchanged " + parts[0]);
                    foreach (string word in parts[1].Split(' '))
                    {
                        Equal(parts[0] + " ", engine.Apply(word + " ", options, false, true), word);
                        Equal(true, Edit.Difference(word + " ", parts[0] + " ") != null, "applicable " + word);
                        count++;
                    }
                }
            }
            Console.WriteLine("Built-in replacements: " + count);
            Console.WriteLine("Partial phrase variants: " + variants);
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
            if (args.Length != 0 && args[0] == "--switch") return Interactive.SwitchLanguage(false);
            if (args.Length != 0 && args[0] == "--external") return Interactive.SwitchLanguage(true);
            if (args.Length != 0 && args[0] == "--approved") return Interactive.ApprovedEditor("--external");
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
            Language();
            Switching();
            LayoutAndCase();
            PhraseSpacing();
            BuiltInDictionary();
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
                var update = new UpdateWindow(logo, true);
                update.RenderStatus(null, false, false, true, null);
                Render(update, "Updates");
                Render(new AppSelection(new Settings()), "Applications");
                Render(new Exclusions(new Settings()), "Exclusions");
            }
            Console.WriteLine("Checks: " + total + ", failures: " + failures);
            return failures == 0 ? 0 : 1;
        }
    }
}
