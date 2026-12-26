using System;

namespace Pravka
{
    internal static partial class Tests
    {
        private static void AmbiguousSubjectChecks()
        {
            foreach (string clause in new[] {
                // The opening noun can be an object of the infinitive.
                "проект будут проверять.", "новый сервер будут проверять.", "задание будут выполнять.",
                "письмо могут отправить.", "письмо должны отправить.", "письмо не будут отправлять.",
                "письмо сегодня будут отправлять.", "сервер собираются перезагрузить.",
                "сервер перестали обновлять.", "файл пытаются открыть.", "письмо отправили.",
                // A singular genitive can look like a plural nominative.
                "работы прибавилось.", "работы убавилось.", "работы не прибавилось.",
                "работы стало больше.", "работы стало меньше.", "энергии прибавилось.",
                // A measure of time or distance need not be the subject.
                "полгода работали.", "полгода не работали.", "полгода работали в школе.",
                "полпути бежали.", "понедельник работали.", "январь работали.",
                "выходные работал.", "семестр работали.", "полдня работали.", "новогодние праздники работал.",
                "полмесяца отдыхали.", "каникулы провёл в городе.", "работы прибавится."
            })
            {
                string standalone = Char.ToUpperInvariant(clause[0]) + clause.Substring(1);
                string embedded = "Я знаю, что " + clause;
                Full(standalone, standalone);
                Typing(standalone, standalone, defaults);
                Full(embedded, embedded);
                Typing(embedded, embedded, defaults);
            }

            // The speaker is also the implicit subject of the second clause.
            foreach (string text in new[] {
                "Он сказал, что правда заболел.", "Он сказал, что правда не работал.",
                "Он сказал, что правда пришёл.", "Он сказал, что выходные работал.",
                "Он сказал, что новогодние праздники работал.", "Он сказал, что полгода работал в школе."
            })
            {
                Full(text, text);
                Typing(text, text, defaults);
            }

            foreach (string[] pair in new[] {
                new[] { "Программа работают.", "Программа работает." },
                new[] { "Я знаю, что программа работают.", "Я знаю, что программа работает." },
                new[] { "Они будет проверять проект.", "Они будут проверять проект." },
                new[] { "Коллеги завершил проверку.", "Коллеги завершили проверку." }
            })
            {
                Full(pair[0], pair[1]);
                Typing(pair[0], pair[1], defaults);
            }

            foreach (string text in new[] {
                "Коллеги завершили проверку.", "Коллега завершила проверку.", "Коллега завершил проверку."
            })
            {
                Full(text, text);
                Typing(text, text, defaults);
            }
        }
    }
}
