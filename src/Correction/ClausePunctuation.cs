using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Pravka
{
    // Work on a complete sentence. Offsets always refer to the original text,
    // including existing commas and non-breaking spaces.
    internal sealed class ClausePunctuation
    {
        private static readonly Regex Sentence = new Regex(
            @"\A[а-яёА-ЯЁ]{1,40}(?:,?[ \u00a0][а-яёА-ЯЁ]{1,40}){2,31}[.!?…]*\z");
        private static readonly Regex Word = new Regex(@"[а-яёА-ЯЁ]+");
        private static readonly Regex Marker = new Regex(
            @"\b(?:если|хотя|когда|пока|поскольку|что|чтобы|как|чем|где|куда|откуда|почему|зачем|кто|котор[а-яё]+|и)\b",
            RegexOptions.IgnoreCase);
        private static readonly string[][] Phrases = {
            "несмотря на то что".Split(), "в то время как".Split(), "в случае если".Split(),
            "после того как".Split(), "до того как".Split(), "с тех пор как".Split(),
            "перед тем как".Split(), "для того чтобы".Split(), "вместо того чтобы".Split(),
            "потому что".Split(), "так как".Split(), "как только".Split(), "прежде чем".Split(),
            "даже если".Split(), "только если".Split(), "лишь если".Split()
        };
        private static readonly HashSet<string> Initial = new HashSet<string>(
            "если когда пока хотя поскольку чтобы".Split());
        private static readonly HashSet<string> Indirect = new HashSet<string>(
            "что как где куда откуда почему зачем кто".Split());
        private static readonly HashSet<string> Reporting = new HashSet<string>(
            ("говорить сказать сообщить сообщать писать написать узнать знать думать подумать считать " +
             "увидеть видеть слышать услышать заметить замечать помнить вспомнить забыть понимать понять " +
             "объяснять объяснить показать показывать рассказать спросить спрашивать уточнить решить " +
             "ожидать надеяться верить подтвердить выяснить выясниться оказаться чувствовать бояться " +
             "опасаться предполагать полагать договориться предупредить напомнить").Split());
        private static readonly HashSet<string> Joined = new HashSet<string>(
            "и а но или либо что чтобы если хотя когда не только даже лишь особенно именно".Split());

        private readonly string text;
        private readonly SyntaxWord[] words;
        private readonly int count;

        private ClausePunctuation(string sentence, SyntaxWord[] tokens)
        {
            text = sentence;
            words = tokens;
            count = tokens.Length;
        }

        internal static SentenceReport Analyze(string text, Settings settings, out bool statement)
        {
            statement = false;
            if (text.Length > Snapshot.Limit || !Sentence.IsMatch(text) || !Marker.IsMatch(text)) return null;
            var tokens = new List<SyntaxWord>();
            foreach (Match m in Word.Matches(text))
            {
                if (settings.ProtectedWord(m.Value)) return null;
                var word = new SyntaxWord(m);
                if (!word.NormalCase || word.Forms.Length == 0) return null;
                tokens.Add(word);
            }
            return new ClausePunctuation(text, tokens.ToArray()).Parse(out statement);
        }

        private string At(int i) { return i < 0 || i >= count ? "" : words[i].Lower; }
        private bool Has(int i, string feature)
        {
            return i >= 0 && i < count && words[i].Forms.Any(f => f.Has(feature));
        }
        private int Offset(int i) { return words[i - 1].Start + words[i - 1].Text.Length; }
        private bool Comma(int i) { return i > 0 && i < count && text[Offset(i)] == ','; }

        private bool Verb(int i)
        {
            return Has(i, "VERB") && At(i) != "есть" && !Has(i, "PREP") && !Has(i, "ADVB") &&
                ((!Has(i, "NOUN") && !Has(i, "ADJF")) || Has(i, "indc"));
        }

        private int Predicate(int start, int end, bool infinitive = false)
        {
            for (int i = start; i < end; i++)
                if (Verb(i) || (infinitive && Has(i, "INFN"))) return i;
            return -1;
        }

        private static bool Agrees(MorphReading subject, MorphReading verb)
        {
            if (subject.Has("plur") != verb.Has("plur")) return false;
            if (verb.Has("1per") || verb.Has("2per") || verb.Has("3per"))
                return verb.Has(subject.Has("1per") ? "1per" : subject.Has("2per") ? "2per" : "3per");
            if (verb.Has("plur") || subject.Has("1per") || subject.Has("2per")) return true;
            return verb.Has(subject.Has("masc") ? "masc" : subject.Has("femn") ? "femn" : "neut");
        }

        // Keep features of each reading together. An accusative noun followed
        // by a first-person verb is not the start of a new subject group.
        private bool Pair(int subject, int verb)
        {
            if (verb < 0 || subject < 0 || verb >= count || subject >= count) return false;
            return words[subject].Forms.Any(s => s.Has("nomn") &&
                (s.Has("NPRO") || s.Has("NOUN") || s.Lemma == "весь") &&
                words[verb].Forms.Any(v => (v.Has("indc") || v.Has("PRTS") || v.Has("ADJS")) && Agrees(s, v)));
        }

        private bool SubjectFirst(int i, int end, bool coordinated = false)
        {
            int verb = i + 1;
            while (verb < end && (At(verb) == "не" || At(verb) == "уже" || At(verb) == "тоже" ||
                At(verb) == "сразу" || At(verb) == "ещё" || At(verb) == "еще" || At(verb) == "бы")) verb++;
            if (verb >= end || Comma(verb) || !Pair(i, verb)) return false;
            // In «он сел и чай выпил» the second noun can be an object
            // of another verb with the original subject.
            return !coordinated || !Has(i, "accs") || !Has(verb, "tran") || !Pair(0, verb);
        }

        private int Conjunction(int i)
        {
            foreach (var phrase in Phrases)
            {
                if (phrase[0] != At(i)) continue;
                int j = 1;
                while (j < phrase.Length && phrase[j] == At(i + j) && !Comma(i + j)) j++;
                if (j == phrase.Length) return j;
            }
            if (At(i) == "хотя" && At(i + 1) == "бы") return 0;
            return Initial.Contains(At(i)) ? 1 : 0;
        }

        // The second clause needs its own subject and predicate, a clear
        // personal/imperative verb, or an explicit «если … то» boundary.
        private int MainStart(int marker, int length)
        {
            int start = marker + length;
            bool infinitive = At(start - 1) == "чтобы" || At(marker) == "прежде";
            int first = start;
            for (; first < count; first++)
            {
                if (Comma(first) || Initial.Contains(At(first)) || At(first) == "что") return -1;
                if (Verb(first) || (infinitive && Has(first, "INFN")) ||
                    (At(first) == "есть" && Has(first + 1, "nomn")) ||
                    (Has(first, "ADJS") && !Has(first, "ADVB") &&
                        (Pair(first - 1, first) || Pair(first + 1, first)))) break;
            }
            for (int i = first + 1; i < count; i++)
            {
                if (At(start - 1) == "если" && (At(i) == "то" || At(i) == "тогда") &&
                    (SubjectFirst(i + 1, count) || Verb(i + 1))) return i;
                if (At(i) == "или" || Marker.IsMatch(At(i))) break;
                if (Comma(i) && Predicate(i, count) >= 0) return i;
                if (At(i) == "не" && Verb(i + 1) && Has(i + 1, "impr") && !Has(i + 1, "NOUN")) return i;
                if (!Has(i - 1, "PREP") && !Has(i - 1, "CONJ") && !Joined.Contains(At(i - 1)) &&
                    (SubjectFirst(i, count) || (Verb(i) && !Has(i, "NOUN") &&
                        (Has(i, "impr") || Has(i, "1per") || Has(i, "2per"))))) return i;
                if (Comma(i) || Verb(i)) break;
            }
            return -1;
        }

        private int PredicateStart(int inner, int verb)
        {
            int start = verb;
            while (start > inner + 1 && !Comma(start) && (At(start - 1) == "не" || At(start - 1) == "уже" ||
                At(start - 1) == "очень" || At(start - 1) == "ещё" || At(start - 1) == "еще")) start--;
            if (start > inner + 1 && !Comma(start) && Has(start - 1, "NPRO") && Has(start - 1, "datv") &&
                !Has(start - 2, "PREP") && words[verb].Forms.Any(f => f.Lemma == "нравиться" ||
                    f.Lemma == "понравиться" || f.Lemma == "запомниться" || f.Lemma == "пригодиться")) start--;
            if (start > inner + 3 && !Comma(start) && At(start - 3) == "до" &&
                At(start - 2) == "сих" && At(start - 1) == "пор") start -= 3;
            return start;
        }

        private SentenceReport Relative(int which)
        {
            if (At(which) == "который" && (At(which + 1) == "раз" || At(which + 1) == "день" ||
                At(which + 1) == "год" || At(which + 1) == "час" || At(which + 1) == "месяц")) return null;
            int open = Has(which - 1, "PREP") ? which - 1 : which;
            int head = open - 1;
            if (head < 0 || Has(head, "PRCL") || (open != which && Comma(which)) ||
                !words[head].Forms.Any(n => n.Has("NOUN") && words[which].Forms.Any(w =>
                    w.Lemma == "который" && Agrees(n, w)))) return null;
            int inner = Predicate(which + 1, count);
            if (inner < 0) return null;
            int close = -1;
            if (Predicate(0, head) < 0 && Has(head, "nomn"))
            {
                for (int i = inner + 1; i < count; i++)
                {
                    if (Marker.IsMatch(At(i)) || At(i) == "или" || At(i) == "но" || At(i) == "а") break;
                    if (Pair(head, i) && !Has(i - 1, "PREP") && !Has(i, "ADVB") &&
                        !(words[i - 1].Forms.Any(f => f.Lemma == "быть") && !Verb(i)))
                    {
                        close = PredicateStart(inner, i);
                        break;
                    }
                    if (Comma(i) && At(i) != "не") break;
                }
            }
            return Report(open, close, "Главная часть", "Придаточная часть",
                "Придаточная часть относится к слову «" + words[head].Text + "».");
        }

        private SentenceReport Parse(out bool statement)
        {
            statement = false;
            int initial = Conjunction(0);
            if (initial > 0)
            {
                int main = MainStart(0, initial);
                if (main < 0) return null;
                statement = true;
                return Report(main, -1, "Придаточная часть", "Главная часть",
                    "Придаточная часть в начале предложения отделяется запятой.");
            }

            int and = -1;
            for (int i = 1; i < count - 1; i++)
            {
                if (At(i) == "и") { and = and == -1 ? i : -2; continue; }
                if (words[i].Forms.Any(f => f.Lemma == "который")) return Relative(i);
                int length = Conjunction(i);
                if (length == 0 && !Indirect.Contains(At(i))) continue;
                if (Joined.Contains(At(i - 1)) || (At(i) == "как" && At(i + 1) == "будто")) return null;
                int left = Predicate(0, i);
                if (left < 0) return null;
                if (At(i) == "пока" && (At(left) == "давай" || At(left) == "давайте")) return null;
                if (length == 0 && !words[left].Forms.Any(f => Reporting.Contains(f.Lemma)) &&
                    !(At(i) == "где" && At(i - 1) == "там") &&
                    !(At(i) == "что" && (At(i - 1) == "то" || At(i - 1) == "всё" || At(i - 1) == "все")))
                    return null;
                int right = i + Math.Max(1, length);
                if (At(right) == "угодно" || At(right) == "попало" ||
                    Predicate(right, count, At(right - 1) == "чтобы" || At(i) == "прежде") < 0) return null;
                if (At(i) == "так" && words[left].Forms.Any(f => f.Lemma == "сделать" ||
                    f.Lemma == "делать" || f.Lemma == "поступить" || f.Lemma == "поступать"))
                {
                    if (Has(right, "NPRO") && Has(right, "nomn"))
                        return Report(i + 1, -1, "Главная часть", "Придаточная часть",
                            "Слово «так» указывает на способ действия и остаётся в главной части.");
                    return null;
                }
                if (At(i) == "что" && (At(right) == "если" || At(right) == "когда"))
                {
                    int main = MainStart(right, 1);
                    if (main > 0)
                    {
                        bool paired = At(main) == "то";
                        return Report(i, main, "Главная часть", "Придаточная часть",
                            paired ? "В сочетании «что если … то» запятая ставится перед «то»." :
                                "Вложенная придаточная часть выделяется с двух сторон.", paired ? -1 : right);
                    }
                }
                return Report(i, -1, "Главная часть", "Придаточная часть",
                    "Придаточная часть отделяется от главной запятой.");
            }
            if (and >= 2 && !text.Contains("?") && (!text.Contains(",") ||
                (text.IndexOf(',') == Offset(and) && text.LastIndexOf(',') == Offset(and))) &&
                SubjectFirst(0, and) && SubjectFirst(and + 1, count, true))
                return Report(and, -1, "Первая часть", "Вторая часть",
                    "Союз «и» соединяет две части со своими подлежащими и сказуемыми.");
            return null;
        }

        private SentenceReport Report(int split, int second, string firstRole, string nextRole, string reason,
            int nested = -1)
        {
            var report = new SentenceReport { Text = text, Note = reason };
            var result = new StringBuilder(text);
            if (second > 0 && !Comma(second)) result.Insert(Offset(second), ',');
            if (nested > 0 && !Comma(nested)) result.Insert(Offset(nested), ',');
            if (!Comma(split)) result.Insert(Offset(split), ',');
            if (result.Length != text.Length) report.Suggestion = result.ToString();
            else report.Note = "Запятые на найденных границах уже стоят. " + reason;
            int start = words[nested > 0 ? nested : split].Start;
            int end = second > 0 ? Offset(second) : text.TrimEnd('.', '!', '?', '…').Length;
            if (second > 0 && At(split) != "что")
            {
                string main = text.Substring(0, Offset(split)) + " … " +
                    text.Substring(words[second].Start).TrimEnd('.', '!', '?', '…');
                report.Links.Add(new SyntaxLink(firstRole, main,
                    "Внутри главной части стоит придаточная."));
                report.Links.Add(new SyntaxLink(nextRole, text.Substring(start, end - start),
                    "Выделяется запятыми с обеих сторон."));
                return report;
            }
            report.Links.Add(new SyntaxLink(firstRole, text.Substring(0, Offset(split)),
                "Заканчивается перед словом «" + words[split].Text + "»."));
            report.Links.Add(new SyntaxLink(nextRole, text.Substring(start, end - start),
                second > 0 ? "За ней следует продолжение предложения." : "Завершает предложение."));
            if (second > 0)
                report.Links.Add(new SyntaxLink("Продолжение", text.Substring(words[second].Start).TrimEnd('.', '!', '?', '…'),
                    "Эта часть начинается после второй запятой."));
            return report;
        }
    }
}
