using System;
using System.Linq;

namespace Pravka
{
    internal static partial class Tests
    {
        private static bool ReviewBoundary(string text, int index)
        {
            if (index == 0 || index == text.Length) return true;
            return !Char.IsSurrogatePair(text, index - 1) && !(text[index - 1] == '\r' && text[index] == '\n');
        }

        // Every offset refers to the original document, even after accepting
        // another replacement of a different length earlier in the text.
        private static CorrectionReview CheckReview(string text, Settings options, string label)
        {
            string expected = engine.Apply(text, options, true, true);
            var review = CorrectionReview.Create(engine, text, options);
            Equal(text, review.Original, label + " original");
            Equal(expected, review.Result(), label + " default selection");

            int cursor = 0;
            foreach (var change in review.Changes)
            {
                int start, length;
                string result = review.Result(change, out start, out length);
                Equal(change.Selected ? change.After : change.Before, result.Substring(start, length),
                    label + " focus in result");
                Equal(!change.Optional, change.Selected, label + " initial state");
                Equal(false, String.IsNullOrWhiteSpace(change.Category), label + " category");
                Equal(false, String.IsNullOrWhiteSpace(change.Reason), label + " explanation");
                Equal(false, change.Before == change.After, label + " no redundant edit");
                int end = change.Start + change.Before.Length;
                bool valid = change.Start >= cursor && end <= text.Length;
                Equal(true, valid, label + " distinct original ranges");
                if (!valid) continue;
                Equal(change.Before, text.Substring(change.Start, change.Before.Length), label + " original range");
                Equal(true, ReviewBoundary(text, change.Start) && ReviewBoundary(text, end), label + " intact pair");
                cursor = end;
            }

            for (int i = 0; i < review.Changes.Length; i++) review.Changes[i].Selected = false;
            Equal(text, review.Result(), label + " nothing selected");
            for (int i = 0; i < review.Changes.Length; i++)
            {
                review.Changes[i].Selected = true;
                var edit = review.Changes[i];
                string one = text.Remove(edit.Start, edit.Before.Length).Insert(edit.Start, edit.After);
                Equal(one, review.Result(), label + " only change " + i);
                review.Changes[i].Selected = false;
            }
            Equal(text, review.Original, label + " unchanged source");
            return review;
        }

        private static string SelectReviewRange(CorrectionReview review, int start, int end, bool outside = false)
        {
            for (int i = 0; i < review.Changes.Length; i++)
            {
                var change = review.Changes[i];
                bool inside = change.Start >= start && change.Start < end;
                review.Changes[i].Selected = !change.Optional && inside != outside;
            }
            return review.Result();
        }

        private static void ReviewExclusions()
        {
            const string text = "Превет. Вот превет. Вот проетк.";
            var options = defaults.Copy();
            options.Exceptions = "Кафедра, API";
            var review = CorrectionReview.Create(engine, text, options);
            var first = review.Changes[0];
            var duplicate = review.Changes[1];
            duplicate.Selected = false;
            Equal(true, review.ToggleException(first), "stage word");
            Equal("Кафедра, API", options.Exceptions, "no settings writes in review");
            Equal("Кафедра, API, превет", review.Exceptions, "preserve existing exceptions");
            Equal(1, review.ExclusionCount, "one exception for both cases");
            Equal("Превет. Вот превет. Вот проект.", review.Result(), "block both cases");
            Equal(false, first.Included || duplicate.Included, "neither case applied");
            Equal(true, review.ToggleException(review.Changes[2]), "second exception");
            Equal(text, review.Result(), "all excluded");
            Equal(true, review.ToggleException(duplicate), "restore through another occurrence");
            Equal("Кафедра, API, проетк", review.Exceptions, "retain unrelated word");
            Equal("Привет. Вот превет. Вот проетк.", review.Result(), "restore independent choices");
            Equal(true, review.ToggleException(review.Changes[2]), "restore last exception");
            Equal(options.Exceptions, review.Exceptions, "restore exact initial list");
            Equal(0, review.ExclusionCount, "none pending");

            var multi = CorrectionReview.Create(engine, "Мне нравиться учится. Мне нравиться фильм.", defaults);
            var phrase = multi.Changes.Single(c => c.Before == "нравиться учится");
            Equal(false, multi.ToggleException(phrase), "do not store a phrase");
            Equal(true, multi.ToggleException(multi.Changes.Single(c => c.Before == "нравиться")), "stage word in phrase");
            Equal("нравиться", phrase.BlockedBy, "suppress edits that contain an excluded word");
            Equal(multi.Original, multi.Result(), "no partial replacements in an excluded phrase");
            var mark = CorrectionReview.Create(engine, "Привет", defaults);
            Equal(false, mark.ToggleException(mark.Changes.Single()), "cannot exclude a punctuation mark");
            var full = CorrectionReview.Create(engine, "Превет.", new Settings { Exceptions = new string('я', 4095) });
            Equal(false, full.ToggleException(full.Changes.Single()), "dictionary length guard");
            Equal(0, full.ExclusionCount, "refused entry has no side effect");
            Equal("Привет.", full.Result(), "keep correction if list full");
            var agreement = CorrectionReview.Create(engine, "Согласно нового договора.", defaults);
            Equal(true, agreement.Changes.Length == 2 && agreement.Changes.All(c => c.Reason.Contains("дательный")),
                "use sentence analysis reason");
        }

        private static void CapitalAndAdvice(string original, string normal, string advised, string both)
        {
            var review = CheckReview(original, defaults, "capital with advice");
            Equal(1, review.Changes.Length, "single original span");
            Equal(2, review.Choices.Length, "two choices within one span");
            var capital = review.Choices.Single(c => !c.Optional);
            var advice = review.Choices.Single(c => c.Optional);
            Equal(original, review.Result(), "clear capital and advice");
            capital.Selected = true;
            Equal(normal, review.Result(), "capital only");
            advice.Selected = true;
            int start, length;
            string combined = review.Result(advice, out start, out length);
            Equal(both, combined, "capital and advice compose");
            Equal(Corrector.UpperFirst(advice.After), combined.Substring(start, length), "combined highlight");
            capital.Selected = false;
            Equal(advised, review.Result(), "advice only");
        }

        private static void CorrectionReviewChecks()
        {
            ReviewExclusions();
            CapitalAndAdvice("одеть пальто.", "Одеть пальто.", "надеть пальто.", "Надеть пальто.");
            CapitalAndAdvice("в тайне от коллег я работал.", "В тайне от коллег я работал.",
                "втайне от коллег я работал.", "Втайне от коллег я работал.");
            var both = CorrectionReview.Create(engine, "одеть пальто. одеть пальто", defaults);
            foreach (var choice in both.Choices) choice.Selected = true;
            Equal("Надеть пальто. Надеть пальто.", both.Result(), "same advice twice");
            Equal(true, both.ToggleException(both.Choices[1]), "exclude word via advice");
            Equal("одеть пальто. одеть пальто.", both.Result(), "capital and advice blocked, period retained");
            Equal(true, both.ToggleException(both.Choices[0]), "restore via capital");
            Equal("Надеть пальто. Надеть пальто.", both.Result(), "restore repeated choices");
            CheckReview("одеть пальто", new Settings { Capitals = false }, "advice alone without capital");
            CheckReview("так же хотелосьбы встретится", defaults, "joined words and reflexive ending");
            foreach (string text in new[] { "", " \r\n\t", "Работаем от А до Я.", "👩‍💻", "~~~\r\nпревет\r\n~~~" })
                Equal(0, CheckReview(text, defaults, "unchanged review").Changes.Length, "no edits");

            const string sentence = "Вот превет. ";
            const string fixedSentence = "Вот привет. ";
            var repeated = CheckReview(sentence + sentence + sentence, defaults, "repeated word");
            Equal(sentence + fixedSentence + sentence, SelectReviewRange(repeated, sentence.Length, 2 * sentence.Length),
                "only middle occurrence");
            Equal(fixedSentence + sentence + fixedSentence, SelectReviewRange(repeated, sentence.Length, 2 * sentence.Length, true),
                "first and last occurrences");

            const string clauses = "Мы пришли и начался созвон который мы ждали.";
            var punctuation = CheckReview(clauses, new Settings { Spelling = false }, "punctuation");
            int boundary = clauses.IndexOf("созвон", StringComparison.Ordinal);
            Equal("Мы пришли, и начался созвон который мы ждали.", SelectReviewRange(punctuation, 0, boundary),
                "only first comma");
            Equal("Мы пришли и начался созвон, который мы ждали.", SelectReviewRange(punctuation, boundary, clauses.Length),
                "only second comma");
            const string lastWord = "превет";
            var ending = CheckReview(lastWord, defaults, "word and final mark");
            Equal("Привет", SelectReviewRange(ending, 0, lastWord.Length), "accept word without terminal punctuation");
            Equal("превет.", SelectReviewRange(ending, 0, lastWord.Length, true), "accept only terminal punctuation");

            var question = CheckReview("Какты думаешь.", defaults, "missing space and question mark");
            Equal("Как ты думаешь.", SelectReviewRange(question, 0, "Какты".Length), "restore only space");
            Equal("Какты думаешь?", SelectReviewRange(question, 0, "Какты".Length, true), "replace only period");
            Equal(true, question.Changes.Any(c => c.Before == "." && c.After == "?" && c.Category == "Пунктуация"),
                "question mark category");
            var verb = CheckReview("Как ты думаеш.", defaults, "misspelt verb and question mark");
            Equal("Как ты думаешь.", SelectReviewRange(verb, 0, "Как ты думаеш".Length), "fix verb and keep period");
            Equal("Как ты думаеш?", SelectReviewRange(verb, 0, "Как ты думаеш".Length, true), "keep verb and fix period");

            var adjacent = CheckReview("Проетк который мы обсуждали готов.", defaults, "word and clause commas");
            Equal("Проект который мы обсуждали готов.", SelectReviewRange(adjacent, 0, "Проетк".Length),
                "accept spelling without adjacent comma");
            Equal("Проетк, который мы обсуждали, готов.", SelectReviewRange(adjacent, 0, "Проетк".Length, true),
                "accept both commas without spelling");
            var remove = CheckReview("Превет .", defaults, "word and space removal");
            Equal("Привет .", SelectReviewRange(remove, 0, "Превет".Length), "accept spelling without removing space");
            Equal("Превет.", SelectReviewRange(remove, 0, "Превет".Length, true), "remove only space");

            // A missing space and the following word have the same source offset.
            var insert = CheckReview("Отчёт,превет.", defaults, "space insertion and spelling");
            foreach (var change in insert.Changes) change.Selected = change.Before.Length == 0;
            Equal("Отчёт, превет.", insert.Result(), "insert only space");
            foreach (var change in insert.Changes) change.Selected = change.Before.Length != 0;
            Equal("Отчёт,привет.", insert.Result(), "accept spelling without inserting space");

            const string protectedPart = "\r\n`превет` [проетк](https://example.org/превет) 🙂\r\n";
            var markdown = CheckReview("Вот превет." + protectedPart + "Вот превет.", defaults, "Markdown and emoji");
            Equal("Вот привет." + protectedPart + "Вот превет.", SelectReviewRange(markdown, 0, "Вот превет.".Length),
                "no replacement inside markup or across paragraphs");

            var custom = defaults.Copy();
            string error;
            PersonalReplacements pairs;
            if (!PersonalReplacements.TryParse("апрв = аппрув", out pairs, out error))
                throw new InvalidOperationException(error);
            custom.Replacements = pairs;
            const string words = "Жду апрв. Позже пришлю апрв.";
            var personal = CheckReview(words, custom, "personal vocabulary");
            Equal("Жду апрв. Позже пришлю аппрув.", SelectReviewRange(personal, "Жду апрв. ".Length, words.Length),
                "change only second personal word");
            var lengths = CheckReview("Жду апрв. Превет. Жду апрв.", custom, "different replacement lengths");
            Equal("Жду аппрув. Превет. Жду аппрув.", SelectReviewRange(lengths, "Жду апрв. ".Length,
                "Жду апрв. Превет. ".Length, true), "longer edits around an unchanged word");
            custom.Exceptions = "апрв";
            Equal(0, CheckReview(words, custom, "exceptions").Changes.Length, "respect personal exceptions");

            CheckReview("😄 превет,мир! Если будет время позвони.", defaults, "adjacent changes");
            CheckReview("Привет как дела", defaults, "question mark");
            CheckReview("Они работает. Мы тоже работает.", defaults, "agreement");
            CheckReview("Он сел на стл. Он стл лучше.", defaults, "context");
            CheckReview("превет! как дела?", new Settings { Capitals = false }, "capitals disabled");
            CheckReview("превет как дела", new Settings { Punctuation = false }, "punctuation disabled");
            CheckReview("Они работает. Мы одели пальто.", new Settings { Syntax = false }, "agreement disabled");
            CheckReview("Превет! Я хочу одеть пальто. Вот проетк.", defaults, "mixed automatic and optional");
            CheckReview("Ghbdtn rfr ltkf", defaults, "layout");
            CheckReview("Ghbdtn rfr ltkf", new Settings { Layout = false }, "layout disabled");

            string body = String.Concat(Enumerable.Repeat("Сделано.\r\n", 998));
            string document = "Превет.\r\n" + body + "Вот превет.";
            Equal(10000, document.Length, "review size");
            var large = CheckReview(document, defaults, "large document");
            Equal("Превет.\r\n" + body + "Вот привет.", SelectReviewRange(large, 9900, document.Length),
                "only last line of large document");
        }
    }
}
