using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Pravka
{
    // Review only. Match all the words that justify a suggestion, but
    // return just the editable part, with offsets in the original document.
    internal static class ReviewHints
    {
        private const string Gap = @"[ \u00a0]";
        private const string Clothes = "(?:пальто|плащ|куртку|шапку|шарф|перчатки|брюки|джинсы|платье|" +
            "рубашку|футболку|свитер|костюм|пиджак|шубу|носки|ботинки|сапоги|кроссовки|туфли)";
        private const string Count = @"(?:\d{1,9}|один|одну|одно|два|две|три|четыре|пять|шесть|семь|восемь|" +
            "девять|десять|пару|несколько)";
        private const string Ongoing = "(?:ть|л[аои]?|й(?:те)?|ю|ешь|ет|ем|ете|ют)";
        private const string Dress = "(?<dress>оде(?:ть|л[аои]?|н(?:у|ешь|ет|ем|ете|ут|ь(?:те)?)|ва" +
            Ongoing + "))" + Gap + Clothes;
        // «За поездку» can express duration in «оплатили за поездку два счёта».
        private const string Trip = "поездку(?!" + Gap + "(?:(?:всего|только|ровно|ещ[её]|лишь)" + Gap +
            ")?" + Count + @"\b(?!" + Gap + @"раза?\b))";
        private const string Charge = "(?:проезд|" + Trip + "|билеты?|доставку|заказ|покупку|обучение|" +
            "услуги|услугу|подписку|проживание|аренду)";
        // Keep the verb outside the edit so an automatic initial capital
        // and the optional preposition change can be selected independently.
        private const string Pay = "опла(?:чу|т(?:и(?:ть|л[аои]?|шь|т|м|те)?|ят)|чива" + Ongoing +
            ")" + Gap + "(?<pay>за" + Gap + "(?<charge>" + Charge + "))";
        // After a time expression «рождение» can begin a separate noun
        // group, e.g. «Через два дня рождение ребёнка зарегистрировали».
        private const string DateModifier = "(?:этот|тот|один|[а-яё]{3,30}(?:ый|ий|ой))";
        private const string Calendar = @"(?<!\b(?:(?:в|на)" + Gap + DateModifier + "(?:" + Gap +
            "(?:же|" + DateModifier + "))?|каждый|целый|(?:начал[ау]|конц[ау])|" +
            "(?:через|спустя|за(?:" + Gap + "(?:последние|первые|эти))?)(?:" + Gap + Count + ")?)" + Gap + ")";
        // «Днём» alone is often an adverb. Require evidence for the
        // instrumental, including greetings like «с наступающим днём».
        private const string Instrumental = @"(?<=\b(?:с|со|перед|между)" + Gap + "(?:[а-яё]{1,30}" +
            Gap + "){0,2})дн[её]м";
        private const string Birthday = Calendar + "(?:день|дня|дню|" + Instrumental + "|дне|дни|дней)" +
            Gap + "(?<birth>рождение)";
        private const string Miss = "(?:скуча" + Ongoing + "|соскучил(?:ся|ась|ись))" +
            Gap + "(?<miss>за" + Gap + "(?:мной|мною|тобой|тобою|ним|ней|нею|ними))";

        // «Храни это в тайне от коллег» is correct. Require a verb denoting
        // the action performed secretly, as well as an explicit «от кого».
        private const string Action = "(?:с?делал[аи]?|работал[аи]?|действовал[аи]?|встречал(?:ся|ась|ись)|" +
            "переписывал(?:ся|ась|ись)|(?:под)?готовил[аи]?|поступил[аи]?|купил[аи]?|уехал[аи]?)";
        private const string Secret = "(?<secret>в" + Gap + "тайне)" + Gap + "от" + Gap +
            "(?:коллег|родителей|друзей|начальства|семьи|брата|сестры|меня|тебя|него|не[её]|них|нас|вас|всех)";
        private static readonly Regex Phrase = new Regex(
            @"(?<![\p{L}\p{M}\d_@#$/\\\-])(?:" +
            Dress + "|" + Pay + "|" + Birthday + "|" + Miss +
            "|" + Action + Gap + "(?:(?:это|вс[её]|сюрприз|подарок)" + Gap + ")?" + Secret +
            "|" + Secret + Gap + "(?:я|он|она|они|мы)" + Gap + Action +
            @")(?![\p{L}\p{M}\d_@#$/\\\-])", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
        private static readonly Regex Word = new Regex("[а-яёА-ЯЁ]+");

        // A quoted example may be precisely the spelling being discussed.
        private static bool QuotedExample(string text, int start, int end)
        {
            if (start == 0 || end == text.Length) return false;
            char left = text[start - 1], right = text[end];
            return (left == '«' && right == '»') || (left == '„' && right == '“') ||
                (left == '“' && right == '”') || (left == right && (left == '"' || left == '\''));
        }

        private static string MatchCase(string original, string replacement)
        {
            if (original == original.ToUpperInvariant()) return replacement.ToUpperInvariant();
            return Char.IsUpper(original[0]) ? Char.ToUpperInvariant(replacement[0]) + replacement.Substring(1) : replacement;
        }

        internal static bool Allowed(string text, Settings settings)
        {
            foreach (Match m in Word.Matches(text))
            {
                string lower = m.Value.ToLowerInvariant();
                if (m.Value != MatchCase(m.Value, lower) || settings.ProtectedWord(lower) ||
                    settings.Replacements.IsSource(lower) || settings.Replacements.IsTarget(lower)) return false;
            }
            return true;
        }

        private static string Dative(string pronoun)
        {
            switch (pronoun.ToLowerInvariant())
            {
                case "мной": case "мною": return "мне";
                case "тобой": case "тобою": return "тебе";
                case "ним": return "нему";
                case "ней": case "нею": return "ней";
                case "ними": return "ним";
                default: throw new ArgumentException("Неизвестная форма местоимения.");
            }
        }

        private static ReviewChange Suggest(Match phrase, Settings settings)
        {
            Group edit;
            string after, reason, category;
            if ((edit = phrase.Groups["dress"]).Success)
            {
                after = MatchCase(edit.Value, "на" + edit.Value.Substring(1).ToLowerInvariant());
                category = "Выбор слова";
                reason = "Предмет одежды надевают, а человека одевают.";
            }
            else if ((edit = phrase.Groups["pay"]).Success)
            {
                after = phrase.Groups["charge"].Value;
                category = "Управление";
                reason = "Можно оплатить проезд или заплатить за проезд. После «оплатить» предлог «за» здесь лишний.";
            }
            else if ((edit = phrase.Groups["birth"]).Success)
            {
                after = MatchCase(edit.Value, "рождения");
                category = "Падеж";
                reason = "В сочетании «день рождения» второе слово отвечает на вопрос «чего?».";
            }
            else if ((edit = phrase.Groups["miss"]).Success)
            {
                string pronoun = edit.Value.Substring(3);
                after = MatchCase(edit.Value.Substring(0, 2), "по") + edit.Value[2] + MatchCase(pronoun, Dative(pronoun));
                category = "Управление";
                reason = "В литературной речи употребляют «скучать по кому-либо».";
            }
            else
            {
                edit = phrase.Groups["secret"];
                after = MatchCase(edit.Value, "втайне");
                category = "Слитное написание";
                reason = "В значении «тайком» пишут «втайне». Раздельно пишут, например, «держать в тайне».";
            }
            if (!Allowed(after, settings)) return null;
            return new ReviewChange(edit.Index, edit.Value, after, category, reason, true, context: phrase.Value);
        }

        internal static IEnumerable<ReviewChange> Find(string text, Settings settings)
        {
            if (String.IsNullOrEmpty(text) || (!settings.Spelling && !settings.Punctuation))
                return Enumerable.Empty<ReviewChange>();
            var protection = new TextProtection(text);
            var words = Wording(text, settings, protection);
            return settings.Punctuation ? words.Concat(PunctuationHints.Find(text, settings, protection))
                .OrderBy(h => h.Start) : words;
        }

        private static IEnumerable<ReviewChange> Wording(string text, Settings settings, TextProtection protection)
        {
            if (!settings.Spelling) yield break;
            foreach (Match phrase in Phrase.Matches(text))
            {
                int end = phrase.Index + phrase.Length, i = phrase.Index;
                if (QuotedExample(text, i, end)) continue;
                while (i < end && !protection.At(i)) i++;
                if (i < end || !Allowed(phrase.Value, settings)) continue;
                var suggestion = Suggest(phrase, settings);
                if (suggestion != null) yield return suggestion;
            }
        }
    }
}
