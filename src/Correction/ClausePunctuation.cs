using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using ClauseForm = Pravka.DomainLexicon.ClauseForm;

namespace Pravka
{
    // Work on a complete sentence. Offsets always refer to the original text,
    // including existing commas and non-breaking spaces.
    internal sealed partial class ClausePunctuation
    {
        private static readonly Regex Sentence = new Regex(
            @"\A[а-яёА-ЯЁ]{1,40}(?:,?[ \u00a0]{1,8}[а-яёА-ЯЁ]{1,40}){2,127}[.!?…]*\z");
        private static readonly Regex Word = new Regex(@"[а-яёА-ЯЁ]+");
        private static readonly Regex Marker = new Regex(
            @"\b(?:если|хотя|когда|пока|поскольку|что|чтобы|как|чем|где|куда|откуда|почему|зачем|кто|котор[а-яё]+|и)\b",
            RegexOptions.IgnoreCase);
        private static readonly string[][] Phrases = {
            "несмотря на то что".Split(), "в то время как".Split(), "в случае если".Split(),
            "после того как".Split(), "до того как".Split(), "с тех пор как".Split(),
            "перед тем как".Split(), "для того чтобы".Split(), "вместо того чтобы".Split(),
            "потому что".Split(), "так как".Split(), "как только".Split(), "как если бы".Split(), "прежде чем".Split(),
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
             "опасаться предполагать полагать договориться предупредить напомнить обещать пообещать " +
             "признаться признать передать выяснять уточнять ответить отвечать " +
             "проверить проверять попросить доказать удивиться обнаружить осознать представить " +
             "рассказывать догадаться наблюдать посмотреть обсуждать обсудить поговорить").Split());
        private static readonly HashSet<string> Predicatives = new HashSet<string>(
            "уверен уверена уверены ясно понятно важно интересно известно видно слышно жаль рад рада рады".Split());
        private static readonly HashSet<string> Joined = new HashSet<string>(
            "и а но или либо что чтобы если хотя когда не ни только даже лишь особенно именно".Split());

        private readonly string text;
        private readonly SyntaxWord[] words;
        private readonly int count;

        private ClausePunctuation(string sentence, SyntaxWord[] tokens)
        {
            text = sentence;
            words = tokens;
            count = tokens.Length;
        }

        internal static SentenceReport Analyze(string text, Settings settings, out bool statement, bool explain = false)
        {
            statement = false;
            if (text.Length > Snapshot.SentenceLimit || !Sentence.IsMatch(text) || !Marker.IsMatch(text)) return null;
            var tokens = new List<SyntaxWord>();
            foreach (Match m in Word.Matches(text))
            {
                if (settings.ProtectedWord(m.Value)) return null;
                var word = new SyntaxWord(m);
                // Terms without grammatical features can still occur inside a clause.
                if (!word.NormalCase || (word.Forms.Length == 0 && !DomainLexicon.IsNoun(word.Lower))) return null;
                tokens.Add(word);
            }
            var syntax = new ClausePunctuation(text, tokens.ToArray());
            if ((settings.Punctuation || explain) && syntax.DirectQuestion())
                return new SentenceReport { Text = text, Suggestion = text.Substring(0, text.Length - 1) + "?",
                    Note = "В конце прямого вопроса нужен вопросительный знак." };
            var report = syntax.Parse(out statement);
            if (report == null) return null;
            if (!explain && !settings.Punctuation) report.Suggestion = null;
            if (explain || (settings.Spelling && settings.Syntax)) syntax.ReportedAgreement(report, settings);
            return report;
        }

        // Only replace a single period in a complete direct question.
        // Keep the ending of «Я знаю, как ты думаешь.» and «Как ты думаешь...».
        private bool DirectQuestion()
        {
            return count == 3 && At(0) == "как" && At(1) == "ты" && At(2) == "думаешь" &&
                !Comma(1) && !Comma(2) && text.Substring(Offset(count)) == ".";
        }

        private string At(int i) { return i < 0 || i >= count ? "" : words[i].Lower; }
        private bool Has(int i, string feature)
        {
            if (i < 0 || i >= count) return false;
            if (words[i].Forms.Length != 0) return words[i].Forms.Any(f => f.Has(feature));
            ClauseForm form = DomainLexicon.ForClause(At(i));
            if (form == ClauseForm.Unknown) return false;
            return feature == "NOUN" || (feature == "nomn" && form != ClauseForm.FeminineObject) ||
                (feature == "accs" && form != ClauseForm.Feminine);
        }
        private int Offset(int i) { return words[i - 1].Start + words[i - 1].Text.Length; }
        private bool Comma(int i) { return i > 0 && i < count && text[Offset(i)] == ','; }

        private bool Verb(int i)
        {
            return Has(i, "VERB") && At(i) != "есть" && !Has(i, "PREP") && !Has(i, "ADVB") &&
                ((!Has(i, "NOUN") && !Has(i, "ADJF")) || Has(i, "indc"));
        }

        internal static bool Agrees(MorphReading subject, MorphReading verb)
        {
            if (subject.Has("plur") != verb.Has("plur")) return false;
            if (verb.Has("1per") || verb.Has("2per") || verb.Has("3per"))
                return verb.Has(subject.Has("1per") ? "1per" : subject.Has("2per") ? "2per" : "3per");
            if (verb.Has("plur") || subject.Has("1per") || subject.Has("2per")) return true;
            if (subject.Has("ms-f") || subject.Has("Ms-f")) return verb.Has("masc") || verb.Has("femn");
            return verb.Has(subject.Has("masc") ? "masc" : subject.Has("femn") ? "femn" : "neut");
        }

        private bool NounAgrees(int i, MorphReading other, bool subject)
        {
            if (words[i].Forms.Length != 0)
                return words[i].Forms.Any(s => (subject ? s.Has("nomn") &&
                    (s.Has("NPRO") || s.Has("NOUN") || s.Lemma == "весь") : s.Has("NOUN")) && Agrees(s, other));

            // «Домашку» can govern «которую» but cannot be the subject of «готова».
            ClauseForm form = DomainLexicon.ForClause(At(i));
            if (form == ClauseForm.Unknown || (subject && form == ClauseForm.FeminineObject) ||
                other.Has("1per") || other.Has("2per")) return false;
            if (other.Has("plur") || form == ClauseForm.Plural) return other.Has("plur") && form == ClauseForm.Plural;
            return other.Has("3per") || other.Has(form == ClauseForm.Masculine ? "masc" : "femn");
        }

        // Keep features of each reading together. An accusative noun followed
        // by a first-person verb is not the start of a new subject group.
        private bool Pair(int subject, int verb)
        {
            if (verb < 0 || subject < 0 || verb >= count || subject >= count) return false;
            return words[verb].Forms.Any(v => (v.Has("indc") || v.Has("PRTS") || v.Has("ADJS")) &&
                NounAgrees(subject, v, true));
        }

        // Never put a comma inside «мой брат» or «наша коллега».
        private int SubjectHead(int i)
        {
            if (i < 0 || !Has(i + 1, "NOUN") || Comma(i + 1)) return i;
            return words[i].Forms.Any(f => f.Has("ADJF") && f.Has("nomn") &&
                (f.Lemma == "мой" || f.Lemma == "твой" || f.Lemma == "наш" || f.Lemma == "ваш") &&
                NounAgrees(i + 1, f, true)) ? i + 1 : i;
        }

        // «Его» in «я его закрыл» is an object. The nominative readings
        // belong to the possessive adjective («его окно»).
        private bool ObjectPronoun(int i)
        {
            return Has(i, "NPRO") && !words[i].Forms.Any(f => f.Has("NPRO") && f.Has("nomn"));
        }

        private bool SubjectFirst(int i, int end, bool coordinated = false)
        {
            i = SubjectHead(i);
            int verb = i + 1;
            while (verb < end && verb - i <= 4 && !Comma(verb) &&
                (At(verb) == "не" || At(verb) == "уже" || At(verb) == "тоже" || At(verb) == "сразу" ||
                 At(verb) == "ещё" || At(verb) == "еще" || At(verb) == "бы" || At(verb) == "наконец" ||
                 At(verb) == "обязательно" || ObjectPronoun(verb))) verb++;
            if (verb >= end || Comma(verb) || !Pair(i, verb)) return false;
            // In «он сел и чай выпил» or «он сел и мой отчёт стал читать»
            // the second noun can be an object of a shared subject.
            if (!coordinated || !Has(i, "accs") || !Pair(SubjectHead(0), verb)) return true;
            if (Has(verb, "tran")) return false;
            for (int j = verb + 1; j < end && j <= verb + 3 && !Comma(j); j++)
                if (Has(j, "INFN")) return false;
            return true;
        }

        private bool InvertedClause(int i)
        {
            return Has(i + 1, "NOUN") && !Comma(i + 1) && Verb(i) && Has(i, "intr") &&
                !Has(i, "tran") && !Has(i, "NOUN") && Pair(i + 1, i);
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

        private int PredicateStart(int inner, int verb)
        {
            // An existing closing comma takes precedence over guesses about
            // which part a preceding adverb belongs to.
            for (int j = verb; j > inner; j--)
                if (Comma(j)) return j;
            int start = verb;
            while (start > inner + 1 && (At(start - 1) == "не" || At(start - 1) == "уже" ||
                At(start - 1) == "очень" || At(start - 1) == "ещё" || At(start - 1) == "еще" ||
                At(start - 1) == "теперь" || At(start - 1) == "наконец")) start--;
            if (start > inner + 1 && (At(start) == "ещё" || At(start) == "еще") &&
                (At(start - 1) == "всё" || At(start - 1) == "все")) start--;
            if (start > inner + 1 && !Comma(start) && Has(start - 1, "NPRO") && Has(start - 1, "datv") &&
                !Has(start - 2, "PREP") && words[verb].Forms.Any(f => f.Lemma == "нравиться" ||
                    f.Lemma == "понравиться" || f.Lemma == "запомниться" || f.Lemma == "пригодиться")) start--;
            if (start > inner + 3 && !Comma(start) && At(start - 3) == "до" &&
                At(start - 2) == "сих" && At(start - 1) == "пор") start -= 3;
            return start;
        }
    }
}
