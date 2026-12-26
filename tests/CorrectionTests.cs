using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;

namespace Pravka
{
    internal static partial class Tests
    {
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

        private static void Typing(string input, string expected, Settings options, Corrector corrector = null)
        {
            if (corrector == null) corrector = engine;
            string typed = "";
            foreach (string part in input.Split(' '))
                typed = corrector.Apply(typed + part + " ", options, false, true);
            Equal(expected + " ", typed, "word by word: " + input);
        }

        private static void Context()
        {
            Live("сел на стл ", "Сел на стул ");
            Live("Сели за стл ", "Сели за стол ");
            Live("Она присела на стл!", "Она присела на стул!");
            Live("Он стл ", "Он стал ");
            Live("ОН СТЛ ", "ОН СТАЛ ");
            Live("Он СТЛ ", "Он СТЛ ");
            Live("Он стЛ ", "Он стЛ ");
            Live("Сядь\u00a0на\u00a0стл,", "Сядь\u00a0на\u00a0стул,");
            Live("Нашёл стл ", "Нашёл стл ");
            Live("Поставил на стл ", "Поставил на стл ");
            Live("Он стл.рф ", "Он стл.рф ");
            Live("Он стл_2 ", "Он стл_2 ");
            Live("Он, стл ", "Он, стл ");
            Live("Он стл потом ", "Он стл потом ");
            Live("По приезду ", "По приезду ");
            Live("По приезду домой ", "По приезде домой ");
            Live("ПО ПРИЕЗДУ В ", "ПО ПРИЕЗДЕ В ");
            Live("Судя по приезду в ", "Судя по приезду в ");
            Live("Ихний дом ", "Их дом ");
            Live("Слово ихний ", "Слово ихний ");
            Live("Нужно учится ", "Нужно учиться ");
            Live("ХОЧУ ВСТРЕТИТСЯ ", "ХОЧУ ВСТРЕТИТЬСЯ ");
            Live("Она учится ", "Она учится ");
            Live("Он хочет учиться ", "Он хочет учиться ");
            Live("Пора, учится ", "Пора, учится ");
            Full("да он стл лучше. он сел на стл", "Да, он стал лучше. Он сел на стул.");
            Full("я хочу что бы он стл лучше", "Я хочу, чтобы он стал лучше.");
            Full("хочу, что бы\u00a0он стл лучше", "Хочу, чтобы\u00a0он стал лучше.");
            Full("по приезду в город я увидел ихний дом", "По приезде в город я увидел их дом.");
            Full("я хочу научится плавать", "Я хочу научиться плавать.");
            Typing("да он стл лучше", "Да, он стал лучше", defaults);
            Typing("я хочу что бы он стл лучше", "Я хочу, чтобы он стал лучше", defaults);
            Typing("он сел на стл", "Он сел на стул", defaults);
            Typing("они сели за стл", "Они сели за стол", defaults);
            Typing("по приезду домой позвони", "По приезде домой позвони", defaults);
            Typing("ихний дом", "Их дом", defaults);
            Typing("пора вернутся домой", "Пора вернуться домой", defaults);
            Live("дорабоать ", "Доработать ");
            Live("Нужно дорабоать ", "Нужно доработать ");
            Live("Нужно Дорабоать!", "Нужно Доработать!");
            Live("ДОРАБОАТЬ ", "ДОРАБОТАТЬ ");
            Live("Нужно дорабоать\u00a0", "Нужно доработать\u00a0");
            Live("Метка дорабоать_1 ", "Метка дорабоать_1 ");
            Live("Открой дорабоать.рф ", "Открой дорабоать.рф ");
            Live("Нужно дорабоать.", "Нужно доработать.");
            Live("Так же хотелось ", "Так же хотелось ");
            Live("Так же хотелось бы ", "Также хотелось бы ");
            Live("ТАК ЖЕ ХОТЕЛОСЬ БЫ ", "ТАКЖЕ ХОТЕЛОСЬ БЫ ");
            Live("Сделай так же ", "Сделай так же ");
            Live("Так же хорошо ", "Так же хорошо ");
            Live("В течении рабочего дня ", "В течение рабочего дня ");
            Live("В течении реки ", "В течении реки ");
            Live("В течении ", "В течении ");
            Live("В\u00a0течении\u00a0дня ", "В\u00a0течение\u00a0дня ");
            Live("В ТЕЧЕНИИ НЕДЕЛИ ", "В ТЕЧЕНИЕ НЕДЕЛИ ");
            Live("В течении\nдня ", "В течении\nДня ");
            Live("Спасибо зато что ", "Спасибо за то, что ");
            Live("Я устал зато ", "Я устал, зато ");
            Live("Я имел ввиду ", "Я имел в виду ");
            Live("Ввиду обстоятельств ", "Ввиду обстоятельств ");
            Live("За ранее спасибо ", "Заранее спасибо ");
            Live("За ранее выполненную ", "За ранее выполненную ");
            Live("Чтобы я ни делал ", "Что бы я ни делал ");
            Live("Чтобы он не опоздал ", "Чтобы он не опоздал ");
            Live("Что бы выбрать ", "Что бы выбрать ");
            Live("Это в течении дня было ", "Это в течении дня было ");
            Live("В течении дня.рф ", "В течении дня.рф ");
            Live("В течении, дня ", "В течении, дня ");
            Live("Давай в течении дня ", "Давай в течение дня ");
            Full("так же хотелось бы дорабоать проект", "Также хотелось бы доработать проект.");
            Full("я хочу что бы ты пришёл", "Я хочу, чтобы ты пришёл.");
            Full("хочу, что бы ты пришёл", "Хочу, чтобы ты пришёл.");
            Full("спасибо зато что помог", "Спасибо за то, что помог.");
            Full("чтобы ни случилось, я рядом", "Что бы ни случилось, я рядом.");
            Full("ответь в течении недели", "Ответь в течение недели.");
            Full("я имел ввиду другое", "Я имел в виду другое.");
            Typing("так же хотелось бы дорабоать проект", "Также хотелось бы доработать проект", defaults);
            Typing("я хочу что бы ты пришёл", "Я хочу, чтобы ты пришёл", defaults);
            Typing("важно что бы мы успели", "Важно, чтобы мы успели", defaults);
            Typing("спасибо зато что помог", "Спасибо за то, что помог", defaults);
            Typing("он ответил в течении дня", "Он ответил в течение дня", defaults);
            Typing("чтобы я ни делал", "Что бы я ни делал", defaults);
            var options = new Settings { Capitals = false, Punctuation = false };
            Equal("он стал ", engine.Apply("он стл ", options, false, true), "context without capitals");
            Equal("он стл ", engine.Apply("он стл ", options, false, false), "partial subject");
            Equal("по приезду домой ", engine.Apply("по приезду домой ", options, false, false), "partial arrival");
            Equal("спасибо за то что ", engine.Apply("спасибо зато что ", options, false, true), "optional comma");
            Equal("хочу, чтобы ты ", engine.Apply("хочу, что бы ты ", options, false, true), "keep existing comma");
            Equal("хочу чтобы ты ", engine.Apply("хочу что бы ты ", options, false, true), "no added comma");
            Equal("так же хотелось бы ", engine.Apply("так же хотелось бы ", options, false, false), "cut off");
            options.Exceptions = "течении, дорабоать";
            Equal("в течении дня дорабоать", engine.Apply("в течении дня дорабоать", options, true, true), "exceptions");
            options.Exceptions = "стл, учится, дом, приезду";
            const string protectedText = "он стл. сел на стл. нужно учится. ихний дом. по приезду в город";
            Equal(protectedText, engine.Apply(protectedText, options, true, true), "context exclusions");
            options.Exceptions = "на";
            Equal("сел на стл ", engine.Apply("сел на стл ", options, false, true), "excluded middle word");
            options.Exceptions = "";
            options.Spelling = false;
            Equal(protectedText, engine.Apply(protectedText, options, true, true), "context disabled");
            Equal("в течении дня дорабоать", engine.Apply("в течении дня дорабоать", options, true, true), "disabled");
        }

        private static void ReflexiveEndings()
        {
            Live("Можно подключится ", "Можно подключиться ");
            Live("Нам нужно созвонится ", "Нам нужно созвониться ");
            Live("Хотелось бы встретится ", "Хотелось бы встретиться ");
            Live("Я не могу договорится ", "Я не могу договориться ");
            Live("Нельзя ошибится!", "Нельзя ошибиться!");
            Live("Смогу вовремя вернутся ", "Смогу вовремя вернуться ");
            Live("Он может изменится ", "Он может измениться ");
            Live("Будем готовится ", "Будем готовиться ");
            Live("ХОЧУ УБЕДИТСЯ ", "ХОЧУ УБЕДИТЬСЯ ");
            Live("Мне нравиться ", "Мне нравится ");
            Live("МНЕ\u00a0ОЧЕНЬ\u00a0НРАВИТЬСЯ!", "МНЕ\u00a0ОЧЕНЬ\u00a0НРАВИТСЯ!");
            Live("Тебе это понравиться ", "Тебе это понравится ");
            Live("Это мне не нравиться ", "Это мне не нравится ");
            Live("У нас всё получиться ", "У нас всё получится ");
            Live("Всё обязательно получиться ", "Всё обязательно получится ");
            Live("Они скоро вернуться ", "Они скоро вернутся ");
            Live("Она хорошо учиться ", "Она хорошо учится ");
            Live("Она не учиться.", "Она не учится.");
            Live("Он учиться ", "Он учиться ");
            Live("Он учиться.", "Он учится.");
            Live("Он учиться  ", "Он учится. ");
            Live("Он учиться в школе ", "Он учится в школе ");
            Full("он учиться", "Он учится.");
            Full("я хочу убедится. мне нравиться результат", "Я хочу убедиться. Мне нравится результат.");
            Full("у меня не получиться вернуться", "У меня не получится вернуться.");
            Full("нам надо срочно созвонится", "Нам надо срочно созвониться.");
            Full("он учиться в университете", "Он учится в университете.");
            Full("мне нравиться учится", "Мне нравится учиться.");
            Full("мне нравится учится", "Мне нравится учиться.");
            Full("мне очень нравиться учиться", "Мне очень нравится учиться.");
            Full("они не вернуться", "Они не вернутся.");
            Full("так же хотелось бы встретится", "Также хотелось бы встретиться.");
            Typing("так же хотелось бы встретится", "Также хотелось бы встретиться", defaults);
            Full("так же хотелосьбы встретится", "Также хотелось бы встретиться.");
            Typing("так же хотелосьбы встретится", "Также хотелось бы встретиться", defaults);
            Full("хотелбы научится", "Хотел бы научиться.");
            Full("хотелосьбы встретиться", "Хотелось бы встретиться.");
            Full("я хотелбы знать, когда он вернётся", "Я хотел бы знать, когда он вернётся.");
            Typing("мне нравиться учится", "Мне нравится учиться", defaults);
            Typing("мы решили созвонится", "Мы решили созвониться", defaults);
            Typing("она учиться на курсах", "Она учится на курсах", defaults);
            Typing("мне это очень нравиться", "Мне это очень нравится", defaults);
            Typing("нам нужно срочно подключится", "Нам нужно срочно подключиться", defaults);
            Typing("я буду учится", "Я буду учиться", defaults);
            Typing("они скоро вернуться", "Они скоро вернутся", defaults);

            foreach (string input in new[] { "Мне нравится учиться", "Он учиться хочет", "Он учиться приехал",
                "Я хочу ему нравиться", "Я хочу всем понравиться", "У меня должно получиться",
                "Не может у меня получиться", "Мы должны все вернуться", "Они вернутся завтра",
                "Может, получится", "Она боится", "Буду вернутся", "Он вернётся", "Они учатся",
                "Он может не учиться", "Мне нужно нравиться", "Трудно учиться", "Надо постараться",
                "Он не учиться пришёл, а работать", "Она не лечиться приехала", "Они не вернуться решили, а остаться" })
            {
                Typing(input, input, defaults);
                Full(input, input + ".");
            }
            Live("Может получится ", "Может получится ");
            Live("Можно, подключится ", "Можно, подключится ");
            Live("Можно подКлючится ", "Можно подКлючится ");
            Live("Мне нравиться.рф ", "Мне нравиться.рф ");
            Live("Метка `мне нравиться ", "Метка `мне нравиться ");
            Live("Можно подключится_2 ", "Можно подключится_2 ");
            var options = new Settings { Capitals = false, Punctuation = false };
            Equal("мне нравиться ", engine.Apply("мне нравиться ", options, false, false), "cut off dative");
            Equal("мне нравится ", engine.Apply("мне нравиться ", options, false, true), "optional capitals");
            Equal("он учиться  ", engine.Apply("он учиться  ", options, false, true), "no double-space ending");
            options.Exceptions = "подключится, мне, всё, школе";
            const string sample = "можно подключится. мне нравиться. у нас всё получиться. он учиться в школе";
            Equal(sample, engine.Apply(sample, options, true, true), "reflexive context exceptions");
            options.Exceptions = "";
            options.Spelling = false;
            Equal(sample, engine.Apply(sample, options, true, true), "reflexive rules disabled");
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
                Typing(input, phrase, options);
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
                        Equal(parts[0], engine.Apply(word, options, true, true), "manual " + word);
                        Equal(parts[0] + " ", engine.Apply(word + " ", options, false, true), word);
                        Equal(true, Edit.Difference(word + " ", parts[0] + " ") != null, "applicable " + word);
                        count++;
                    }
                }
            }
            Console.WriteLine("Built-in replacements: " + count);
            Console.WriteLine("Partial phrase variants: " + variants);
        }
    }
}
