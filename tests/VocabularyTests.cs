using System;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace Pravka
{
    internal static partial class Tests
    {
        private static void VocabularyChecks()
        {
            foreach (var pair in new[] {
                new[] { "заверщай работу после аппурва", "Завершай работу после аппрува" },
                new[] { "хочу аппрву на коммти", "Хочу аппрув на коммит" },
                new[] { "линвистика и морфолгия", "Лингвистика и морфология" },
                new[] { "домакша у преопда", "Домашка у препода" },
                new[] { "чкени скрнишот вличке", "Чекни скриншот в личке" },
                new[] { "я насозвоне", "Я на созвоне" },
                new[] { "это было наизи", "Это было на изи" },
                new[] { "безрофла мне покайфу", "Без рофла мне по кайфу" },
                new[] { "не завещай процесс", "Не завершай процесс" },
                new[] { "завещайте сеанс", "Завершайте сеанс" },
                new[] { "ЗАВЕЩАЙ СБОРКУ", "ЗАВЕРШАЙ СБОРКУ" },
                new[] { "завещай дом сыну", "Завещай дом сыну" },
                new[] { "не завещай программу", "Не завещай программу" },
                new[] { "апрув и аппрув", "Апрув и аппрув" },
                new[] { "лингвистка изучает лингвистику", "Лингвистка изучает лингвистику" } })
            {
                Typing(pair[0], pair[1], defaults);
                Full(pair[0], pair[1] + ".");
            }
            Live("Завещай ", "Завещай ");
            Live("Завещай\u00a0процесс!", "Завершай\u00a0процесс!");
            Live("Завещай, процесс ", "Завещай, процесс ");
            Live("Завещай процессор ", "Завещай процессор ");
            Live("Завещай @процесс ", "Завещай @процесс ");
            Live("Когда я получу аппрув я отправлю отчёт.", "Когда я получу аппрув, я отправлю отчёт.");
            Full("когда я закончу домашку я напишу тебе", "Когда я закончу домашку, я напишу тебе.");
            Full("если я получу аппрув мы сможем начать работу", "Если я получу аппрув, мы сможем начать работу.");
            Equal(null, SentenceSyntax.Explain("Когда я получу аппрувк я отправлю отчёт.", defaults).Suggestion,
                "unknown ending is not a noun");
            var options = new Settings { Capitals = false, Punctuation = false };
            foreach (string token in new[] { "апПрув", "АППРУВ", "аппрува", "лингвистика", "комит",
                "завещай", "завещание", "завещаю", "аппурв_тест", "коммти2", "id-аппурв", "заверщай.рф",
                "https://пример.рф/аппурв", "#аппурв", "@линвистика", "файл=коммти", "аппурвAPI", "`заверщай аппурв`" })
            {
                Equal(token, engine.Apply(token, options, true, true), "unchanged " + token);
                Equal(token + " ", engine.Apply(token + " ", options, false, true), "unchanged live " + token);
            }
            foreach (string exception in new[] { "завещай", "процесс" })
            {
                options.Exceptions = exception;
                Equal("не завещай процесс", engine.Apply("не завещай процесс", options, true, true), "protected command");
                Typing("не завещай процесс", "не завещай процесс", options);
            }
            options.Exceptions = "";
            options.Spelling = false;
            Typing("заверщай и не завещай процесс", "заверщай и не завещай процесс", options);
            Equal(false, DomainLexicon.Accepts("парсинн"), "exact forms only");
            Equal(false, DomainLexicon.IsNoun("чекнуть"), "slang verb cannot stand in for noun");
            foreach (string command in new[] { "git checkout xfn", "npm install xfn", "return bpb;",
                "const bpb = 0;", "git checkout ckjdj", "  git switch ghbdtn", "docker run rjhf,km",
                "Press any key.", "Нажми next.", "Расширение exe.", "xfn", "bpb" })
            {
                bool converted;
                Equal(command, engine.Apply(command, defaults, true, true, out converted), "preserve command " + command);
                Equal(false, converted, "keep keyboard layout " + command);
                Live(command + " ", command + " ");
            }
            Full("git checkout ckjdj\r\nпревет", "git checkout ckjdj\r\nПривет.");
            Full("git помогает проверить коммти", "git помогает проверить коммит.");
            Full("k.,k.", "Люблю.");
        }

        private static void VocabularyWithWindows(Corrector combined)
        {
            var options = new Settings { Capitals = false, Punctuation = false };
            foreach (string word in ("парсинг созвона созвоне созвон нейронку закоммить протестить форкнуть " +
                "хоткей разраб бэклог проджект стипуху курсача дипломке матане препод аппрув аппрувы " +
                "аппрувни домашку фидбэк фидбек лингвистика ахаха мемчик загугли хейтер рилсы " +
                "вайбовый тильт спавнится алерты кринжом чеклист").Split())
            {
                Equal(true, DomainLexicon.Accepts(word) || Morphology.Analyze(word).Length > 0, "recognized " + word);
                string text = "Проверяем " + word;
                Equal(text, combined.Apply(text, options, true, true), "preserve term " + word);
                Equal(text + " ", combined.Apply(text + " ", options, false, true), "preserve live " + word);
            }
            Equal("Когда мы закончим созвон, я пришлю отчёт.", combined.Apply(
                "когда мы закончим созвон я пришлю отчёт", defaults, true, true), "clause with domain noun");
            Equal("Не завершай процесс.", combined.Apply("не завещай процесс", defaults, true, true), "context with Windows");
            Equal("Жду аппрув.", combined.Apply("жду аппурв", defaults, true, true), "typo with Windows");
            foreach (string title in new[] { "Пайтон", "Пайтоне", "Госам", "Жизово", "Вотсапе", "Пингану", "Разбан", "Хеллоу" })
            {
                Equal(title, combined.Apply(title, options, true, true), "title term " + title);
                Equal(title + " ", combined.Apply(title + " ", options, false, true), "live title term " + title);
            }
            foreach (string text in new[] { "Press any key.", "Нажми next.", "Расширение exe." })
                Equal(text, combined.Apply(text, defaults, true, true), "English before period " + text);
        }

        private static PersonalReplacements Personal(string text)
        {
            PersonalReplacements pairs;
            string error;
            bool valid = PersonalReplacements.TryParse(text, out pairs, out error);
            Equal(true, valid, "parse pairs " + error);
            return pairs;
        }

        private static void PersonalChecks()
        {
            foreach (string invalid in new[] { "нет пары", "а=два", "два=а", "апрв=аппрув=лишнее",
                "пара=пара", "аа=бб\nАА=вв", "аа=бб\nбб=вв", "бб=вв\nаа=бб", "аа=бб\rбб=аа",
                "аа=два слова", "ok=ок", "аа=слово|ключ", "аа=123", "аа=" + new string('я', 41) })
            {
                PersonalReplacements result;
                string error;
                Equal(false, PersonalReplacements.TryParse(invalid, out result, out error), "reject " + invalid);
                Equal(true, !String.IsNullOrEmpty(error), "explain invalid pair");
                Equal("", result.Text, "no partial application");
            }
            var options = new Settings { Capitals = false, Punctuation = false, Windows = false,
                Replacements = Personal(" апрв=Аппрув \r\n\nапрф = аппрув\nпревет=салют\nдз=домашка\nстл=стиль\nйо=ёж") };
            string expected = "аппрув Аппрув АППРУВ салют домашка ёж";
            string input = "апрв Апрв АПРФ превет дз йо";
            Equal(expected, engine.Apply(input, options, true, true), "personal case and built-in priority");
            Typing(input, expected, options);
            Equal(expected, engine.Apply(expected, options, true, true), "stable results");
            Typing("он стл", "он стиль", options);
            Equal("он стиль", engine.Apply("он стл", options, true, true), "personal before context");
            Equal("апрв ", engine.Apply("апрв ", options, false, false), "partial first word");
            Equal(true, Edit.Difference("апрв ", engine.Apply("апрв ", options, false, true)) != null, "applicable pair");
            foreach (string text in new[] { "апРв", "апрв_тест", "@апрв", "апрв.рф", "https://пример.рф/апрв",
                "апрв2", "путь/апрв", "`апрв`", "ключ=апрв" })
            {
                Equal(text, engine.Apply(text, options, true, true), "protected pair " + text);
                Equal(text + " ", engine.Apply(text + " ", options, false, true), "protected pair live " + text);
            }
            var copy = options.Copy();
            options.Replacements = Personal("здарова=превет");
            Equal("превет", engine.Apply("здарова", options, true, true), "personal target instead of default");
            Equal("превет", engine.Apply("превет", options, true, true), "do not re-correct target");
            Equal("салют", engine.Apply("превет", copy, true, true), "snapshot keeps its list");
            copy.Exceptions = "Апрв, домашка";
            Typing("апрв дз апрф", "апрв дз аппрув", copy);
            copy.Spelling = false;
            Typing(input, input, copy);
            Equal(input, engine.Apply(input, copy, true, true), "personal disabled");
            copy.Spelling = true;
            copy.Capitals = copy.Punctuation = true;
            Equal("Аппрув.", engine.Apply("апрф", copy, true, true), "personal and sentence rules");
            using (var memory = new UndoMemory())
            {
                var before = new Snapshot("апрф ", true, 5, "native");
                string text = engine.Apply(before.Text, copy, false, true);
                var after = new Snapshot(text, true, text.Length, "native");
                memory.Confirmed(before, after, memory.Pair(before.Text, text), 100);
                Equal(true, memory.Observe(before, 200), "learn personal undo");
                Equal(before.Text, memory.PreserveWord(before.Text, text), "remember personal undo");
                Equal("Аппрув.", engine.Apply("апрф", copy, true, true), "undo leaves manual action available");
            }
            string file = Path.GetTempFileName();
            try
            {
                File.WriteAllText(file, "spelling=True", Encoding.UTF8);
                Equal("", Preferences.Load(file).Replacements.Text, "legacy settings");
                Preferences.Save(copy, file);
                var loaded = Preferences.Load(file);
                Equal(copy.Replacements.Text, loaded.Replacements.Text, "personal round trip");
                Equal("Аппрув.", engine.Apply("апрф", loaded, true, true), "loaded pairs");
                Equal(true, loaded.ProtectedWord("апрв"), "exclusions preserved");
                loaded.Replacements = Personal("  \r\n ");
                Preferences.Save(loaded, file);
                Equal("", Preferences.Load(file).Replacements.Text, "cleared pairs");
                File.WriteAllText(file, "replacements=аа=бб|бб=аа\r\nlayout=False", Encoding.UTF8);
                loaded = Preferences.Load(file);
                Equal("", loaded.Replacements.Text, "discard corrupt pairs");
                Equal(false, loaded.Layout, "other settings still read");
            }
            finally { File.Delete(file); }
        }

        private static void RenderPersonal()
        {
            var sample = new Settings { Replacements = Personal("апрв=аппрув\nдз=домашка") };
            var dialog = new Exclusions(sample);
            Layout(dialog);
            ((TabControl)dialog.Controls[0]).SelectedIndex = 1;
            Render(dialog, "PersonalReplacements");
        }
    }
}
