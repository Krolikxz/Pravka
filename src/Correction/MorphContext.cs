using System;
using System.Collections.Generic;
using System.Linq;

namespace Pravka
{
    internal static class MorphContext
    {
        private static readonly HashSet<string> TimeUnits = new HashSet<string>(
            ("секунда минута час сутки день неделя месяц год квартал полугодие десятилетие век").Split(' '));

        private static bool Agrees(MorphReading modifier, MorphReading noun)
        {
            if (noun.Has("plur")) return modifier.Has("plur");
            return modifier.Has("sing") && noun.Has("sing") &&
                ((modifier.Has("masc") && noun.Has("masc")) || (modifier.Has("femn") && noun.Has("femn")) ||
                 (modifier.Has("neut") && noun.Has("neut")));
        }

        internal static bool IsDuration(string phrase)
        {
            if (!phrase.StartsWith("в течении ", StringComparison.Ordinal)) return false;
            string[] words = phrase.Split(' ');
            var nouns = Morphology.Analyze(words[words.Length - 1]);
            foreach (var noun in nouns)
            {
                if (!noun.Standard || !noun.Has("NOUN") || !noun.Has("gent") || !TimeUnits.Contains(noun.Lemma)) continue;
                if (words.Length == 3) return true;
                if (words.Length == 4 && Morphology.Analyze(words[2]).Any(m => m.Standard && m.Has("gent") &&
                    ((m.Has("ADJF") && Agrees(m, noun)) || (m.Has("NUMR") && noun.Has("plur"))))) return true;
            }
            return false;
        }

        private static bool Governs(MorphReading[] left, MorphReading noun)
        {
            foreach (var p in left)
            {
                if (!p.Standard) continue;
                if (p.Has("VERB") && noun.Has("ablt") && (p.Lemma == "закончиться" || p.Lemma == "завершиться" ||
                    p.Lemma == "окончиться" || p.Lemma == "обернуться")) return true;
                if (!p.Has("PREP")) continue;
                switch (p.Lemma)
                {
                    case "при": case "о": return noun.Has("loct");
                    case "в": case "на": return noun.Has("loct") || noun.Has("loc2") || noun.Has("accs");
                    case "с": return noun.Has("ablt") || noun.Has("gent");
                    case "за": case "под": return noun.Has("ablt") || noun.Has("accs");
                    case "над": case "перед": case "между": return noun.Has("ablt");
                    case "к": case "благодаря": return noun.Has("datv");
                    case "из": case "для": case "без": case "от": case "у": return noun.Has("gent");
                }
            }
            return false;
        }

        private static bool PredicateMatches(MorphReading subject, MorphReading form)
        {
            if (!subject.Standard || !subject.Has("nomn") || subject.Has("Abbr") ||
                !(subject.Has("NOUN") || subject.Has("NPRO"))) return false;
            if (form.Has("ADJS") || form.Has("PRTS") || form.Has("past")) return Agrees(form, subject);
            if (subject.Has("plur") != form.Has("plur")) return false;
            if (subject.Has("NOUN")) return form.Has("3per");
            return (subject.Has("1per") && form.Has("1per")) || (subject.Has("2per") && form.Has("2per")) ||
                (subject.Has("3per") && form.Has("3per"));
        }

        private static bool Supported(MorphReading form, MorphReading[] left, MorphReading[] earlier)
        {
            if (!form.Standard || form.Has("Abbr")) return false;
            if (form.Has("NOUN"))
            {
                if (Governs(left, form)) return true;
                return Governs(earlier, form) && left.Any(p => p.Standard && (p.Has("ADJF") || p.Has("PRTF")) &&
                    Agrees(p, form) && ((p.Has("loct") && form.Has("loct")) || (p.Has("ablt") && form.Has("ablt")) ||
                    (p.Has("gent") && form.Has("gent")) || (p.Has("datv") && form.Has("datv")) ||
                    (p.Has("accs") && form.Has("accs"))));
            }
            if (form.Has("ADJS") || form.Has("PRTS") || (form.Has("VERB") && form.Has("indc")))
            {
                var subjects = left.Any(p => p.Has("PRCL") && p.Lemma == "не") ? earlier : left;
                return subjects.Any(s => PredicateMatches(s, form));
            }
            return false;
        }

        // Show a hint only if exactly one analysis is supported. Preserve
        // every other reading in the dialog, even if it is less likely.
        internal static MorphReading Preferred(MorphReading[] readings, string previous, string earlier)
        {
            if (readings == null || readings.Length < 2 || previous == null) return null;
            var left = Morphology.Analyze(previous);
            var before = Morphology.Analyze(earlier);
            MorphReading only = null;
            foreach (var form in readings)
            {
                if (!Supported(form, left, before)) continue;
                if (only != null) return null;
                only = form;
            }
            return only;
        }

        internal static bool LikelyName(string previous)
        {
            if (String.IsNullOrEmpty(previous)) return false;
            return Morphology.Analyze(previous).Any(p => p.Standard && !p.Has("Abbr") &&
                ((Char.IsUpper(previous[0]) && (p.Has("Name") || p.Has("Patr"))) ||
                 (p.Has("NOUN") && p.Has("anim") && !p.Proper && p.Has("nomn"))));
        }

        // One supported reading already suffices to veto a destructive edit.
        internal static bool KeepWord(string original, string previous, string earlier)
        {
            if (previous == null || !Morphology.Available) return false;
            bool title = original.Length > 1 && Char.IsUpper(original[0]) && Char.IsLower(original[1]);
            if (title && LikelyName(previous)) return true;
            var forms = Morphology.Analyze(original);
            if (forms.Length == 0) return false;
            var left = Morphology.Analyze(previous);
            var before = Morphology.Analyze(earlier);
            return forms.Any(form => (!form.Proper || title) && Supported(form, left, before));
        }
    }
}
