using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Pravka
{
    internal sealed class SyntaxLink
    {
        internal readonly string Role, Word, Detail;

        internal SyntaxLink(string role, string word, string detail)
        {
            Role = role;
            Word = word;
            Detail = detail;
        }
    }

    internal sealed class SentenceReport
    {
        internal string Text, Suggestion, Note, PunctuationOnly;
        internal readonly List<SyntaxLink> Links = new List<SyntaxLink>();
    }

    // Analyze complete sentences only. The dialog and the correction
    // engine use the same parse. No text is retained between calls.
    internal static class SentenceSyntax
    {
        private static readonly char[] Stops = ".!?…\r\n".ToCharArray();
        private static readonly Regex Simple = new Regex(
            @"\A[а-яёА-ЯЁ]{1,40}(?:[ \u00a0][а-яёА-ЯЁ]{1,40}){1,23}[.!?…]*\z");
        private static readonly Regex Word = new Regex(@"[а-яёА-ЯЁ]+");

        private static bool Space(char c) { return c == ' ' || c == '\u00a0' || c == '\t'; }

        internal static string Apply(string text, Settings settings, bool whole, bool atStart, bool doubleSpace,
            out bool statement, bool allowLong = false, ReviewTrace trace = null)
        {
            statement = false;
            int limit = text.Length;
            while (limit > 0 && Space(text[limit - 1])) limit--;
            if (limit == 0 || (!whole && !doubleSpace && Array.IndexOf(Stops, text[limit - 1]) < 0)) return text;
            var protection = new TextProtection(text);
            StringBuilder output = null;
            string punctuationOnly = null;
            int consumed = 0;
            for (int pos = 0; pos < limit; )
            {
                int start = pos;
                bool boundary = start == 0 ? atStart : Space(text[start]) ||
                    text[start - 1] == '\r' || text[start - 1] == '\n';
                int stop = text.IndexOfAny(Stops, start);
                int end = stop < 0 ? limit : stop;
                pos = stop < 0 ? limit : stop + 1;
                if (stop >= 0 && text[stop] != '\r' && text[stop] != '\n')
                {
                    while (pos < limit && ".!?…".IndexOf(text[pos]) >= 0) pos++;
                    end = pos;
                    if (pos < limit && !Char.IsWhiteSpace(text[pos])) continue;
                }
                if (!boundary || (!whole && end != limit)) continue;
                while (start < end && Space(text[start])) start++;
                while (end > start && Space(text[end - 1])) end--;
                if (end - start < 3 || end - start > Snapshot.SentenceLimit || protection.At(start) ||
                    protection.At(end - 1)) continue;
                string fragment = text.Substring(start, end - start);
                bool declarative = false;
                bool checkParts = settings.Punctuation || (settings.Spelling && settings.Syntax &&
                    fragment.IndexOf("что", StringComparison.OrdinalIgnoreCase) >= 0);
                var report = checkParts ? ClausePunctuation.Analyze(fragment, settings, out declarative) : null;
                if (end == limit) statement = declarative;
                if (report == null && settings.Spelling && settings.Syntax && Simple.IsMatch(fragment))
                    report = Analyze(fragment, settings);
                if (report == null || report.Suggestion == null) continue;
                if (!whole && report.PunctuationOnly != null)
                    punctuationOnly = text.Substring(0, start) + report.PunctuationOnly + text.Substring(end);
                if (output == null) output = new StringBuilder(text.Length);
                output.Append(text, consumed, start - consumed);
                if (trace != null) trace.Sentence(output.Length, report);
                output.Append(report.Suggestion);
                consumed = end;
            }
            if (output == null) return text;
            string result = output.Append(text, consumed, text.Length - consumed).ToString();
            if (whole) return result;
            // A word replacement must fit the normal short edit. Keep the
            // previously supported commas when a combined edit is too long.
            if (punctuationOnly != null && Edit.Difference(text, result) == null) result = punctuationOnly;
            var edit = allowLong ? Edit.SentenceDifference(text, result) : Edit.Difference(text, result);
            return edit == null ? text : result;
        }

        internal static SentenceReport Explain(string text, Settings settings)
        {
            text = (text ?? "").Trim();
            bool statement;
            var punctuation = ClausePunctuation.Analyze(text, settings, out statement, true);
            if (punctuation != null) return punctuation;
            if (text.Length > Snapshot.SentenceLimit)
                return new SentenceReport { Text = text, Note = "Длина предложения превышает " +
                    Snapshot.SentenceLimit + " символа. Выберите более короткое предложение." };
            if (!Simple.IsMatch(text))
                return new SentenceReport { Text = text, Note =
                    "Не удалось уверенно определить связи. Для проверки запятых выберите предложение " +
                    "до 128 слов, для проверки согласования — до 24 слов." };
            return Analyze(text, settings);
        }

        // Only an inflected word is new. Rescanning the whole sentence
        // could reapply a personal change the user just undid.
        internal static string ResolveForm(SyntaxWord word, Settings settings, List<string> reasons)
        {
            if (!settings.Spelling || settings.Replacements == PersonalReplacements.Empty) return word.Replacement;
            if (settings.Replacements.IsTarget(word.Lower)) return null;
            string replacement = Corrector.PersonalWord(word.Replacement, settings);
            if (replacement != word.Replacement)
                reasons.Add("Личный словарь заменяет «" + word.Replacement + "» на «" + replacement + "».");
            return replacement;
        }

        private static SentenceReport Analyze(string text, Settings settings)
        {
            var report = new SentenceReport { Text = text };
            var tokens = new List<SyntaxWord>();
            foreach (Match m in Word.Matches(text))
            {
                if (settings.ProtectedWord(m.Value))
                {
                    report.Note = "В предложении есть слово из списка исключений.";
                    return report;
                }
                var token = new SyntaxWord(m);
                if (!token.NormalCase || token.Forms.Length == 0)
                {
                    report.Note = "Не удалось надёжно разобрать слово «" + token.Text + "».";
                    return report;
                }
                tokens.Add(token);
            }
            var clause = new SyntaxClause(tokens.ToArray());
            if (!clause.Parse())
            {
                report.Note = clause.Reason ?? "Не удалось однозначно определить связи между словами. Текст сохранён.";
                return report;
            }
            var result = new StringBuilder(text);
            foreach (var token in tokens)
                report.Links.Add(new SyntaxLink(token.Role, token.Text, token.Detail));
            bool kept = false;
            for (int i = tokens.Count - 1; i >= 0; i--)
            {
                var t = tokens[i];
                if (t.Replacement == null) continue;
                string replacement = ResolveForm(t, settings, clause.Reasons);
                if (replacement == null) { kept = true; continue; }
                result.Remove(t.Start, t.Text.Length).Insert(t.Start, replacement);
            }
            if (clause.Reasons.Count > 0)
            {
                string corrected = result.ToString();
                if (corrected != text) report.Suggestion = corrected;
                report.Note = kept ? "Написание из личного словаря сохранено." : String.Join(" ", clause.Reasons);
            }
            else report.Note = clause.Reason ?? "В разобранных связях ошибок согласования и управления не найдено.";
            return report;
        }
    }

    internal sealed class SyntaxWord
    {
        internal readonly int Start;
        internal readonly string Text, Lower;
        internal readonly MorphReading[] Forms;
        internal readonly bool NormalCase;
        internal string Role, Detail, Replacement;

        internal SyntaxWord(Match token)
        {
            Text = token.Value;
            Start = token.Index;
            Lower = Text.ToLowerInvariant();
            NormalCase = Text == Lower || Text == Text.ToUpperInvariant() ||
                Text == Char.ToUpperInvariant(Lower[0]) + Lower.Substring(1);
            Forms = Morphology.Analyze(Lower).Where(r => r.Standard && !r.Has("Abbr") &&
                !r.Has("Arch") && !r.Has("Infr")).ToArray();
        }

        internal void Describe(string role, string detail)
        {
            Role = role;
            Detail = detail;
        }

        // Every viable source reading must yield the same spelling.
        internal bool Change(IEnumerable<MorphReading> sources, params string[] features)
        {
            string unique = null;
            foreach (var source in sources)
            {
                string form = Morphology.Inflect(source, features);
                if (form == null || (unique != null && form != unique)) return false;
                unique = form;
            }
            if (unique == null || unique == Lower) return false;
            if (Text == Text.ToUpperInvariant()) unique = unique.ToUpperInvariant();
            else if (Char.IsUpper(Text[0])) unique = Char.ToUpperInvariant(unique[0]) + unique.Substring(1);
            Replacement = unique;
            return true;
        }
    }
}
