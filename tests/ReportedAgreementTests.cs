using System;
using System.Linq;

namespace Pravka
{
    internal static partial class Tests
    {
        private static void ReportedAgreementChecks()
        {
            const string input = "Я знаю, что программа работают.";
            const string correct = "Я знаю, что программа работает.";
            const string missingComma = "Я знаю что программа работают.";
            const string plural = "Я думаю, что они работает.";
            const string agreed = "Я думаю, что они работают.";
            foreach (var pair in new[] {
                new[] { input, correct },
                new[] { missingComma, correct },
                new[] { "Я знаю\u00a0что программа работают.", "Я знаю,\u00a0что программа работает." },
                new[] { plural, agreed },
                new[] { "Я думаю, что они не работает.", "Я думаю, что они не работают." },
                new[] { "Я знаю, что мы работает.", "Я знаю, что мы работаем." },
                new[] { "Я знаю, что новая программа работают.", "Я знаю, что новая программа работает." },
                new[] { "Я знаю, что ты пишет письмо.", "Я знаю, что ты пишешь письмо." },
                new[] { "Я уверен, что программа работают.", "Я уверен, что программа работает." },
                new[] { "Мы рады, что вы знает ответ.", "Мы рады, что вы знаете ответ." },
                new[] { "Понятно, что дети читает книги.", "Понятно, что дети читают книги." },
                new[] { "Она заметила, что программа исправно работают.", "Она заметила, что программа исправно работает." },
                new[] { "Я узнал, что она пришёл.", "Я узнал, что она пришла." },
                new[] { "Я ДУМАЮ, ЧТО ОНИ РАБОТАЕТ!", "Я ДУМАЮ, ЧТО ОНИ РАБОТАЮТ!" } })
            {
                Full(pair[0], pair[1]);
                Typing(pair[0], pair[1], defaults);
                Equal(pair[1], Preview(pair[0], defaults), "reported agreement preview " + pair[0]);
                var report = SentenceSyntax.Explain(pair[0], defaults);
                Equal(pair[0], report.Text, "preserve analyzed sentence");
                Equal(pair[1], report.Suggestion, "reported agreement " + pair[0]);
                Equal(true, report.Links.Count >= 2 && !String.IsNullOrWhiteSpace(report.Note), "explain both clauses");
                Equal(null, SentenceSyntax.Explain(pair[1], defaults).Suggestion, "already agreed " + pair[1]);
            }

            Live("Я знаю, что программа работают ", "Я знаю, что программа работают ");
            Live("Я знаю, что программа работают  ", correct + " ");
            Live(input + " " + plural, input + " " + agreed);
            Full(input + " " + plural, correct + " " + agreed);
            Equal(input, engine.Apply(input, defaults, false, false), "cropped start of main clause");
            Full("`" + input + "`", "`" + input + "`");

            // A long external edit can only insert commas. The full review can also inflect the verb.
            const string longer = "Я узнал что новая программа автоматически обрабатывают документацию.";
            const string punctuated = "Я узнал, что новая программа автоматически обрабатывают документацию.";
            Full(longer, "Я узнал, что новая программа автоматически обрабатывает документацию.");
            Live(longer, longer);
            Equal(punctuated, Preview(longer, defaults), "preserve a safe long punctuation edit");

            // A leading noun may be an object, a measure of time or part of a coordinated subject.
            foreach (string sentence in new[] {
                "Я знаю, что программа и сервер работают.",
                "Я знаю, что программа работает и что сервер отвечает.",
                "Я знаю, что программа работает, если компьютер включён.",
                "Я знаю, что если он придёт, то мы начнём.",
                "Я уверен, что программы проверяют.",
                "Мне известно, что работы прибавилось.",
                "Я знаю, что программа и приложение работают.",
                "Я думаю, что группу уже собрали.",
                "Я думаю, что они работают и отдыхают.",
                "Я знаю, что программу проверяют.",
                "Я знаю, что сервер перезагрузили.",
                "Я знаю, что файл читают.",
                "Я знаю, что проект будут проверять.",
                "Я думаю, что письмо могут отправить.",
                "Я знаю, что сервер перестали обновлять.",
                "Я знаю, что новые файлы читает программа.",
                "Я знаю, что работают программы.",
                "Я знаю, что врач пришла.",
                "Я знаю, что ночь работали.",
                "Я знаю, что оплаты не требуется.",
                "Я думаю, что учителя вызвали.",
                "Я знаю, что они раБотает." })
            {
                Full(sentence, sentence);
                Typing(sentence, sentence, defaults);
                Equal(null, SentenceSyntax.Explain(sentence, defaults).Suggestion, "avoid guessing " + sentence);
            }

            foreach (var options in new[] { new Settings { Syntax = false }, new Settings { Spelling = false } })
            {
                Equal(input, engine.Apply(missingComma, options, true, true), "only punctuation enabled");
                Typing(missingComma, input, options);
                Equal(input, Preview(input, options), "agreement disabled in preview");
                Equal(input, CorrectionReview.Create(engine, missingComma, options).Result(), "only review punctuation");
                Equal(correct, SentenceSyntax.Explain(input, options).Suggestion, "explicit analysis still available");
            }
            var manual = new Settings { Punctuation = false };
            Equal(correct, engine.Apply(input, manual, true, true), "manual punctuation with agreement");
            Equal("Я знаю что программа работает.", engine.Apply(missingComma, manual, true, true),
                "agreement without inserting a comma");
            Typing(input, correct, manual);
            foreach (string word in new[] { "знаю", "что", "программа", "работают" })
            {
                var options = new Settings { Exceptions = word };
                Equal(input, engine.Apply(input, options, true, true), "protected word " + word);
                Typing(input, input, options);
                Equal(null, SentenceSyntax.Explain(input, options).Suggestion, "protected in analysis " + word);
            }

            var personal = new Settings { Replacements = Personal("работают=трудятся") };
            const string chosen = "Я думаю, что они трудятся.";
            Typing(plural, chosen, personal);
            Equal(chosen, engine.Apply(plural, personal, true, true), "personal choice after agreement");
            Equal(chosen, SentenceSyntax.Explain(plural, personal).Suggestion, "personal choice in analysis");
            personal.Replacements = Personal("работают=работает");
            Equal(plural, engine.Apply(agreed, personal, true, true), "keep personal choice over agreement");
            Equal(null, SentenceSyntax.Explain(plural, personal).Suggestion, "no reverse suggestion");

            var review = CheckReview(missingComma, defaults, "reported agreement with missing comma");
            Equal(2, review.Changes.Length, "separate punctuation and verb");
            Equal(true, review.Changes.Any(c => c.Before == "работают" && c.After == "работает" &&
                c.Category == "Грамматика" && !c.Optional && c.Reason.Contains("единственное число")),
                "review explains why the verb is singular");
            int verb = missingComma.IndexOf("работают", StringComparison.Ordinal);
            Equal("Я знаю что программа работает.", SelectReviewRange(review, verb, missingComma.Length), "verb only");
            Equal(input, SelectReviewRange(review, 0, verb), "comma only");
        }
    }
}
