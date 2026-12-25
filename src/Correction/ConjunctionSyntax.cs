using System;
using System.Collections.Generic;
using System.Linq;

namespace Pravka
{
    // Fixed expressions such as «то же самое» and «в то же время» are
    // already handled by RestoreSpaces. Here the adjacent words matter.
    internal static class ConjunctionSyntax
    {
        private static readonly HashSet<string> Subjects = new HashSet<string>(
            "я ты он она мы вы они".Split(' '));
        private static readonly HashSet<string> Prepositions = new HashSet<string>(
            "в на за про".Split(' '));
        private static readonly HashSet<string> Comparisons = new HashSet<string>(
            ("сделай сделайте сделал сделала сделали делай делайте делал делала делали делает делают " +
             "поступи поступите поступил поступила поступили поступает поступают выглядит выглядят").Split(' '));
        private static readonly HashSet<string> Anchors = new HashSet<string>(
            "раньше прежде всегда обычно тогда вчера и".Split(' '));
        private static readonly HashSet<string> Choices = new HashSet<string>(
            ("почитать посмотреть послушать купить заказать приготовить подарить выбрать надеть " +
             "поесть съесть выпить придумать нарисовать написать").Split(' '));

        internal static bool CanStart(string word)
        {
            return word == "чтобы" || Subjects.Contains(word) || Prepositions.Contains(word) ||
                Comparisons.Contains(word);
        }

        // In «я то же вижу» the pronoun «то» can be an object. Only join
        // when there is an agreeing intransitive verb and no competing reading.
        private static bool Intransitive(string pronoun, string verb)
        {
            var subject = Morphology.Analyze(pronoun).FirstOrDefault(s => s.Standard && s.Has("NPRO") && s.Has("nomn"));
            if (subject == null) return false;
            bool matched = false;
            foreach (var form in Morphology.Analyze(verb))
            {
                if (!form.Standard || form.Proper || form.Has("Abbr")) continue;
                if (!form.Has("VERB") || !form.Has("intr")) return false;
                if (!form.Has("indc") || form.Has("plur") != subject.Has("plur")) continue;
                if (form.Has("past"))
                {
                    if ((subject.Has("masc") && !form.Has("masc")) || (subject.Has("femn") && !form.Has("femn")))
                        continue;
                }
                else if (!form.Has(subject.Has("1per") ? "1per" : subject.Has("2per") ? "2per" : "3per")) continue;
                matched = true;
            }
            return matched;
        }

        internal static string Match(string original, string phrase, bool sentenceStart, bool sentenceEnd,
            bool punctuation = true)
        {
            if (phrase.Contains(" тоже "))
            {
                string[] words = phrase.Split(' ');
                if (words.Length == 3 && Prepositions.Contains(words[0]) && phrase != "в тоже время" &&
                    Morphology.Analyze(words[2]).Any(n => n.Standard && !n.Proper && !n.Has("Abbr") &&
                        n.Has("NOUN") && n.Has("inan") && n.Has("sing") && n.Has("neut") && n.Has("accs")))
                    return original.Insert(words[0].Length + 3, " ");
            }
            if (sentenceStart && phrase.Contains(" то же "))
            {
                string[] words = phrase.Split(' ');
                int gap = words[0].Length + 3;
                if (words.Length == 4 && Subjects.Contains(words[0]) &&
                    Char.IsUpper(original[gap - 1]) == Char.IsUpper(original[gap + 1]) &&
                    Intransitive(words[0], words[3])) return original.Remove(gap, 1);
            }
            // Wait for a comparison anchor. «Также как специалист» can
            // introduce an additional role, without any comparison at all.
            if (phrase.Contains(" также как "))
            {
                string[] words = phrase.Split(' ');
                if (words.Length == 4 && Comparisons.Contains(words[0]) &&
                    (Subjects.Contains(words[3]) || Anchors.Contains(words[3])))
                {
                    int start = words[0].Length + 1;
                    if (punctuation) original = original.Insert(start + 5, ",");
                    return original.Insert(start + 3, " ");
                }
            }
            // «Чтобы мне почитать книгу, ...» expresses a purpose. A single
            // space after the infinitive supplies no evidence of a question.
            if (sentenceStart && sentenceEnd && phrase.StartsWith("чтобы ", StringComparison.Ordinal))
            {
                string[] words = phrase.Split(' ');
                if (words.Length < 3 || (words[1] != "мне" && words[1] != "нам")) return null;
                if (words.Length == 4 && words[2] != "ещё" && words[2] != "еще") return null;
                string verb = words[words.Length - 1];
                if (Choices.Contains(verb) && Morphology.Analyze(verb).Any(v => v.Standard && v.Has("INFN") && v.Has("tran")))
                    return original.Insert(3, " ");
            }
            return null;
        }
    }
}
