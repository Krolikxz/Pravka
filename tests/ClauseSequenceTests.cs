using System;
using System.Linq;

namespace Pravka
{
    internal static partial class Tests
    {
        internal const string LongSentence = "Когда я вернулся домой после долгой прогулки по городу, " +
            "я вспомнил, что оставил на работе книгу, которую мне подарил друг, " +
            "который несколько лет назад переехал в другой город, чтобы учиться в университете и найти интересную работу";

        private static string Preview(string input, Settings settings)
        {
            bool converted;
            string result = engine.Apply(input, settings, false, true, out converted, true);
            if (input != result)
                Equal(true, Edit.SentenceDifference(input, result) != null, "preview can apply " + input);
            return result;
        }

        private static void ClauseSequenceChecks()
        {
            foreach (string expected in new[] {
                "Я знаю, что он придёт, когда закончит работу",
                "Я узнал, что он сказал, что вернётся, когда закончится дождь",
                "Я понял, что он вернётся, когда закончит работу, которую начал вчера",
                "Он обещал, что позвонит, когда вернётся домой",
                "Мы решили, что поедем туда, где жили раньше",
                "Когда я увидел, что начался дождь, я вернулся домой",
                "Когда я понял, что он не придёт, я решил, что пора уходить",
                "Пока я ждал, когда он вернётся, я прочитал книгу, которую ты дал мне",
                "Если ты знаешь, где он живёт, скажи мне, когда он вернётся",
                "Если дождь закончится и выглянет солнце, мы пойдём гулять",
                "Если он придёт, то сразу уйдём",
                "Если он скажет, что придёт, я ему поверю",
                "Он сказал, что, если будет время, я тебе позвоню",
                "Он сказал, что если погода будет хорошей, то мы пойдём гулять, а если будет дождь, то останемся дома",
                "Книга, которую мы обсуждали, всё ещё лежит на столе",
                "Машина, которую я купил, теперь стоит в гараже",
                "Я не знаю, кто он и что ему нужно",
                "Я понимаю, что если бы мы знали, то не пришли бы",
                "Я хочу, чтобы если возникнет проблема, то мне сообщили",
                "Я думаю, что если он получит то, что хочет, то уйдёт",
                "Я думаю, что если ты знаешь, где он живёт, то ты сможешь найти его",
                "Я уверен, что, когда ты увидишь результат, ты поймёшь, почему это так важно",
                "Он сказал, что, как только закончит работу, он позвонит",
                "Я не знаю, кто пришёл, кто ушёл и кто остался",
                "Я знаю, где он живёт, когда он работает и почему он молчит",
                "Я знаю, что он придёт, что он всё объяснит и что мы договоримся",
                "Я помню, как мы гуляли по парку, когда светило солнце, и как потом мы пошли домой",
                "Я знаю, что он вернётся, когда стемнеет, и что мы сможем обсудить то, что произошло",
                "Я знаю, что книга, которую ты дал мне, лежит на столе",
                "Человек, который сказал, что поможет, не пришёл",
                "Книга, которую ты дал и которую я прочитал, лежит на столе",
                "Книга, которую ты дал мне, когда я был в Москве, лежит на столе",
                "Книга, которую мне подарил друг, который живёт в Москве, лежит на столе",
                "Когда я прочитал книгу, которую ты мне дал, я понял, почему ты её любишь",
                "Я знаю как минимум три причины, почему он ушёл",
                "Мне рассказали, как если бы я уже знал, что произошло",
                "Я хочу, чтобы ты знал, что я рядом",
                LongSentence,
                "Вчера вечером после долгого разговора с коллегами из соседнего отдела я понял, " +
                "что мы сможем завершить работу над проектом, когда получим все необходимые документы, " +
                "которые мы отправили на проверку ещё в начале прошлой недели",
                "Я знаю, что, когда ты вернёшься домой после долгой поездки по старым городам нашей страны, " +
                "ты расскажешь, как проходила встреча с друзьями, которые приехали из Москвы, " +
                "чтобы вместе с тобой отметить день рождения нашего общего друга" })
            {
                string input = expected.Replace(",", "");
                Full(input, expected + ".");
                Equal(expected + ".", SentenceSyntax.Explain(input + ".", defaults).Suggestion, "multi preview " + input);
                Equal(null, SentenceSyntax.Explain(expected + ".", defaults).Suggestion, "already correct " + expected);
                Equal(expected + ".", Preview(input + ".", defaults), "punctuate preview");
                Equal(expected + ". ", Preview(input + "  ", defaults), "punctuate on double space");
                string typed = "";
                foreach (string word in (input + ".").Split(' ')) typed = Preview(typed + word + " ", defaults);
                Equal(expected + ". ", typed, "type complete sentence " + input);
            }

            var report = SentenceSyntax.Explain(LongSentence.Replace(",", "") + ".", defaults);
            Equal(6, report.Links.Count, "long sentence parts");
            Equal("Главная часть", report.Links[1].Role, "main clause after long intro");
            Equal("я вспомнил", report.Links[1].Word, "main clause text");
            string original = LongSentence.Replace(",", "") + ".";
            Equal(original, engine.Apply(original, defaults, false, true), "no long change without opt-in");
            Equal(original, engine.Apply(original, defaults, false, false), "cropped start");
            Equal(original, Preview(original, new Settings { Punctuation = false }), "long punctuation off");
            Equal(original, Preview(original, new Settings { Exceptions = "подарил" }), "protected clause");
            Equal(original, Preview(original, new Settings { Exceptions = "домой" }), "protected leading clause");
            Equal(LongSentence + ".", Preview(original, new Settings { Syntax = false, Spelling = false }),
                "long punctuation independent of agreement");
            Full("Вот пример. " + original + "\r\nОн пришёл когда стемнело",
                "Вот пример. " + LongSentence + ".\r\nОн пришёл, когда стемнело.");
            Full("\u0060" + original + "\u0060", "\u0060" + original + "\u0060");
            Full("Я знаю, что книга которую ты дал мне, лежит на столе.",
                "Я знаю, что книга, которую ты дал мне, лежит на столе.");
            Full("Я знаю\u00a0что он придёт\u00a0когда закончит работу.",
                "Я знаю,\u00a0что он придёт,\u00a0когда закончит работу.");
            // Check the two independent ceilings with dictionary words. The
            // repeated tail is padding and cannot introduce more predicates.
            const string sample = "Я понял что она ушла когда он вернулся";
            string atWordLimit = sample + String.Concat(Enumerable.Repeat(" сюда", 128 - sample.Split(' ').Length)) + ".";
            Equal(true, SentenceSyntax.Explain(atWordLimit, defaults).Suggestion != null, "128 words");
            Equal(null, SentenceSyntax.Explain(atWordLimit.Replace("сюда.", "сюда сюда."), defaults).Suggestion,
                "129 words");
            string longPrefix = sample + String.Concat(Enumerable.Repeat(" внимательно", 82));
            int fill = Snapshot.SentenceLimit - longPrefix.Length - 1;
            string atCharLimit = longPrefix + String.Concat(Enumerable.Repeat(" я", fill / 2)) + ".";
            if (atCharLimit.Length < Snapshot.SentenceLimit) atCharLimit = atCharLimit.Replace("она ушла", "она  ушла");
            Equal(Snapshot.SentenceLimit, atCharLimit.Length, "character limit fixture");
            Equal(true, SentenceSyntax.Explain(atCharLimit, defaults).Suggestion != null, "1024 characters");
            Equal(null, SentenceSyntax.Explain(atCharLimit + "!", defaults).Suggestion, "1025 characters");
            Equal(null, SentenceSyntax.Explain("Если я приду мы обсудим вопрос который неРешён.", defaults).Suggestion,
                "mixed case in a later part");
            Equal(null, SentenceSyntax.Explain("Если я приду мы обсудим вопрос который жжщффщ.", defaults).Suggestion,
                "unknown word in a later part");
            foreach (var phrase in new[] {
                "Я знаю, что он придёт и мы сможем поговорить.", "Я знаю, что он придёт или что она напишет.",
                "Я знаю, что он придёт и что она останется.", "Я знаю как раз тот случай, когда нужна помощь.",
                "Я не знаю ни кто придёт, ни когда он придёт.", "Я знаю, что как минимум двое из них придут.",
                "Я знаю, что он рассказал всё как есть и теперь боится, что его осудят.",
                "Когда ты придёшь и сразу поможешь мне?", "Книга, которую я читал, сегодня лежит на столе.",
                "Когда ты придёшь домой и увидишь меня?", "Когда ты придёшь и поможешь мне?",
                "Если мы успеем, то обязательно позвоним.", "Я решил, что возьму хотя бы одну книгу.",
                "Он сказал, что всё будет хорошо, если мы не опоздаем." })
            {
                Full(phrase, phrase);
                Typing(phrase, phrase, defaults);
                Equal(phrase, Preview(phrase, defaults), "leave correct sentence intact");
            }
        }
    }
}
