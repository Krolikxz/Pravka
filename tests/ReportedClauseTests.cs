namespace Pravka
{
    internal static partial class Tests
    {
        private static void ReportedClauseChecks()
        {
            foreach (string sentence in new[] {
                "Когда я вернулся, я увидел, что окно открыто.",
                "Когда я вернулся, я понял, что окно открыто.",
                "Она увидела, что окно ещё не открыто.",
                "Я заметил, что окно всё ещё открыто.",
                "Я заметил, что открыто окно.",
                "Мы заметили, что новое окно открыто настежь.",
                "Он заметил, что двери уже не открыты.",
                "Я увидел, что свет уже включён.",
                "Я заметил, что окно открыто и что дверь закрыта.",
                "Когда я увидел, что окно открыто, я его закрыл.",
                "Если я увижу, что дверь открыта, я её закрою.",
                "Я заметил, что он открыто высказал своё мнение." })
            {
                string input = sentence.Replace(",", "");
                Full(input, sentence);
                Typing(input, sentence, defaults);
                Equal(sentence, Preview(input, defaults), "short predicate at sentence end");
                Equal(sentence, SentenceSyntax.Explain(input, defaults).Suggestion, "reported clause " + input);
                Equal(null, SentenceSyntax.Explain(sentence, defaults).Suggestion, "already punctuated " + sentence);
            }

            const string sample = "Когда я вернулся я увидел что окно открыто.";
            const string expected = "Когда я вернулся, я увидел, что окно открыто.";
            Full("Когда я вернулся, я увидел что окно открыто.", expected);
            Full("Когда я вернулся я увидел, что окно открыто.", expected);
            Full("Когда я вернулся я увидел\u00a0что окно открыто.", expected.Replace(", что", ",\u00a0что"));
            Equal(expected + " ", Preview(sample.TrimEnd('.') + "  ", defaults), "finish on double space");
            Equal(3, SentenceSyntax.Explain(sample, defaults).Links.Count, "two dependent clauses");
            Equal(sample, Preview(sample, new Settings { Exceptions = "окно" }), "protected subject");
            Equal(sample, Preview(sample, new Settings { Punctuation = false }), "punctuation disabled");
            Equal(expected, Preview(sample, new Settings { Syntax = false, Spelling = false }), "punctuation only");
            Equal(sample, engine.Apply(sample, defaults, false, false), "cropped start");

            foreach (string phrase in new[] {
                "Он увидел что угодно.", "Я заметил что попало.", "Он понял что угодно.",
                "Когда я вернулся, я увидел, что окно открыто.",
                "Я заметил, что руководство открыто обсуждает проект.",
                "Мы пришли и его встретили.", "Я подошёл и его окно закрыл." })
            {
                Full(phrase, phrase);
                Typing(phrase, phrase, defaults);
            }

            // An adverb or an incomplete phrase has no matching subject.
            foreach (string phrase in new[] {
                "Я заметил что открыто.", "Я заметил что я открыто.",
                "Я заметил что дверь открыто.", "Я заметил что в окно открыто.",
                "Я заметил что окно, открыто." })
                Equal(null, SentenceSyntax.Explain(phrase, defaults).Suggestion, "avoid guessing " + phrase);
        }
    }
}
