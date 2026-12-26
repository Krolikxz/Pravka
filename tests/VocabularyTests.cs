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
            TechnicalRanges();
            VocabularyPunctuation();
            PersonalAgreement();
            foreach (var pair in new[] {
                new[] { "давайтогда выпустимверсию", "Давай тогда выпустим версию" },
                new[] { "давай тогдавыпустим версию", "Давай тогда выпустим версию" },
                new[] { "давайтеперь обноивм картупроекта", "Давай теперь обновим карту проекта" },
                new[] { "дваай дороботаем синтаксическийанализ", "Давай доработаем синтаксический анализ" },
                new[] { "хотелосьбы расширить личныйсловарь", "Хотелось бы расширить личный словарь" },
                new[] { "так же хотелосьбы обновить словарь", "Также хотелось бы обновить словарь" },
                new[] { "так же хотелбы проверить файл", "Также хотел бы проверить файл" },
                new[] { "я так же хотелбы помочь", "Я так же хотел бы помочь" },
                new[] { "давай наплоним фалй новымисловами", "Давай наполним файл новыми словами" },
                new[] { "провреим слова исловосочетания", "Проверим слова и словосочетания" },
                new[] { "напиши другимисловами", "Напиши другими словами" },
                new[] { "впереписке сомной", "В переписке со мной" },
                new[] { "замнеы хранятся тольколокально", "Замены хранятся только локально" },
                new[] { "настройки вотдельном файле", "Настройки в отдельном файле" },
                new[] { "всеправильно ответили", "Все правильно ответили" },
                new[] { "всёправильно работает", "Всё правильно работает" },
                new[] { "сделай так же", "Сделай так же" },
                new[] { "седлай коня", "Седлай коня" },
                new[] { "это видно по налёту", "Это видно по налёту" },
                new[] { "заверщай работу после аппурва", "Завершай работу после аппрува" },
                new[] { "мы получили аппурвы и заверщаем проверку", "Мы получили аппрувы и завершаем проверку" },
                new[] { "зааппурвь коммти передсозвоном", "Зааппрувь коммит перед созвоном" },
                new[] { "заапурвь коммти", "Заапрувь коммит" },
                new[] { "мы получили аппурв на запуск автотсетов", "Мы получили аппрув на запуск автотестов" },
                new[] { "не заверщай процесс безаппрува", "Не завершай процесс без аппрува" },
                new[] { "линвистка занимается линвистикой", "Лингвистка занимается лингвистикой" },
                new[] { "я оставил решебинк вобщаге", "Я оставил решебник в общаге" },
                new[] { "я забыл зачётку насеминаре", "Я забыл зачётку на семинаре" },
                new[] { "пора идти напересдачу", "Пора идти на пересдачу" },
                new[] { "скинь сркины вчатик", "Скинь скрины в чатик" },
                new[] { "в общаге после пар", "В общаге после пар" },
                new[] { "я общаюсь с лингвисткой", "Я общаюсь с лингвисткой" },
                new[] { "с новым апрувом и аппрувом", "С новым апрувом и аппрувом" },
                new[] { "хочу аппрву на коммти", "Хочу аппрув на коммит" },
                new[] { "линвистика и морфолгия", "Лингвистика и морфология" },
                new[] { "домакша у преопда", "Домашка у препода" },
                new[] { "чкени скрнишот вличке", "Чекни скриншот в личке" },
                new[] { "я насозвоне", "Я на созвоне" },
                new[] { "это было наизи", "Это было на изи" },
                new[] { "безрофла мне покайфу", "Без рофла мне по кайфу" },
                new[] { "не завещай процесс", "Не завершай процесс" },
                new[] { "не завещай процес", "Не завершай процесс" },
                new[] { "заверщай прцесс", "Завершай процесс" },
                new[] { "завещайте сборрку", "Завершайте сборку" },
                new[] { "ЗАВЕЩАЙ ПРОЦЕСЫ", "ЗАВЕРШАЙ ПРОЦЕССЫ" },
                new[] { "завещайте сеанс", "Завершайте сеанс" },
                new[] { "ЗАВЕЩАЙ СБОРКУ", "ЗАВЕРШАЙ СБОРКУ" },
                new[] { "завещай дом сыну", "Завещай дом сыну" },
                new[] { "завещай установку музею", "Завещай установку музею" },
                new[] { "заверщай установку", "Завершай установку" },
                new[] { "не завещай программу", "Не завещай программу" },
                new[] { "апрув и аппрув", "Апрув и аппрув" },
                new[] { "лингвистка изучает лингвистику", "Лингвистка изучает лингвистику" } })
            {
                Typing(pair[0], pair[1], defaults);
                Full(pair[0], pair[1] + ".");
            }
            Full("как ты понялзадачу", "Как ты понял задачу?");
            Full("гдебудут храниться личныезамены", "Где будут храниться личные замены?");
            Full("чтоможно улучшить", "Что можно улучшить?");
            Full("что бы ты сделал?", "Что бы ты сделал?");
            Live("Давай\u00a0тогдавыпустим версию ", "Давай\u00a0тогда выпустим версию ");
            Live("ДАВАЙТЕПЕРЬ ПРОВЕРИМ ", "ДАВАЙ ТЕПЕРЬ ПРОВЕРИМ ");
            Live("Завещай ", "Завещай ");
            Live("Завещай\u00a0процесс!", "Завершай\u00a0процесс!");
            Live("Завещай, процесс ", "Завещай, процесс ");
            Live("Завещай\u00a0деполй!", "Завершай\u00a0деплой!");
            Live("Завещай процессор ", "Завещай процессор ");
            Live("Завещай @процесс ", "Завещай @процесс ");
            Live("Когда я получу аппрув я отправлю отчёт.", "Когда я получу аппрув, я отправлю отчёт.");
            Full("когда я закончу домашку я напишу тебе", "Когда я закончу домашку, я напишу тебе.");
            Full("если я получу аппрув мы сможем начать работу", "Если я получу аппрув, мы сможем начать работу.");
            Equal(null, SentenceSyntax.Explain("Когда я получу аппрувк я отправлю отчёт.", defaults).Suggestion,
                "unknown ending is not a noun");
            var options = new Settings { Capitals = false, Punctuation = false };
            foreach (string token in new[] { "апПрув", "АППРУВ", "аппрува", "лингвистика", "комит",
                "давайТогда", "проетке_тест", "@чтоты", "`личныезамены`", "https://пример.рф/вфайле",
                "завещай", "завещание", "завещаю", "аппурв_тест", "коммти2", "id-аппурв", "заверщай.рф",
                "https://пример.рф/аппурв", "#аппурв", "@линвистика", "файл=коммти", "аппурвAPI", "`заверщай аппурв`" })
            {
                Equal(token, engine.Apply(token, options, true, true), "unchanged " + token);
                Equal(token + " ", engine.Apply(token + " ", options, false, true), "unchanged live " + token);
            }
            options.Exceptions = "давайтогда";
            Typing("давайтогда проверим", "давайтогда проверим", options);
            Equal("давайтогда проверим", engine.Apply("давайтогда проверим", options, true, true), "excluded phrase start");
            options.Exceptions = "хотелосьбы";
            Typing("так же хотелосьбы", "так же хотелосьбы", options);
            foreach (string exception in new[] { "завещай", "процесс" })
            {
                options.Exceptions = exception;
                Equal("не завещай процесс", engine.Apply("не завещай процесс", options, true, true), "protected command");
                Typing("не завещай процесс", "не завещай процесс", options);
            }
            options.Exceptions = "процес";
            Typing("не завещай процес", "не завещай процес", options);
            options.Exceptions = "процесс";
            Typing("не завещай процес", "не завещай процесс", options);
            options.Exceptions = "";
            options.Spelling = false;
            Typing("заверщай и не завещай процесс", "заверщай и не завещай процесс", options);
            Equal(false, DomainLexicon.Accepts("парсинн"), "exact forms only");
            foreach (string typo in new[] { "автотсет", "решебинк", "учёткка", "автотести", "смерджт", "тегнутт" })
                Equal(false, DomainLexicon.Accepts(typo), "avoid accepting misspelling " + typo);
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

        private static void VocabularyPunctuation()
        {
            var options = new Settings { Replacements = Personal("апрв=аппрув") };
            const string phrase = "Если мы получим апрв я сообщу что мы можем продолжить работу.";
            const string fixedPhrase = "Если мы получим аппрув, я сообщу, что мы можем продолжить работу.";
            Typing(phrase, fixedPhrase, options);
            Equal(fixedPhrase, engine.Apply(phrase, options, true, true), "personal replacement and commas");
            foreach (string technical in new[] { "https://пример.рф/апрв...", "ключ=апрв?!", "`апрв`…" })
            {
                Equal(technical, engine.Apply(technical, options, false, true), "live technical suffix");
                Equal(technical, engine.Apply(technical, options, true, true), "technical suffix");
            }
            Equal(true, DomainLexicon.IsNoun("бэклоги"), "plural after г");
            Equal(false, DomainLexicon.IsNoun("бэклогы"), "invalid plural");
            foreach (var tail in new[] { "…", "… ", "...", "?!", "!!! " })
            {
                Equal(true, LiveCorrection.EndsWord("Жду аппурв" + tail), "trigger before " + tail);
                Full("Жду аппурв" + tail, "Жду аппрув" + tail);
                Live("Жду аппурв" + tail, "Жду аппрув" + tail);
                Live("Жду аппурв " + tail, "Жду аппрув" + tail);
                var input = "Жду апрв" + tail;
                var corrected = engine.Apply(input, options, false, true);
                Equal("Жду аппрув" + tail, corrected, "personal pair before " + tail);
                Equal(true, Edit.Difference(input, corrected) != null, "applicable before " + tail);
                using (var memory = new UndoMemory())
                {
                    var before = new Snapshot(input, true, input.Length, "native");
                    var after = new Snapshot(corrected, true, corrected.Length, "native");
                    string pair = memory.Pair(input, corrected);
                    Equal(true, pair != null, "isolated word before " + tail);
                    memory.Confirmed(before, after, pair, 100);
                    Equal(true, memory.Observe(before, 200), "undo before " + tail);
                    Equal(input, memory.PreserveWord(input, corrected), "keep cancelled personal change");
                    Equal("Жду апрв. ", memory.PreserveWord("Жду апрв  ",
                        engine.Apply("Жду апрв  ", options, false, true)), "punctuation after cancellation");
                    Equal(null, memory.Pair("Если ты придёшь я дам апрв" + tail,
                        "Если ты придёшь, я дам аппрув" + tail), "comma and word in one edit");
                }
            }
        }

        private static void TechnicalRanges()
        {
            var options = new Settings { Capitals = false, Punctuation = false, Windows = false,
                Replacements = Personal("апрв=аппрув") };
            foreach (string sample in new[] {
                "Git checkout ckjdj", "GIT CHECKOUT ckjdj", "git.exe checkout ckjdj", "$ git checkout ckjdj",
                @"PS C:\code> git checkout ckjdj", @"C:\dev>git checkout ckjdj", "> npm run апрв",
                "git add . && git checkout ckjdj", "python -m pip install ckjdj", "pip3 install ckjdj",
                "docker-compose run ckjdj", "git commit -m \"апрв. превет, затем ckjdj\"",
                "git commit -m “проетк. превет”", "const апрв = 2;", "if (апрв == 1) return ckjdj;",
                "name = \"длинное апрв имя\"", "введи команду git checkout ckjdj", "набери: npm install ckjdj",
                @"открой ""C:\Мои апрв документы\файл.txt""", @"открой «C:\Мои превет документы\файл.txt»",
                @"открой ""\\server\Мои ckjdj документы\файл""", "открой '/home/user/мои апрв файлы'",
                @"открой ""%USERPROFILE%\мои превет файлы""", @"открой ""C:\мои апрв",
                @"открой ""C:\мои превет документы"",апрв.рф" })
            {
                bool converted;
                Equal(sample, engine.Apply(sample, options, true, true, out converted), "protected range " + sample);
                Equal(false, converted, "no layout change in " + sample);
                Typing(sample, sample, options);
            }
            // A complete quoted argument may span several pasted lines.
            foreach (string newline in new[] { "\r\n", "\n", "\r" })
            {
                foreach (string quotes in new[] { "\"\"", "''", "«»", "“”", "„“" })
                {
                    string command = "git commit -m " + quotes[0] + "Заголовок." + newline +
                        "Превет, проетк. Одеть пальто." + newline + "Коллеги проверьте отчёт." + newline +
                        "апрв ckjdj." + quotes[1];
                    string input = command + newline + "Превет.";
                    string output = command + newline + "Привет.";
                    Equal(output, engine.Apply(input, options, true, true), "pasted command, then ordinary text");
                    var review = CorrectionReview.Create(engine, input, defaults);
                    foreach (var choice in review.Choices) choice.Selected = true;
                    Equal(output, review.Result(), "no advice in multiline command " + quotes);
                }
                string open = "git commit -m \"апрв" + newline;
                Equal(open + "аппрув", engine.Apply(open + "апрв", options, true, true), "unclosed argument stops at line");
            }
            foreach (var pair in new[] {
                new[] { "апрв и \"C:\\мои апрв папки\" апрв", "аппрув и \"C:\\мои апрв папки\" аппрув" },
                new[] { "открой «C:\\путь с апрв»,апрв", "открой «C:\\путь с апрв»,аппрув" },
                new[] { "git status. превет", "git status. привет" },
                new[] { "git diff — скинь апрв", "git diff — скинь аппрув" },
                new[] { "выполни Git checkout ckjdj, затем пришли апрв", "выполни Git checkout ckjdj, затем пришли аппрув" },
                new[] { "Git Bash и проетк", "Git Bash и проект" },
                new[] { "Python 3 и проетк", "Python 3 и проект" },
                new[] { "Docker Desktop и проетк", "Docker Desktop и проект" },
                new[] { "GitHub Actions одобрил коммти", "GitHub Actions одобрил коммит" },
                new[] { "перейди на https://пример.рф/апрв и напиши ckjdj", "перейди на https://пример.рф/апрв и напиши слово" } })
            {
                Equal(pair[1], engine.Apply(pair[0], options, true, true), "prose next to code " + pair[0]);
                Typing(pair[0], pair[1], options);
            }
            Equal("напиши \"это апрв тест\"@пример.рф, аппрув", engine.Apply(
                "напиши \"это апрв тест\"@пример.рф, апрв", options, true, true), "complete quoted email address");
            Equal("скажи \"это аппрув тест\"", engine.Apply("скажи \"это апрв тест\"", options, true, true),
                "ordinary quotation");
            Full("git status. превет", "git status. Привет.");
            Full("Открой «C:\\Мои превет документы» и проверь проетк", "Открой «C:\\Мои превет документы» и проверь проект.");
            Full("Git checkout ckjdj\r\nпревет", "Git checkout ckjdj\r\nПривет.");
            Full("Открой \"C:\\Мои превет\r\nпроетк", "Открой \"C:\\Мои превет\r\nПроект.");
            Live("git checkout ckjdj — ghbdtn ", "git checkout ckjdj — привет ");
        }

        private static void VocabularyWithWindows(Corrector combined)
        {
            var options = new Settings { Capitals = false, Punctuation = false };
            // Windows can drop a short word or suggest «чтобы» before the next space.
            Typing("чтоты думаешь?", "Что ты думаешь?", defaults, combined);
            Typing("рядомс файлом", "Рядом с файлом", defaults, combined);
            Typing("в перепискес тобой", "В переписке с тобой", defaults, combined);
            Typing("добавитьв словарь", "Добавить в словарь", defaults, combined);
            Typing("вавтономном режиме", "В автономном режиме", defaults, combined);
            Typing("написано нарусском языке", "Написано на русском языке", defaults, combined);
            foreach (string sample in new[] { @"Открой «C:\Мои автмообиль документы\файл.txt»",
                @"PS C:\dev> git checkout ckjdj", "npm run автмообиль", "const превет = 0;" })
            {
                Equal(sample, combined.Apply(sample, defaults, true, true), "protected with Windows " + sample);
                Equal(sample + " ", combined.Apply(sample + " ", defaults, false, true), "live with Windows " + sample);
            }
            foreach (string word in ("парсинг созвона созвоне созвон нейронку закоммить протестить форкнуть " +
                "хоткей разраб бэклог проджект стипуху курсача дипломке матане препод аппрув аппрувы " +
                "аппрувни домашку фидбэк фидбек лингвистика ахаха мемчик загугли хейтер рилсы " +
                "вайбовый тильт спавнится алерты кринжом чеклист " +
                "автотест автотестами раннеры свитчеру хендлер бандле редиректом неймингом роутинге " +
                "кодингу промтах учётку учёток лендингом коммитьте смерджим скриньте " +
                "магистрантка магистранткой информатичку решебник решебниками студиком целевики " +
                "практичек семинарке читзал линалом зачёток контролькой стипух повышенки дзшек " +
                "донатер донатят фармить руинит триггернул лагнуло войсиком эмодзик скринить " +
                "респектую разбань тегнуть заскринят скроллить зарепостили загуглят").Split())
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
            Equal("Автотесты скоро запустятся.", combined.Apply("автотесты скоро запуститься", defaults, true, true),
                "event predicate with Windows");
            Equal("Сборка должна завершиться.", combined.Apply("сборка должна заверщится", defaults, true, true),
                "verb typo and ending with Windows");
            Equal("Лингвистка занимается лингвистикой.", combined.Apply("линвистка занимается линвистикой",
                defaults, true, true), "distinguish the profession from the subject");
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
            PersonalContextChecks();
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

        private static void PersonalContextChecks()
        {
            var options = new Settings { Capitals = false, Punctuation = false, Windows = false,
                Replacements = Personal("апрув=аппрув\nпрц=процесс\nсозвоне=совещании\nстлл=стл\nнжн=нужно") };
            foreach (var example in new[] {
                new[] { "жду апрву", "жду аппрув" },
                new[] { "Апрву АПРВУ", "Аппрув АППРУВ" },
                new[] { "я насозвоне", "я на совещании" },
                new[] { "не завещай прц", "не завершай процесс" },
                new[] { "он стлл", "он стл" },
                new[] { "нжн учится", "нужно учиться" },
                new[] { "нжн заверщится", "нужно завершиться" },
                new[] { "прц заверщиться.", "процесс завершится." },
                new[] { "прц ключ=апрув @апрув", "процесс ключ=апрув @апрув" } })
            {
                Typing(example[0], example[1], options);
                Equal(example[1], engine.Apply(example[0], options, true, true), "combined " + example[0]);
                Equal(example[1], engine.Apply(example[1], options, true, true), "stable " + example[1]);
            }
            Equal("апрув готов ", engine.Apply("апрув готов ", options, false, true), "do not reapply earlier pair");
            Equal(false, LiveCorrection.EndsWord("апрув"), "wait for delimiter");
            Equal("апрув ", engine.Apply("апрув ", options, false, false), "partial input");
            options.Exceptions = "аппрув";
            Typing("жду апрву", "жду апрув", options);
            options.Exceptions = "апрув";
            Equal("жду апрув", engine.Apply("жду апрву", options, true, true), "protected intermediate word");
            options.Exceptions = "апрву";
            Typing("жду апрву", "жду апрву", options);
            options.Exceptions = "";
            options.Replacements = Personal("завершай=заканчивай");
            Typing("не завещай процесс", "не заканчивай процесс", options);
            Equal("не заканчивай процесс", engine.Apply("не завещай процесс", options, true, true),
                "context produces personal key");
            options.Replacements = Personal("процесс=скрипт\nавтотест=тест");
            Typing("процес заверщиться.", "скрипт завершится.", options);
            Equal("скрипт завершится.", engine.Apply("процес заверщиться.", options, true, true), "personal subject");
            Equal("тест запустится.", engine.Apply("автотсет запуститься.", options, true, true), "personal event");
            options.Replacements = Personal("завершиться=закончиться");
            Typing("должен заверщится", "должен закончиться", options);
            Equal("должен закончиться", engine.Apply("должен заверщится", options, true, true), "personal infinitive");
            options.Exceptions = "заверщится";
            Typing("должен заверщится", "должен заверщится", options);
        }

        private static void PersonalAgreement()
        {
            var options = new Settings { Windows = false,
                Replacements = Personal("работают=трудятся\nновый=свежий\nплану=графику") };
            foreach (var pair in new[] {
                new[] { "Они работает.", "Они трудятся." },
                new[] { "ОНИ РАБОТАЕТ.", "ОНИ ТРУДЯТСЯ." },
                new[] { "Новая проект.", "Свежий проект." },
                new[] { "Согласно плана.", "Согласно графику." } })
            {
                Typing(pair[0], pair[1], options);
                Equal(pair[1], engine.Apply(pair[0], options, true, true), "agreement and personal choice");
                Equal(pair[1], engine.Apply(pair[1], options, true, true), "stable after agreement");
                Equal(pair[1], SentenceSyntax.Explain(pair[0], options).Suggestion, "personal suggestion");
            }
            Equal("Они трудятся. Свежий проект.", engine.Apply("Они работает. Новая проект.", options, true, true),
                "separate sentences with personal choices");
            var earlier = new Settings { Replacements = Personal("новый=свежий") };
            Equal("Новый проект работает.", engine.Apply("Новый проект работают.", earlier, false, true),
                "leave earlier unmodified words alone");
            foreach (string exception in new[] { "работают", "трудятся" })
            {
                options.Exceptions = exception;
                Equal("Они работают.", engine.Apply("Они работает.", options, true, true), "protected personal pair");
            }
            options.Exceptions = "работает";
            Typing("Они работает.", "Они работает.", options);
            options.Exceptions = "";
            options.Syntax = false;
            Equal("Они работает.", engine.Apply("Они работает.", options, true, true), "agreement off");
            options.Syntax = true;
            options.Spelling = false;
            Equal("Они работает.", engine.Apply("Они работает.", options, true, true), "spelling off");
            Equal("Они работают.", SentenceSyntax.Explain("Они работает.", options).Suggestion,
                "personal dictionary off during analysis");
            options.Spelling = true;
            options.Replacements = Personal("работают=работает");
            Equal("Они работает.", engine.Apply("Они работают.", options, true, true),
                "respect personal target even when it conflicts with agreement");
            Equal(null, SentenceSyntax.Explain("Они работает.", options).Suggestion, "no reverse suggestion");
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
