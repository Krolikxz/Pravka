using System;
using System.Text.RegularExpressions;

namespace Pravka
{
    // Match complete, adjacent words only. Corrector validates token boundaries,
    // protected words and the right edge at the caret before calling this code.
    internal static class ContextSpelling
    {
        internal const int MaxWords = 4;
        private static readonly Regex Duration = new Regex(
            @"\Aв течении (?:(?:секунды|секунд|минуты|минут|часа|часов|суток|дня|дней|недели|недель|месяца|месяцев|года|лет)|(?:рабочего|этого|всего|одного) (?:дня|месяца|года|часа)|(?:этой|всей|одной) недели)\z");
        private static readonly Regex Addition = new Regex(
            @"\Aтак же (?:(?:хотелось|хотел|хотела|хотели) бы|предлагаю|прошу|отмечу|добавлю|напомню|сообщаю)\z");
        private static readonly Regex Concession = new Regex(
            @"\Aчтобы (?:(?:я|ты|он|она|мы|вы|они) ни (?:делал[аи]?|сделал[аи]?|говорил[аи]?|сказал[аи]?|решил[аи]?|пробовал[аи]?)|ни (?:случилось|произошло))\z");
        private static readonly Regex Wish = new Regex(
            @"\A(?:хочу|хотим|нужно|важно),? что бы (?:я|ты|он|она|мы|вы|они)\z");
        private static readonly Regex Meaning = new Regex(
            @"\A(?:иметь|имей|имейте|имею|имеешь|имеет|имеем|имеете|имеют|имел|имела|имели|имеется) ввиду\z");
        private static readonly Regex Thanks = new Regex(
            @"\A(?:спасибо|благодарю|благодарим) зато что\z");
        private static readonly Regex Seat = new Regex(
            @"\A(?:(?:при)?сел[аи]?|(?:при)?сесть|(?:при)?сядь(?:те)?|садись|садитесь) (?:на|за) стл\z");
        private static readonly Regex Arrival = new Regex(
            @"\Aпо приезду (?:в|во|на|к|ко|из|домой|сюда|туда|позвони(?:те)?|напиши(?:те)?)\z");
        private static readonly Regex Possessive = new Regex(
            @"\Aихний (?:дом|адрес|номер|телефон|проект|сайт|офис|ответ|план|выбор|сын|отец)\z");
        private static readonly Regex EndProcess = new Regex(
            @"\Aзавещай(?:те)? (?:процесс|процессы|сеанс|сессию|загрузку|выгрузку|сборку|обновление|выполнение|тестирование|деплой)\z");

        internal static bool CanPrecedeClause(string word)
        {
            return word == "хочу" || word == "хотим" || word == "нужно" || word == "важно";
        }

        internal static bool IsEndCommand(string word)
        {
            return word == "завещай" || word == "завещайте";
        }

        internal static bool CanStart(string word)
        {
            switch (word)
            {
                case "в": case "так": case "чтобы": case "спасибо": case "благодарю":
                case "благодарим": case "за": case "по": case "ихний": case "он":
                case "сел": case "села": case "сели": case "присел": case "присела":
                case "присели": case "сесть": case "присесть": case "сядь": case "сядьте":
                case "присядь": case "присядьте": case "садись": case "садитесь":
                    return true;
                default: return IsEndCommand(word) || CanPrecedeClause(word) || word.StartsWith("име", StringComparison.Ordinal) ||
                    ReflexiveVerbs.CanStart(word) || ConjunctionSyntax.CanStart(word);
            }
        }

        private static bool SentenceStart(string text, int start, bool atStart)
        {
            while (start > 0 && " \u00a0\t«\"".IndexOf(text[start - 1]) >= 0) start--;
            return start == 0 ? atStart : ".!?\r\n…".IndexOf(text[start - 1]) >= 0;
        }

        private static bool SentenceEnd(string text, int end, bool whole, bool doubleSpace)
        {
            int i = end;
            while (i < text.Length && (text[i] == ' ' || text[i] == '\u00a0')) i++;
            if (i < text.Length) return ".!?…\r\n".IndexOf(text[i]) >= 0;
            return whole || (doubleSpace && i == end + 2);
        }

        internal static string Match(string original, string text, int start, int end, bool atStart, bool whole, Settings settings)
        {
            bool punctuation = settings.Punctuation;
            string phrase = original.Replace('\u00a0', ' ').ToLowerInvariant();
            if (phrase == "он стл" || Seat.IsMatch(phrase))
            {
                // In ordinary prose СТЛ can be an acronym. Only expand it in all-caps text.
                bool caps = original.EndsWith("СТЛ", StringComparison.Ordinal);
                if (caps && original != original.ToUpperInvariant()) return null;
                string vowel = phrase == "он стл" ? "а" : phrase.EndsWith(" за стл", StringComparison.Ordinal) ? "о" : "у";
                return original.Insert(original.Length - 1, caps ? vowel.ToUpperInvariant() : vowel);
            }
            if (Arrival.IsMatch(phrase) && SentenceStart(text, start, atStart))
            {
                int i = "по приезд".Length;
                return original.Remove(i, 1).Insert(i, Char.IsUpper(original[i]) ? "Е" : "е");
            }
            if (Possessive.IsMatch(phrase)) return original.Remove(2, 3);
            // «Завещай дом» is literal. Only a narrow set of adjacent objects
            // gives us enough evidence for the command «завершай».
            if (EndProcess.IsMatch(phrase))
                return original.Remove(4, 1).Insert(4, Char.IsUpper(original[4]) ? "РШ" : "рш");
            if (phrase.Contains("тся") || phrase.Contains("ться"))
            {
                string verb = ReflexiveVerbs.Match(original, phrase, SentenceStart(text, start, atStart),
                    SentenceEnd(text, end, whole, punctuation && settings.DoubleSpace));
                if (verb != null) return verb;
            }
            if (Duration.IsMatch(phrase) || MorphContext.IsDuration(phrase))
            {
                int i = "в течени".Length;
                return original.Remove(i, 1).Insert(i, Char.IsUpper(original[i]) ? "Е" : "е");
            }
            if (Addition.IsMatch(phrase) && SentenceStart(text, start, atStart))
                return original.Remove("так".Length, 1);
            if (phrase == "за ранее спасибо") return original.Remove(2, 1);
            if (Meaning.IsMatch(phrase)) return original.Insert(original.Length - "виду".Length, " ");
            if (Concession.IsMatch(phrase) && SentenceStart(text, start, atStart))
                return original.Insert(3, " ");
            if (Thanks.IsMatch(phrase))
            {
                int i = phrase.IndexOf("зато", StringComparison.Ordinal);
                return (punctuation ? original.Insert(i + 4, ",") : original).Insert(i + 2, " ");
            }
            if (Wish.IsMatch(phrase))
            {
                int i = phrase.IndexOf(" что бы ", StringComparison.Ordinal);
                string result = original.Remove(i + 4, 1);
                return punctuation && original[i - 1] != ',' ? result.Insert(i, ",") : result;
            }
            return ConjunctionSyntax.Match(original, phrase, SentenceStart(text, start, atStart),
                SentenceEnd(text, end, whole, punctuation && settings.DoubleSpace), punctuation);
        }
    }
}
