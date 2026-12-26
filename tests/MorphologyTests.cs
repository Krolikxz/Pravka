using System;
using System.Diagnostics;
using System.Linq;
using System.Windows.Forms;

namespace Pravka
{
    internal static partial class Tests
    {
        private static void MorphFieldChecks(TextBoxBase box, NativeField field)
        {
            string[] input = { "Можно зарегистрируется ", "Приложения обновиться  ", "Ученики учиться.",
                "В течении двух недель ", "При повторном доборе ", "Школьная пора заканчивается ",
                "Они работает.", "Новая проект  ", "Согласно нового договора.", "Оплаты не требуется." };
            string[] expected = { "Можно зарегистрироваться ", "Приложения обновятся. ", "Ученики учатся.",
                "В течение двух недель ", "При повторном доборе ", "Школьная пора заканчивается ",
                "Они работают.", "Новый проект. ", "Согласно новому договору.", "Оплаты не требуется." };
            for (int i = 0; i < input.Length; i++)
            {
                string label = box.GetType().Name + " " + input[i];
                box.Text = input[i];
                box.Select(box.TextLength, 0);
                var before = field.Read();
                var edit = Edit.Difference(before.Text, engine.Apply(before.Text, defaults, false, before.AtStart));
                if (input[i] == expected[i])
                {
                    Equal(null, edit, "no replacement " + label);
                    continue;
                }
                Equal(true, edit != null, "pending replacement " + label);
                if (edit == null) continue;
                Equal(true, field.Replace(before, edit), "apply " + label);
                Equal(true, before.Confirms(field.Read(), edit), "caret after " + label);
                Equal(expected[i], box.Text, "result " + label);
                box.Undo();
                Equal(input[i], box.Text, "undo " + label);
            }
        }

        private static void Reading(string word, string lemma, params string[] features)
        {
            Equal(true, Morphology.Analyze(word).Any(r => r.Lemma == lemma && features.All(r.Has)),
                "morphology " + word + " -> " + lemma + " " + String.Join(" ", features));
        }

        private static void MorphologyChecks()
        {
            var watch = Stopwatch.StartNew();
            Equal(true, Morphology.Available, "embedded dictionary");
            Console.WriteLine("Morphology load: {0} ms", watch.ElapsedMilliseconds);
            Reading("СТАЛИ", "стать", "VERB", "perf", "past", "plur");
            Reading("стали", "сталь", "NOUN", "femn", "sing", "datv");
            Equal(false, Morphology.Analyze("стали").Any(r => r.Has("VERB") && r.Has("gent")), "separate homonyms");
            var steel = Morphology.Analyze("стали");
            Equal(steel.Single(r => r.Has("VERB")), MorphContext.Preferred(steel, "Мы", null), "мы стали");
            Equal(steel.Single(r => r.Has("gent")), MorphContext.Preferred(steel, "из", null), "из стали");
            Equal(steel.Single(r => r.Has("gent")), MorphContext.Preferred(steel, "прочной", "из"), "из прочной стали");
            Equal(steel.Single(r => r.Has("loct")), MorphContext.Preferred(steel, "о", null), "о стали");
            Equal(null, MorphContext.Preferred(steel, "в", null), "more than one possible case");
            Equal(null, MorphContext.Preferred(steel, null, null), "no context");
            Reading("ребенок", "ребёнок", "NOUN", "anim", "nomn");
            Reading("дети", "ребёнок", "plur", "nomn");
            Reading("учащиеся", "учиться", "PRTF", "plur");
            Reading("читая", "читать", "GRND", "pres");
            Reading("прочитан", "прочитать", "PRTS", "pssv");
            Reading("позднего", "поздний", "ADJF", "gent");
            Reading("получше", "хороший", "COMP");
            Reading("наилучший", "хороший", "ADJF", "Supr");
            Reading("неслышим", "неслышимый", "ADJS", "masc");
            Reading("обновиться", "обновиться", "INFN", "perf");
            Reading("идёт", "идти", "VERB", "3per", "pres");
            Reading("двух", "два", "NUMR", "gent");
            Reading("ему", "он", "NPRO", "datv");
            Reading("Москве", "москва", "Geox", "loct");
            Reading("Александра", "александр", "Name", "gent");
            Reading("при", "при", "PREP");
            Reading("быстро", "быстро", "ADVB");
            Equal(true, Morphology.Analyze("все").Any(r => r.Form == "все"), "exact e");
            Equal(true, Morphology.Analyze("все").Any(r => r.Form == "всё"), "ambiguous yo");
            Equal(false, Morphology.Analyze("всё").Any(r => r.Form == "все"), "preserve explicit yo");
            foreach (string input in new[] { null, "", "жжжжжщщщ", "привeт", new string('е', 10000) })
                Equal(0, Morphology.Analyze(input).Length, "no invented readings");

            foreach (string phrase in new[] {
                "При доборе сотрудников", "Говорим о повторном доборе", "Партия закончилась патом",
                "При объявленном доборе", "Партия закончилась неожиданным патом", "Ветер не отвеет мякину",
                "Школьная пора заканчивается", "Летняя пора начнётся", "Пора заканчивается",
                "Они сегодня вернуться не могут", "Она уже лечиться начала", "У меня получиться должно",
                "Игра завершилась патом", "Ветер отвеет мякину", "Звук неслышим",
                "Увидел Александра Друзя", "Мой друг Толька пришёл", "В течении северной реки", "В течении последних месяца",
                "Время учиться", "Желание встретиться", "Решение созвониться", "Дети учиться хотят",
                "Ученики не учиться пришли", "Программа будет обновляться", "Дети боятся",
                "Система автоматически обновится", "Они собираются встретиться", "Завтра может получиться",
                "Может, встретятся", "Они уже вернулись", "Мы стали сильнее", "Из стали делают ножи",
                "Буду зарегистрируется", "Можно жжжжжтся", "Я учиться", "Он мне нравится" })
            {
                Typing(phrase, phrase, defaults);
                Full(phrase, phrase + ".");
            }
            Live("При повторном доборе ", "При повторном доборе ");
            Live("Партия закончилась патом ", "Партия закончилась патом ");
            Live("Я напишу патом ", "Я напишу потом ");
            Live("Мой отвеет ", "Мой ответ ");
            Live("Мы неслышим ", "Мы не слышим ");
            Full("доборе утро", "Доброе утро.");
            Full("в течении следующего месяца", "В течение следующего месяца.");
            Full("в течении двух недель", "В течение двух недель.");
            Typing("в течении последних дней", "В течение последних дней", defaults);
            Live("В течении трёх лет ", "В течение трёх лет ");
            Live("В течении квартала ", "В течение квартала ");
            Typing("Нам пора вернутся", "Нам пора вернуться", defaults);
            Full("Пора готовится", "Пора готовиться.");
            Full("Я хачу учится", "Я хочу учиться.");
            Full("Можнно обновится", "Можно обновиться.");
            Typing("У меня получиться сделать задание", "У меня получится сделать задание", defaults);
            Full("У меня получиться сделать задание", "У меня получится сделать задание.");
            Typing("можно зарегистрируется", "Можно зарегистрироваться", defaults);
            Full("они пытаются договорится", "Они пытаются договориться.");
            Full("ей не нужно боится", "Ей не нужно бояться.");
            Typing("он собирается запишется", "Он собирается записаться", defaults);
            Live("БудеМ смеется ", "БудеМ смеется ");
            Live("Будем смеется ", "Будем смеяться ");
            Live("МОЖНО\u00a0ЗАРЕГИСТРИРУЕТСЯ ", "МОЖНО\u00a0ЗАРЕГИСТРИРОВАТЬСЯ ");
            Live("Можно Боится ", "Можно Бояться ");
            Live("Ученики учиться ", "Ученики учиться ");
            Live("Ученики учиться.", "Ученики учатся.");
            Live("Приложения обновиться  ", "Приложения обновятся. ");
            Full("программа обновиться", "Программа обновится.");
            Full("дети бояться", "Дети боятся.");
            Full("он вернуться", "Он вернётся.");
            Full("они встретиться", "Они встретятся.");
            Full("Система автоматически обновиться", "Система автоматически обновится.");
            Full("Он учиться хочет. Дети уже учиться", "Он учиться хочет. Дети уже учатся.");
            Full("`можно зарегистрируется`", "`можно зарегистрируется`");
            Live("Файл обновиться_2 ", "Файл обновиться_2 ");

            foreach (var example in new[] {
                new[] { "Процесс должен заверщится.", "Процесс должен завершиться." },
                new[] { "Сборка должна скоро заверщится.", "Сборка должна скоро завершиться." },
                new[] { "Можнно заверщится.", "Можно завершиться." },
                new[] { "Процес заверщиться.", "Процесс завершится." },
                new[] { "Сзовон завтра состояться.", "Созвон завтра состоится." },
                new[] { "Автотсет заверщиться.", "Автотест завершится." },
                new[] { "Автотесты скоро запуститься.", "Автотесты скоро запустятся." },
                new[] { "Деплой завершиться.", "Деплой завершится." },
                new[] { "Бэкапы завершиться.", "Бэкапы завершатся." },
                new[] { "Вебинары начаться.", "Вебинары начнутся." },
                new[] { "Созвон обязательно состояться.", "Созвон обязательно состоится." },
                new[] { "Сессия скоро начаться.", "Сессия скоро начнётся." },
                new[] { "Программа запуститься.", "Программа запустится." },
                new[] { "Нужно находитса в классе.", "Нужно находиться в классе." },
                new[] { "Нужно быстро запустится.", "Нужно быстро запуститься." },
                new[] { "Автотесты запуститься должны.", "Автотесты запуститься должны." },
                new[] { "Время учиться.", "Время учиться." },
                new[] { "Нам нужно запуститься.", "Нам нужно запуститься." } })
            {
                Typing(example[0], example[1], defaults);
                Full(example[0], example[1]);
            }
            Live("Автотесты запуститься ", "Автотесты запуститься ");
            Live("ДЕПЛОЙ ЗАВЕРЩИТЬСЯ  ", "ДЕПЛОЙ ЗАВЕРШИТСЯ. ");
            Live("Должен\u00a0заверщится ", "Должен\u00a0завершиться ");
            Live("Будет запустится ", "Будет запустится ");
            Live("Созвон учиться.", "Созвон учиться.");
            Live("Созвона завершиться.", "Созвона завершиться.");
            Live("Скрипт запуститься_2 ", "Скрипт запуститься_2 ");
            Full("`автотсет заверщиться`", "`автотсет заверщиться`");
            var settings = new Settings { Capitals = false, Punctuation = false, Windows = false };
            foreach (string uncertain in new[] { "надеюсь скоро запустится сервер", "я надеюсь скоро закончится дождь",
                "надеюсь скоро начнётся урок", "я надеюсь скоро запустятся тесты", "надеюсь запустится сервер",
                "надеюсь скоро встретиться", "мы надеемся, что проверка завершится", "я решил скоро начнётся дождь" })
            {
                Typing(uncertain, uncertain, settings);
                Equal(uncertain, engine.Apply(uncertain, settings, true, true), "ambiguous governor " + uncertain);
            }
            Equal("автотесты запуститься.", engine.Apply("автотесты запуститься.", settings, false, false),
                "cropped event subject");
            settings.Exceptions = "автотесты, заверщится";
            const string protectedEvents = "автотесты запуститься. процесс должен заверщится";
            Equal(protectedEvents, engine.Apply(protectedEvents, settings, true, true), "event exceptions");
            settings.Exceptions = "";
            Equal("ученики учиться.", engine.Apply("ученики учиться.", settings, false, false), "cropped subject");
            Equal("ученики учатся.", engine.Apply("ученики учиться.", settings, false, true), "uncropped subject");
            const string sample = "можно зарегистрируется. дети учиться. в течении двух недель";
            settings.Exceptions = "зарегистрируется, дети, двух";
            Equal(sample, engine.Apply(sample, settings, true, true), "excluded words in dictionary rules");
            settings.Exceptions = "";
            settings.Spelling = false;
            Equal(protectedEvents, engine.Apply(protectedEvents, settings, true, true), "event rules off");
            Equal(sample, engine.Apply(sample, settings, true, true), "dictionary rules off");
        }
    }
}
