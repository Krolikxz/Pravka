using System;
using System.Collections.Generic;
using System.Linq;

namespace Pravka
{
    internal static partial class Tests
    {
        private static void NoPunctuationHint(string text, Settings options)
        {
            var review = CorrectionReview.Create(engine, text, options);
            Equal(false, review.Choices.Any(c => c.Optional), "no punctuation advice " + text);
        }

        private static void CheckPunctuationHint(string text, string accepted)
        {
            Full(text, text);
            Typing(text, text, defaults);
            Equal(text, Preview(text, defaults), "no automatic punctuation advice " + text);
            NoPunctuationHint(accepted, defaults);
            NoPunctuationHint(text, new Settings { Punctuation = false });

            foreach (var options in new[] { defaults, new Settings { Spelling = false, Syntax = false } })
            {
                var review = CorrectionReview.Create(engine, text, options);
                var advice = review.Choices.Where(c => c.Optional).ToArray();
                Equal(text, review.Result(), "preserve unconfirmed punctuation " + text);
                Equal(1, advice.Length, "one choice for the whole phrase " + text);
                if (advice.Length != 1) continue;
                Equal(false, advice[0].Selected, "punctuation requires confirmation " + text);
                Equal(false, String.IsNullOrWhiteSpace(advice[0].Reason), "explain punctuation " + text);
                advice[0].Selected = true;
                Equal(accepted, review.Result(), "accept all required commas at once " + text);
                advice[0].Selected = false;
                Equal(text, review.Result(), "undo punctuation choice " + text);
                Equal(text, review.Original, "unchanged punctuation source " + text);
            }
        }

        private static void PunctuationHintProtection(string sample)
        {
            foreach (string prefix in new[] {
                "> Пример. " + sample, "## Пример. " + sample, "1. " + sample,
                "    " + sample, "\t" + sample, "echo Пример. " + sample,
                "Пример. **" + sample + "**", "Пример. _" + sample + "_",
                "«Пример. " + sample + " Конец.»", "Пример. " + sample + " // комментарий",
                "| Пример. " + sample + " |" })
                NoPunctuationHint(prefix, defaults);

            foreach (string newline in new[] { "\r\n", "\n", "\r" })
            {
                foreach (string block in new[] {
                    "> Пример.\n" + sample, "- Пример.\n  " + sample, "1. Пример.\n   " + sample,
                    sample + "\n===", sample + "\n---", "/*\n" + sample + "\n*/",
                    "<blockquote>\n" + sample + "\n</blockquote>",
                    "«Пример.\n" + sample + "\nКонец.»", "«https://example.org\n" + sample + "\nКонец.»",
                    "**Пример *выделения*.\n" + sample + "\nКонец.**",
                    "~~~md\n- Пример.\n" + sample + "\n~~~", "~~~\n" + sample + "\n~~~" })
                {
                    string protectedPart = block.Replace("\n", newline);
                    NoPunctuationHint(protectedPart, defaults);
                    string text = protectedPart + newline + newline + sample;
                    var suggestions = ReviewHints.Find(text, defaults).ToArray();
                    Equal(true, suggestions.Length == 1 && suggestions[0].Start >= text.Length - sample.Length,
                        "resume after markup " + text);
                }
                foreach (string prefix in new[] {
                    "Дисплей 17\"", "Don't repeat yourself.", "пример_текста", "n*2", "цена ~100",
                    "«Пример: https://example.org»", "~~~md\n- Пример\n~~~", "---\ntags:\n  - тег\n---" })
                    Equal(1, ReviewHints.Find(prefix.Replace("\n", newline) + newline + sample, defaults).Count(),
                        "prose after technical line " + prefix);
            }
        }

        private static void CombinedCommaChoices()
        {
            const string polite = "Коллеги проверьте пожалуйста отчёт.";
            const string automatic = "Коллеги проверьте, пожалуйста, отчёт.";
            Full(polite, automatic);
            Typing(polite, automatic, defaults);
            var review = CheckReview(polite, defaults, "manual address, automatic parenthesis");
            Equal(2, review.Choices.Count(c => !c.Optional), "separate automatic commas");
            foreach (var choice in review.Choices) choice.Selected = true;
            Equal("Коллеги, проверьте, пожалуйста, отчёт.", review.Result(), "all three commas");
            foreach (var choice in review.Choices) choice.Selected = choice.Optional;
            Equal("Коллеги, проверьте пожалуйста отчёт.", review.Result(), "just one comma");

            var payment = CorrectionReview.Create(engine, "Коллеги оплатите за проезд.", defaults);
            foreach (var choice in payment.Choices) choice.Selected = true;
            Equal("Коллеги, оплатите проезд.", payment.Result(), "wording and comma in one sentence");
            var blocked = CorrectionReview.Create(engine, "пальто. Одеть пальто.", defaults);
            var change = blocked.Choices.Single(c => c.Optional);
            change.Selected = true;
            Equal(true, blocked.ToggleException(blocked.Choices.Single(c => !c.Optional)), "stage garment");
            Equal("пальто", change.BlockedBy, "garment blocks the verb suggestion");
            Equal(true, blocked.ToggleException(change), "undo from dependent word");
            Equal("", blocked.Exceptions, "do not add the verb to exclusions");
            Equal("Пальто. Надеть пальто.", blocked.Result(), "restore conditional word choice");
            foreach (var pair in new[] {
                new[] { "коллеги проверьте отчёт.", "Коллеги, проверьте отчёт." },
                new[] { "отчёт подготовленный вчера уже отправлен.", "Отчёт, подготовленный вчера, уже отправлен." } })
            {
                var lower = CorrectionReview.Create(engine, pair[0], defaults);
                var capital = lower.Choices.Single(c => !c.Optional);
                foreach (var choice in lower.Choices) choice.Selected = true;
                Equal(true, lower.ToggleException(capital), "stage punctuation context exclusion");
                Equal(pair[0], lower.Result(), "also block the comma or pair of commas");
                Equal(true, lower.ToggleException(capital), "restore punctuation context");
                Equal(pair[1], lower.Result(), "restore earlier punctuation choice");
            }
        }

        private static void PunctuationHintChecks()
        {
            const string address = "Коллеги проверьте отчёт.";
            const string opening = "Проверив отчёт я отправил его.";
            const string attribute = "Отчёт подготовленный вчера уже отправлен.";
            const string addressed = "Коллеги, проверьте отчёт.";
            const string separated = "Проверив отчёт, я отправил его.";
            const string paired = "Отчёт, подготовленный вчера, уже отправлен.";
            CheckPunctuationHint(address, addressed);
            CheckPunctuationHint(opening, separated);
            CheckPunctuationHint(attribute, paired);
            CheckPunctuationHint("Друзья прочитайте письмо!", "Друзья, прочитайте письмо!");
            CheckPunctuationHint("Прочитав письмо я ответил ему.", "Прочитав письмо, я ответил ему.");
            CheckPunctuationHint("Письмо отправленное вчера уже получено.", "Письмо, отправленное вчера, уже получено.");
            CheckPunctuationHint("Отчёт подготовленный вчера уже готов.", "Отчёт, подготовленный вчера, уже готов.");
            CheckPunctuationHint("Ребята не забудьте про встречу.", "Ребята, не забудьте про встречу.");
            CheckPunctuationHint("Уважаемые учителя примите поздравления!", "Уважаемые учителя, примите поздравления!");
            CheckPunctuationHint("Друзья вы поможете нам?", "Друзья, вы поможете нам?");
            CheckPunctuationHint("КОЛЛЕГИ ПРОВЕРЬТЕ ОТЧЁТ!", "КОЛЛЕГИ, ПРОВЕРЬТЕ ОТЧЁТ!");
            CheckPunctuationHint("Получив ответ я сразу позвонил коллеге.", "Получив ответ, я сразу позвонил коллеге.");
            CheckPunctuationHint("Прочитав новое письмо она улыбнулась.", "Прочитав новое письмо, она улыбнулась.");
            CheckPunctuationHint("Изменив название мы продолжили работу.", "Изменив название, мы продолжили работу.");
            CheckPunctuationHint("Не дождавшись ответа мы ушли.", "Не дождавшись ответа, мы ушли.");
            CheckPunctuationHint("Возвращаясь домой я встретил друга.", "Возвращаясь домой, я встретил друга.");
            CheckPunctuationHint("Статья написанная вчера уже опубликована.", "Статья, написанная вчера, уже опубликована.");
            CheckPunctuationHint("Доклад подготовленный коллегами опубликован.", "Доклад, подготовленный коллегами, опубликован.");
            CheckPunctuationHint("Студенты приехавшие вчера уже зачислены.", "Студенты, приехавшие вчера, уже зачислены.");
            CheckPunctuationHint("Результаты полученные в лаборатории уже опубликованы.",
                "Результаты, полученные в лаборатории, уже опубликованы.");
            CheckPunctuationHint("Коллеги\u00a0проверьте отчёт.", "Коллеги,\u00a0проверьте отчёт.");
            CheckPunctuationHint("Проверив отчёт\u00a0я отправил его.", "Проверив отчёт,\u00a0я отправил его.");
            CheckPunctuationHint("Отчёт\u00a0подготовленный вчера\u00a0уже отправлен.",
                "Отчёт,\u00a0подготовленный вчера,\u00a0уже отправлен.");

            foreach (string text in new[] {
                "Коллеги проверили отчёт.", "Коллеги проверяют отчёт.", "Друзья прочитали письмо.",
                "Проверить отчёт я обещал вчера.", "Он работал спустя рукава.",
                "Учителя пригласите на обед.", "Дорогие роботы покупайте в магазине.",
                "Дорогие модели выбирайте внимательно.", "Документы пришлите до обеда.",
                "Рыбы ешьте побольше.", "Собаки вы не боитесь?", "Коллеги вы не видели?",
                "Коллеги опасайтесь.", "Друзья семьи приехали вчера.", "Друзья и коллеги помогут нам.",
                "Спустя месяц они вернулись.", "Благодаря поддержке мы справились.",
                "Начиная с субботы мы отдыхаем.", "Стоя работать удобно.", "Сломя голову он бросился домой.",
                "Засучив рукава мы работали.", "Не покладая рук он работал весь год.",
                "Затаив дыхание я слушал.", "Проверив отчёт коллеги, мы ушли.",
                "Проверив отчёт никто не нашло ошибок.", "Проверив отчёт я ушло.",
                "Прочитав новую письмо я ушёл.", "Проверив отчёт мы вернулся домой.",
                "Экзамены сдавшие вчера уже уехали.", "Заявления подавшие вчера уже зачислены.",
                "Дома оставшиеся вчера уже уехали.", "Число желающих учиться растёт.",
                "Мы встретили брата приехавшего вчера студента.", "Проверки работающей системы завершены.",
                "Доклад подготовленная вчера уже опубликован.", "Доклад подготовленный вчера уже опубликована.",
                "Доклад, подготовленный вчера уже опубликован.", "Доклад подготовленный вчера, уже опубликован.",
                "Письмо доставленное сегодня.", "Письмо доставлено сегодня.",
                "КоллеГи проверьте отчёт.", "См. " + address, "Т. е. " + address,
                "Подготовленный вчера отчёт уже отправлен.", "Отчёт подготовлен вчера и уже отправлен.",
                "«" + address + "»", "`" + opening + "`", "~~~text\r\n" + attribute + "\r\n~~~",
                "[" + address + "](https://example.org/)", "[Ссылка](url \"" + opening + "\")",
                "<!-- " + attribute + " -->" })
                NoPunctuationHint(text, defaults);

            foreach (var pair in new[] {
                new[] { address, "КОЛЛЕГИ", "друзья=коллеги" },
                new[] { address, "проверьте", "проверьте=прочитайте" },
                new[] { opening, "проверив", "проверив=прочитав" },
                new[] { opening, "отчёт", "доклад=отчёт" },
                new[] { attribute, "подготовленный", "написанный=подготовленный" },
                new[] { attribute, "вчера", "вчера=сегодня" } })
            {
                NoPunctuationHint(pair[0], new Settings { Exceptions = pair[1] });
                NoPunctuationHint(pair[0], new Settings { Replacements = Personal(pair[2]) });
            }

            // Capitalization and optional punctuation must be independently selectable.
            foreach (var pair in new[] {
                new[] { address, addressed }, new[] { opening, separated }, new[] { attribute, paired } })
            {
                string lower = pair[0].ToLowerInvariant();
                var review = CorrectionReview.Create(engine, lower, defaults);
                Equal(pair[0], review.Result(), "capital only " + lower);
                foreach (var choice in review.Choices) choice.Selected = true;
                Equal(pair[1], review.Result(), "capital and commas " + lower);
                foreach (var choice in review.Choices) choice.Selected = choice.Optional;
                Equal(pair[1].ToLowerInvariant(), review.Result(), "commas without capital " + lower);
            }

            const string two = address + " Одеть пальто.";
            var words = CorrectionReview.Create(engine, two, new Settings { Punctuation = false });
            foreach (var choice in words.Choices) choice.Selected = true;
            Equal(address + " Надеть пальто.", words.Result(), "retain lexical advice without punctuation");
            var commas = CorrectionReview.Create(engine, two, new Settings { Spelling = false });
            foreach (var choice in commas.Choices) choice.Selected = true;
            Equal(addressed + " Одеть пальто.", commas.Result(), "retain punctuation advice without spelling");

            // The same phrases in code and link text must not receive the choices for the prose.
            const string markup = "\r\n`" + address + "` [Одеть пальто.](https://example.org/)\r\n";
            const string source = "превет. " + address + markup + "Одеть пальто. " + attribute + " Я знаю что они работает.";
            const string automatic = "Привет. " + address + markup + "Одеть пальто. " + attribute + " Я знаю, что они работают.";
            var mixed = CorrectionReview.Create(engine, source, defaults);
            Equal(automatic, mixed.Result(), "only automatic spelling, punctuation and agreement");
            var singles = new HashSet<string> {
                "Привет. " + addressed + markup + "Одеть пальто. " + attribute + " Я знаю, что они работают.",
                "Привет. " + address + markup + "Надеть пальто. " + attribute + " Я знаю, что они работают.",
                "Привет. " + address + markup + "Одеть пальто. " + paired + " Я знаю, что они работают." };
            foreach (var hint in mixed.Choices.Where(c => c.Optional))
            {
                hint.Selected = true;
                Equal(true, singles.Remove(mixed.Result()), "accept just one recommendation");
                hint.Selected = false;
            }
            Equal(0, singles.Count, "all independent recommendations present");
            foreach (var choice in mixed.Choices) choice.Selected = true;
            Equal("Привет. " + addressed + markup + "Надеть пальто. " + paired + " Я знаю, что они работают.",
                mixed.Result(), "combine lexical and punctuation advice with automatic changes");
            Equal(source, mixed.Original, "original mixed document");
            PunctuationHintProtection(address);
            CombinedCommaChoices();
        }
    }
}
