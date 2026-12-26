using System;
using System.Linq;

namespace Pravka
{
    internal static partial class Tests
    {
        private static void CheckReviewHint(string text, string before, string after)
        {
            var hints = ReviewHints.Find(text, defaults).ToArray();
            Equal(1, hints.Length, "one review hint " + text);
            if (hints.Length != 1) return;
            var hint = hints[0];
            Equal(true, hint.Optional, "optional hint " + text);
            Equal(text.IndexOf(before, StringComparison.Ordinal), hint.Start, "hint offset " + text);
            Equal(before, hint.Before, "hint source " + text);
            Equal(after, hint.After, "hint replacement " + text);
            Equal(false, hint.Selected, "recommendation needs consent " + text);
            Equal(false, String.IsNullOrWhiteSpace(hint.Category) || String.IsNullOrWhiteSpace(hint.Reason),
                "explained hint " + text);
            string applied = text.Remove(hint.Start, hint.Before.Length).Insert(hint.Start, hint.After);
            Equal(false, ReviewHints.Find(applied, defaults).Any(), "no repeated hint " + text);
        }

        private static void ReviewHintChecks()
        {
            CheckReviewHint("Мне нужно одеть пальто.", "одеть", "надеть");
            CheckReviewHint("Одень шапку!", "Одень", "Надень");
            CheckReviewHint("ОН ОДЕЛ КУРТКУ.", "ОДЕЛ", "НАДЕЛ");
            CheckReviewHint("Не одевай свитер.", "одевай", "надевай");
            CheckReviewHint("Она часто одевает плащ.", "одевает", "надевает");
            CheckReviewHint("Она сказала: «Одень шапку!»", "Одень", "Надень");
            CheckReviewHint("Оплатите за проезд.", "за проезд", "проезд");
            CheckReviewHint("Я оплачу за поездку.", "за поездку", "поездку");
            CheckReviewHint("Мы оплачиваем за обучение.", "за обучение", "обучение");
            CheckReviewHint("Могу оплатить за\u00a0доставку.", "за\u00a0доставку", "доставку");
            CheckReviewHint("ОПЛАТИТЕ ЗА БИЛЕТ.", "ЗА БИЛЕТ", "БИЛЕТ");
            CheckReviewHint("Мы оплатили за поездку картой.", "за поездку", "поездку");
            CheckReviewHint("Я оплатил за поездку два раза.", "за поездку", "поездку");
            CheckReviewHint("Оплатите за проезд 1 декабря.", "за проезд", "проезд");
            CheckReviewHint("Это мой день рождение.", "рождение", "рождения");
            CheckReviewHint("С ДНЁМ РОЖДЕНИЕ!", "РОЖДЕНИЕ", "РОЖДЕНИЯ");
            CheckReviewHint("С наступающим днём рождение!", "рождение", "рождения");
            CheckReviewHint("Перед моим днём рождение.", "рождение", "рождения");
            CheckReviewHint("Приглашаю на свой день рождение.", "рождение", "рождения");
            CheckReviewHint("Я скучаю за тобой.", "за тобой", "по тебе");
            CheckReviewHint("Мы соскучились за ними.", "за ними", "по ним");
            CheckReviewHint("Я СКУЧАЮ ЗА\u00a0НИМ.", "ЗА\u00a0НИМ", "ПО\u00a0НЕМУ");
            CheckReviewHint("Мы скучаем за ней.", "за ней", "по ней");
            CheckReviewHint("Он сделал это в тайне от коллег.", "в тайне", "втайне");
            CheckReviewHint("Он делал все в тайне от них.", "в тайне", "втайне");
            CheckReviewHint("В тайне от родителей мы готовили сюрприз.", "В тайне", "Втайне");
            CheckReviewHint("ОНА ДЕЙСТВОВАЛА В ТАЙНЕ ОТ ВСЕХ.", "В ТАЙНЕ", "ВТАЙНЕ");

            foreach (string text in new[] {
                "", "Мне нужно одеть ребёнка.", "Одень куклу.", "Я надел пальто.",
                "Заплатите за проезд.", "Оплатите за меня билет.", "Оплатите за час до начала.",
                "Мы оплатили за поездку всего два счёта.", "Мы оплатили за поездку 3 парковки.",
                "Я отмечаю день рождения.", "Я скучаю по дому.", "Я скучаю за работой.",
                "В этот день рождение ребёнка стало событием года.",
                "На следующий день рождение мальчика зарегистрировали.",
                "В тот самый день рождение сына стало для семьи праздником.",
                "На второй день рождение ребёнка зарегистрировали.",
                "Через два дня рождение уже зарегистрировали.",
                "За последние три дня рождение детей зарегистрировали в нескольких районах.",
                "Зимним днём рождение сына стало для семьи праздником.",
                "Вчера днём рождение ребёнка зарегистрировали.",
                "Днём рождение ребёнка зарегистрировали в ЗАГСе.",
                "Целый день рождение мальчика обсуждали все вокруг.",
                "До конца дня рождение малыша было главной новостью.",
                "Исправил «одеть шапку» на «надеть шапку».",
                "Сочетание „оплатить за проезд“ ошибочно.",
                "Пример ошибки: \"скучаю за тобой\".",
                "Неверно «день рождение», правильно «день рождения».",
                "Храни это в тайне.", "Держи это в тайне от родителей.", "Сохрани в тайне от всех.",
                "Он сделал это втайне от коллег.", "Он говорил о тайне.", "в тайне от коллег",
                "Переодеть пальто.", "одЕть пальто", "одеть пальто2", "одеть пальто-пончо",
                "имя_одеть пальто", "одеть пальто_тест", "одеть\nпальто", "день. Рождение.",
                "git commit -m \"одеть пальто\"", "https://example.org/одеть пальто",
                "`одеть пальто`", "[день рождение](url)", "[ссылка](url \"оплатить за проезд\")",
                "~~~md\r\nСкучаю за тобой. День рождение.\r\n~~~", "<!-- одеть пальто -->" })
                Equal(false, ReviewHints.Find(text, defaults).Any(), "skip hint " + text);

            const string sample = "Он сделал это в тайне от коллег.";
            foreach (string word in new[] { "сделал", "это", "в", "тайне", "от", "КОЛЛЕГ", "втайне" })
                Equal(false, ReviewHints.Find(sample, new Settings { Exceptions = word }).Any(), "exception " + word);
            Equal(false, ReviewHints.Find(sample, new Settings { Spelling = false }).Any(), "spelling off");
            Equal(true, ReviewHints.Find(sample, new Settings { Punctuation = false, Syntax = false }).Any(),
                "hints with only spelling");
            foreach (string pair in new[] { "одеть = надеть", "пальто = плащ", "платье = пальто",
                "надеть = натянуть", "натянуть = надеть" })
            {
                PersonalReplacements personal;
                string error;
                Equal(true, PersonalReplacements.TryParse(pair, out personal, out error), "personal pair " + pair);
                Equal(false, ReviewHints.Find("Одеть пальто.", new Settings { Replacements = personal }).Any(),
                    "personal spelling wins " + pair);
            }

            const string mixed = "📝 `Одеть пальто`.\r\nОдеть пальто. Я скучаю за тобой. Одеть пальто.";
            var changes = ReviewHints.Find(mixed, defaults).ToArray();
            Equal(3, changes.Length, "multiple review hints");
            string result = mixed;
            foreach (var hint in changes.Reverse())
                result = result.Remove(hint.Start, hint.Before.Length).Insert(hint.Start, hint.After);
            Equal("📝 `Одеть пальто`.\r\nНадеть пальто. Я скучаю по тебе. Надеть пальто.", result,
                "only unprotected occurrences, in source order");
            var lowercase = CorrectionReview.Create(engine, "оплатите за проезд", defaults);
            Equal("Оплатите за проезд.", lowercase.Result(), "only initial capital and period selected");
            lowercase.Changes.Single(c => c.Optional).Selected = true;
            Equal("Оплатите проезд.", lowercase.Result(), "payment hint after automatic capitalization");
            foreach (var change in lowercase.Changes) change.Selected = change.Optional;
            Equal("оплатите проезд", lowercase.Result(), "only payment hint selected");
            foreach (string sampleText in new[] {
                "Мне нужно одеть пальто.", "Оплатите за проезд.", "Это мой день рождение.",
                "Я скучаю за тобой.", sample })
            {
                Full(sampleText, sampleText);
                Typing(sampleText, sampleText, defaults);
                var review = CorrectionReview.Create(engine, sampleText, defaults);
                Equal(sampleText, review.Result(), "optional change initially skipped " + sampleText);
                var suggestion = review.Changes.Single(h => h.Optional);
                suggestion.Selected = true;
                Equal(sampleText.Remove(suggestion.Start, suggestion.Before.Length)
                    .Insert(suggestion.Start, suggestion.After), review.Result(), "explicit opt-in " + sampleText);
            }
        }
    }
}
