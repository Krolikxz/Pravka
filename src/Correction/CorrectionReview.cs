using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace Pravka
{
    internal sealed class ReviewChange
    {
        private static readonly Regex SingleWord = new Regex(@"\A(?:[а-яёА-ЯЁ]{2,40}|[a-zA-Z]{2,40})\z");
        internal readonly int Start;
        internal readonly string Before, After, Category, Reason, ExceptionWord, Context;
        internal readonly bool Optional;
        internal readonly ReviewChange Advice;
        internal bool Selected;
        internal string BlockedBy;
        internal bool Included { get { return Selected && BlockedBy == null; } }
        internal int End { get { return Start + Before.Length; } }

        internal ReviewChange(int start, string before, string after, string category, string reason, bool optional,
            ReviewChange advice = null, string context = null)
        {
            Start = start;
            Before = before;
            After = after;
            Category = category;
            Reason = reason;
            Context = context ?? before;
            Optional = optional;
            Advice = advice;
            Selected = !optional;
            if (SingleWord.IsMatch(before)) ExceptionWord = before.ToLowerInvariant();
        }
    }

    // Positions always refer to the unchanged original. Applying a choice never
    // searches for the same word elsewhere or runs the corrector a second time.
    internal sealed class CorrectionReview
    {
        internal readonly string Original;
        // Changes are disjoint source spans. Choices are rows in the dialog:
        // a capital and a spelling suggestion may share one span.
        internal readonly ReviewChange[] Changes, Choices;
        private readonly string originalExceptions;
        private readonly List<string> pending = new List<string>();
        private static readonly Regex Words = new Regex(@"[а-яёА-ЯЁa-zA-Z]+");
        internal int ExclusionCount { get { return pending.Count; } }
        internal string Exceptions { get; private set; }

        private CorrectionReview(string original, List<ReviewChange> changes, string exceptions)
        {
            Original = original;
            Changes = changes.ToArray();
            var choices = new List<ReviewChange>(Changes.Length);
            foreach (var edit in Changes)
            {
                choices.Add(edit);
                if (edit.Advice != null) choices.Add(edit.Advice);
            }
            Choices = choices.Count == Changes.Length ? Changes : choices.ToArray();
            originalExceptions = Exceptions = exceptions;
        }

        internal static CorrectionReview Create(Corrector engine, string original, Settings settings)
        {
            var trace = new ReviewTrace(original);
            string corrected = engine.ForReview(original, settings, trace);
            var automatic = trace.Changes(corrected);
            var merged = new List<ReviewChange>(automatic.Count);
            int next = 0;
            // Both streams are in document order. An automatic correction takes
            // precedence over a hint that would rewrite the same characters.
            foreach (var hint in ReviewHints.Find(original, settings))
            {
                while (next < automatic.Count && automatic[next].End <= hint.Start)
                    merged.Add(automatic[next++]);
                // Insertions at the same offset do not overlap as ranges.
                // An automatic comma already there wins over the entire hint.
                if (hint.After.Length != 0 && hint.After[0] == ',')
                {
                    if (merged.Count > 0 && merged[merged.Count - 1].End == hint.Start &&
                        merged[merged.Count - 1].After.EndsWith(",", StringComparison.Ordinal)) continue;
                    if (next < automatic.Count && automatic[next].Start == hint.End &&
                        automatic[next].After.StartsWith(",", StringComparison.Ordinal)) continue;
                }
                if (next < automatic.Count && automatic[next].Start < hint.End)
                {
                    // «одеть пальто» can become «Одеть» or «надеть» or «Надеть».
                    // Compose only a pure initial capital, with no other edits
                    // inside the phrase. Keep a single contiguous source span.
                    var edit = automatic[next];
                    if (edit.Start == hint.Start && edit.End <= hint.End && edit.Before.Length != 0 &&
                        edit.After == Corrector.UpperFirst(edit.Before) && hint.After.Length != 0 &&
                        (next + 1 == automatic.Count || automatic[next + 1].Start >= hint.End))
                    {
                        merged.Add(new ReviewChange(edit.Start, hint.Before, Corrector.UpperFirst(hint.Before),
                            edit.Category, edit.Reason, false, hint));
                        next++;
                    }
                    continue;
                }
                if (merged.Count == 0 || merged[merged.Count - 1].End <= hint.Start) merged.Add(hint);
            }
            while (next < automatic.Count) merged.Add(automatic[next++]);
            var review = new CorrectionReview(original, merged, settings.Exceptions);
            if (review.Result() != corrected) throw new InvalidOperationException("Не удалось сопоставить правки с текстом.");
            return review;
        }

        // Stage explicit word exclusions in this review only. Cancel discards
        // them, and removing one restores the user's earlier checkbox choices.
        internal bool ToggleException(ReviewChange edit)
        {
            // A hint may be suppressed by a different word in its context.
            // The "remove" action must undo that exact pending exclusion.
            string word = edit.BlockedBy ?? edit.ExceptionWord;
            if (word == null || Array.IndexOf(Choices, edit) < 0) return false;
            if (!pending.Remove(word))
            {
                // Same limit as the existing word list in the dictionary dialog.
                if (Exceptions.Length + (Exceptions.Length == 0 ? 0 : 2) + word.Length > 4096) return false;
                pending.Add(word);
            }
            Exceptions = originalExceptions;
            if (pending.Count != 0)
                Exceptions += (Exceptions.Length == 0 ? "" : ", ") + String.Join(", ", pending);
            var blocked = new HashSet<string>(pending, StringComparer.OrdinalIgnoreCase);
            foreach (var item in Choices)
            {
                item.BlockedBy = null;
                if (pending.Count == 0) continue;
                // A comma alone contains no words. Respect exclusions staged
                // for any of the words on which the suggestion depends.
                foreach (Match token in Words.Matches(item.Context))
                    if (blocked.Contains(token.Value))
                    {
                        item.BlockedBy = token.Value.ToLowerInvariant();
                        break;
                    }
            }
            return true;
        }

        internal string Result()
        {
            int start, length;
            return Result(null, out start, out length);
        }

        internal string Result(ReviewChange focus, out int start, out int length)
        {
            var result = new StringBuilder(Original.Length);
            int position = 0;
            start = length = 0;
            foreach (var edit in Changes)
            {
                bool advice = edit.Advice != null && edit.Advice.Included;
                string replacement = advice ? (edit.Included ? Corrector.UpperFirst(edit.Advice.After) : edit.Advice.After) :
                    edit.Included ? edit.After : edit.Before;
                if (focus != null && (edit == focus || edit.Advice == focus))
                {
                    start = result.Length + edit.Start - position;
                    length = replacement.Length;
                }
                if (!edit.Included && !advice) continue;
                result.Append(Original, position, edit.Start - position).Append(replacement);
                position = edit.End;
            }
            return result.Append(Original, position, Original.Length - position).ToString();
        }
    }

    // Only the explicit preview creates this map. A nonnegative entry is the
    // original UTF-16 offset of an untouched character. A negative entry names
    // the rule that produced a replacement. This follows the actual edits
    // through all passes using linear space, even with repeated words.
    internal sealed class ReviewTrace
    {
        internal enum Rule { Spelling = 1, Layout, Personal, Context, Capital, Punctuation, Grammar, Clause }
        private readonly string original;
        private readonly List<int> origins;
        private readonly Dictionary<int, string> grammar = new Dictionary<int, string>();
        private static readonly Regex Token = new Regex(@"\S+");
        private static readonly Regex Word = new Regex(@"[а-яёА-ЯЁ]+");
        internal int Length { get { return origins.Count; } }

        internal ReviewTrace(string text)
        {
            original = text;
            origins = new List<int>(text.Length);
            for (int i = 0; i < text.Length; i++) origins.Add(i);
        }

        private static bool InsideWord(string s, int i)
        {
            return i > 0 && i < s.Length && Char.IsLetter(s[i - 1]) && Char.IsLetter(s[i]);
        }

        internal void Replace(int start, string before, string after, Rule rule)
        {
            if (before == after) return;
            // Keep unchanged neighbours in context rules outside the edit, but
            // show a complete word for corrections such as «превет» → «привет».
            int left = 0, right = 0, n = Math.Min(before.Length, after.Length);
            while (left < n && before[left] == after[left]) left++;
            while (left > 0 && (InsideWord(before, left) || InsideWord(after, left))) left--;
            while (right < n - left && before[before.Length - right - 1] == after[after.Length - right - 1]) right++;
            while (right > 0 && (InsideWord(before, before.Length - right) || InsideWord(after, after.Length - right)))
                right--;
            start += left;
            int removed = before.Length - left - right;
            int added = after.Length - left - right;
            int mark = -(int)rule;
            if (rule == Rule.Capital && removed > 0 && origins[start] < 0) mark = origins[start];
            if (removed > added) origins.RemoveRange(start, removed - added);
            if (added > removed) origins.InsertRange(start, new int[added - removed]);
            for (int i = 0; i < added; i++) origins[start + i] = mark;
        }

        internal void Layout(string before, string after)
        {
            // LayoutCorrection maps keys one-to-one, preserving token offsets.
            foreach (Match token in Token.Matches(before))
                Replace(token.Index, token.Value, after.Substring(token.Index, token.Length), Rule.Layout);
        }

        internal void Sentence(int start, SentenceReport report)
        {
            // Sentence syntax can insert several commas or inflect several
            // words. Make each one separately selectable.
            string before = report.Text, after = report.Suggestion;
            var a = Word.Matches(before);
            var b = Word.Matches(after);
            if (a.Count != b.Count)
            {
                Replace(start, before, after, Rule.Grammar);
                return;
            }
            int source = 0, target = 0;
            for (int i = 0; i < a.Count; i++)
            {
                Replace(start + target, before.Substring(source, a[i].Index - source),
                    after.Substring(target, b[i].Index - target), Rule.Clause);
                Replace(start + b[i].Index, a[i].Value, b[i].Value, Rule.Grammar);
                // This is the last pass over complete sentences. Later edits
                // can only append the final mark, leaving these offsets valid.
                if (a[i].Value != b[i].Value && !String.IsNullOrEmpty(report.Note) && report.Note.Length <= 200)
                    grammar[start + b[i].Index] = report.Note;
                source = a[i].Index + a[i].Length;
                target = b[i].Index + b[i].Length;
            }
            Replace(start + target, before.Substring(source), after.Substring(target), Rule.Punctuation);
        }

        private ReviewChange Describe(int start, string before, string after, Rule rule, int target = -1)
        {
            string category, reason;
            switch (rule)
            {
                case Rule.Layout:
                    category = "Раскладка";
                    reason = "На русской раскладке эти клавиши дают знакомое слово.";
                    break;
                case Rule.Personal:
                    category = "Личный словарь";
                    reason = "В вашем словаре для этого слова задана замена.";
                    break;
                case Rule.Capital:
                    category = "Заглавная буква";
                    reason = "Предложение начинается с заглавной буквы.";
                    break;
                case Rule.Context:
                    category = "Сочетание слов";
                    reason = "Написание выбрано с учётом соседних слов и пробелов.";
                    break;
                case Rule.Grammar:
                    category = "Грамматика";
                    if (!grammar.TryGetValue(target, out reason))
                        reason = "Форма слова изменена с учётом согласования или управления.";
                    break;
                case Rule.Clause:
                    category = "Запятая";
                    reason = "Запятая разделяет части сложного предложения.";
                    break;
                case Rule.Punctuation:
                    category = "Пунктуация";
                    reason = after == "?" ? "В конце вопроса нужен вопросительный знак." :
                        after == "." ? "Точка завершает предложение." :
                        after == "," ? "По соседним словам здесь нужна запятая." :
                        after == " " ? "После знака препинания нужен пробел." :
                        before == " " && after == "" ? "Перед знаком препинания пробел не нужен." :
                        "Исправлены пробелы рядом со знаком препинания.";
                    break;
                default:
                    category = "Правописание";
                    reason = "Найдено подходящее словарное написание.";
                    break;
            }
            return new ReviewChange(start, before, after, category, reason, false);
        }

        private void AddChanges(List<ReviewChange> changes, string corrected, int source, int end, int target, int limit)
        {
            // A missing space before a misspelt word, or an adjacent comma,
            // must remain selectable even when there is no unchanged anchor.
            if (target + 1 < limit && origins[target] == -(int)Rule.Punctuation && corrected[target] == ' ')
            {
                changes.Add(Describe(source, "", " ", Rule.Punctuation));
                target++;
            }
            int tail = limit;
            while (tail > target && (origins[tail - 1] == -(int)Rule.Punctuation ||
                origins[tail - 1] == -(int)Rule.Clause)) tail--;
            if (tail == target) tail = limit;
            // In «думаеш.» → «думаешь?» the existing period belongs to
            // the punctuation choice, not to the adjacent spelling edit.
            bool replacePeriod = tail < limit && corrected[tail] == '?' && end > source && original[end - 1] == '.';
            if (replacePeriod) end--;
            // SpaceBeforeMark removes a single trailing space before the last mark.
            bool removeSpace = end > source + 1 && original[end - 1] == ' ' && tail > target &&
                Char.IsLetter(original[end - 2]) && Char.IsLetter(corrected[tail - 1]);
            int wordEnd = removeSpace ? end - 1 : end;
            string before = original.Substring(source, wordEnd - source);
            string after = corrected.Substring(target, tail - target);
            if (before != after)
                changes.Add(Describe(source, before, after, target == tail ? Rule.Punctuation : (Rule)(-origins[target]), target));
            if (removeSpace) changes.Add(Describe(wordEnd, " ", "", Rule.Punctuation));
            if (tail < limit)
                changes.Add(Describe(end, replacePeriod ? "." : "", corrected.Substring(tail, limit - tail), (Rule)(-origins[tail])));
        }

        internal List<ReviewChange> Changes(string corrected)
        {
            if (corrected.Length != origins.Count) throw new InvalidOperationException("Изменилась длина текста.");
            var changes = new List<ReviewChange>();
            int source = 0, target = 0;
            for (int i = 0; i <= origins.Count; i++)
            {
                int anchor = i == origins.Count ? original.Length : origins[i];
                if (anchor < 0) continue;
                if (anchor != source || target != i) AddChanges(changes, corrected, source, anchor, target, i);
                source = anchor + 1;
                target = i + 1;
            }
            return changes;
        }
    }
}
