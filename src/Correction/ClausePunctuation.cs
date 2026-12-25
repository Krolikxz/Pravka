using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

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

        internal static SentenceReport Analyze(string text, Settings settings, out bool statement)
        {
            statement = false;
            if (text.Length > Snapshot.SentenceLimit || !Sentence.IsMatch(text) || !Marker.IsMatch(text)) return null;
            var tokens = new List<SyntaxWord>();
            foreach (Match m in Word.Matches(text))
            {
                if (settings.ProtectedWord(m.Value)) return null;
                var word = new SyntaxWord(m);
                // A known domain noun may occur inside a clause even without
                // a morphology entry. Never infer its case or agreement here.
                if (!word.NormalCase || (word.Forms.Length == 0 && !DomainLexicon.IsNoun(word.Lower))) return null;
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
            while (verb < end && verb - i <= 4 && !Comma(verb) &&
                (At(verb) == "не" || At(verb) == "уже" || At(verb) == "тоже" || At(verb) == "сразу" ||
                 At(verb) == "ещё" || At(verb) == "еще" || At(verb) == "бы" || At(verb) == "наконец" ||
                 At(verb) == "обязательно" || (Has(verb, "NPRO") && !Has(verb, "nomn")))) verb++;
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
