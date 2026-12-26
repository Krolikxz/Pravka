using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Pravka
{
    // Both spellings can be real words. Require a governing construction
    // and a single dictionary result before replacing a verb.
    internal static class ReflexiveVerbs
    {
        private static HashSet<string> Words(string list)
        {
            return new HashSet<string>(list.Split(' '), StringComparer.Ordinal);
        }

        private static readonly HashSet<string> Modal = Words(
            "хочу хочешь хочет хотим хотите хотят нужно надо пора должен должна должно должны " +
            "можно нельзя необходимо следует придётся придется могу можешь можем можете могут " +
            "смогу сможешь сможет сможем сможете смогут хотел хотела хотели хочется " +
            "решил решила решили пытаюсь стараюсь надоело планирую планируем");
        private static readonly HashSet<string> Future = Words("буду будешь будет будем будете будут");
        private static readonly HashSet<string> OtherStarts = Words(
            "он она оно они это мне тебе ему ей нам вам им у всё все не хотелось");
        private static readonly HashSet<string> Modifier = Words(
            "не уже ещё еще снова срочно быстро хорошо лучше вовремя обязательно");
        private static readonly HashSet<string> BeforeSoon = Words("должен должна должно должны нужно надо необходимо");

        // «Надеюсь» can introduce a separate predicate even without a typed
        // comma, as in «надеюсь, запустится сервер».
        private static readonly HashSet<string> Governors = Words(
            "пытаться попытаться стараться намереваться собираться планировать хотеть решить согласиться " +
            "стремиться научиться постараться отказаться успеть попробовать");
        private static readonly HashSet<string> Adverbs = Words(
            "не уже сейчас скоро завтра сегодня быстро хорошо плохо снова автоматически обязательно");
        // An arbitrary inanimate noun can govern the infinitive itself
        // («желание встретиться», «время учиться»).
        private static readonly HashSet<string> DeviceSubjects = Words(
            "программа приложение устройство файл документ система браузер компьютер сервер телефон " +
            "ноутбук принтер страница окно сайт данные экран загрузка обновление процесс сборка " +
            "проверка установка тестирование сеанс сессия скрипт тест");
        // For terms missing from OpenCorpora, require both an explicit
        // subject form and an event verb. Never infer number from a suffix.
        private static readonly HashSet<string> SingleEvent = Words(
            "автотест бэкап бекап билд вебинар деплой созвон стендап");
        private static readonly HashSet<string> MultipleEvents = Words(
            "автотесты бэкапы бекапы билды вебинары деплои созвоны стендапы");
        private static readonly HashSet<string> EventVerbs = Words(
            "начаться начинаться завершиться завершаться закончиться заканчиваться запуститься запускаться " +
            "отмениться переноситься состояться остановиться продолжиться прерваться");

        private static readonly Regex Personal = new Regex(
            @"\A(?:(?:он|она|оно|это) )?(?:мне|тебе|ему|ей|нам|вам|им) (?:это )?(?:(?:очень|не|тоже) )?" +
            @"(?:по)?нравит(?<extra>ь)?ся(?: (?<action>учится|лечится|трудится|знакомится|готовится))?\z");
        private static readonly Regex Result = new Regex(
            @"\A(?:(?<owner>у) (?:меня|тебя|него|неё|нее|нас|вас|них)|вс[её]|это) " +
            @"(?:(?<modifier>не|вс[её]|обязательно) )?получит(?<extra>ь)ся(?: (?<action>[а-яё]+))?\z");
        private static readonly Regex EarlySubject = new Regex(
            @"\A(?:(?:он|она) (?:хорошо|плохо) (?:учиться|готовиться|лечиться)|они скоро вернуться)\z");
        private static readonly Regex School = new Regex(
            @"\A(?:он|она) учиться (?:в (?:школе|колледже|университете|институте|вузе)|на курсах)\z");

        internal static bool CanStart(string word)
        {
            return Modal.Contains(word) || Future.Contains(word) || OtherStarts.Contains(word);
        }

        internal static bool IsTarget(string word)
        {
            return word.EndsWith("тся", StringComparison.OrdinalIgnoreCase) ||
                word.EndsWith("ться", StringComparison.OrdinalIgnoreCase);
        }

        private static bool GovernsInfinitive(string[] words, bool sentenceStart)
        {
            int last = words.Length - 1;
            if (last > 2) return false;
            // «Нам пора вернуться», but «Школьная пора заканчивается».
            if (last == 2 && words[1] == "пора")
                return words[0] == "уже" || words[0] == "давно" || Morphology.Analyze(words[0]).Any(
                    r => r.Standard && !r.Has("Abbr") && r.Has("datv") && (r.Has("NPRO") || r.Has("NOUN")));
            if (words[0] == "пора" && !sentenceStart) return false;
            if (last == 2 && words[1] == "бы")
                return words[0] == "хотел" || words[0] == "хотела" || words[0] == "хотели" || words[0] == "хотелось";
            // Bare «может» can mean «возможно», e.g. «Может, получится».
            if (last == 2 && words[1] == "может")
                return words[0] == "не" || words[0] == "он" || words[0] == "она";
            if (last == 2 && words[1] == "скоро") return BeforeSoon.Contains(words[0]);
            if (last == 2 && !Modifier.Contains(words[1])) return false;
            if (Future.Contains(words[0]) || Modal.Contains(words[0])) return true;
            bool found = false;
            foreach (var form in Morphology.Analyze(words[0]))
            {
                if (!form.Standard || form.Has("Abbr")) continue;
                if (!form.Has("VERB") || !Governors.Contains(form.Lemma)) return false;
                found = true;
            }
            return found;
        }

        private static string Infinitive(string[] words, bool sentenceStart)
        {
            if (!GovernsInfinitive(words, sentenceStart)) return null;
            string word = words[words.Length - 1];
            bool future = Future.Contains(words[0]);
            var forms = Morphology.Analyze(word);
            // «Ошибится» is not a finite form (the verb is «ошибётся»).
            // For an unknown spelling, check the candidate in the dictionary.
            bool unknown = forms.Length == 0;
            // The bundled dictionary lacks the reflexive «запуститься».
            // Use only its two exact future forms, never a suffix guess.
            if (unknown && !future && (word == "запустится" || word == "запустятся")) return "запуститься";
            if (unknown) forms = Morphology.Analyze(AddSoftSign(word));
            string lemma = null;
            foreach (var form in forms)
            {
                if (!form.Standard) continue;
                if (unknown ? !form.Has("INFN") : !form.Has("VERB") || !form.Has("3per") || !form.Has("indc"))
                    return null;
                if ((future && !form.Has("impf")) || !form.Lemma.EndsWith("ться", StringComparison.Ordinal) ||
                    (lemma != null && lemma != form.Lemma)) return null;
                lemma = form.Lemma;
            }
            if (words[0] == "пора" && (lemma == "начаться" || lemma == "закончиться" ||
                lemma == "начинаться" || lemma == "заканчиваться" || lemma == "продолжаться")) return null;
            return lemma;
        }

        private static string Predicate(string[] words)
        {
            if (words.Length > 3 || (words.Length == 3 && !Adverbs.Contains(words[1]))) return null;
            bool? plural = null;
            var subjects = Morphology.Analyze(words[0]);
            if (subjects.Length == 0 && EventVerbs.Contains(words[words.Length - 1]))
            {
                if (SingleEvent.Contains(words[0])) plural = false;
                else if (MultipleEvents.Contains(words[0])) plural = true;
            }
            foreach (var s in subjects)
            {
                if (!s.Standard || !s.Has("nomn") || s.Has("Abbr")) continue;
                if (!(s.Has("NPRO") && s.Has("3per")) &&
                    !(s.Has("NOUN") && (s.Has("anim") || DeviceSubjects.Contains(s.Lemma)))) continue;
                if (s.Has("sing") == s.Has("plur") || (plural.HasValue && plural.Value != s.Has("plur"))) return null;
                plural = s.Has("plur");
            }
            if (!plural.HasValue) return null;
            string result = null;
            string word = words[words.Length - 1];
            var verbs = Morphology.Analyze(word);
            if (word == "запуститься" && verbs.Length == 0) return plural.Value ? "запустятся" : "запустится";
            foreach (var form in verbs)
            {
                if (!form.Standard) continue;
                string candidate = Morphology.ThirdPerson(form, plural.Value);
                if (candidate == null || (result != null && result != candidate)) return null;
                result = candidate;
            }
            return result;
        }

        private static string ReplaceLast(string original, int length, string replacement)
        {
            if (replacement == null) return null;
            int offset = original.Length - length;
            if (Char.IsUpper(original[offset]))
                replacement = Char.IsUpper(original[offset + 1]) ? replacement.ToUpperInvariant() :
                    Char.ToUpperInvariant(replacement[0]) + replacement.Substring(1);
            return original.Substring(0, offset) + replacement;
        }

        private static string AddSoftSign(string original)
        {
            return original.Insert(original.Length - 2, Char.IsUpper(original[original.Length - 1]) ? "Ь" : "ь");
        }

        internal static string Match(string original, string phrase, bool sentenceStart, bool sentenceEnd)
        {
            if (phrase.EndsWith("тся", StringComparison.Ordinal))
            {
                string[] words = phrase.Split(' ');
                string verb = Infinitive(words, sentenceStart);
                if (verb != null) return ReplaceLast(original, words[words.Length - 1].Length, verb);
            }
            if (!sentenceStart) return null;
            // Handle both errors in «мне нравиться учится» in a single pass.
            var personal = Personal.Match(phrase);
            if (personal.Success)
            {
                var extra = personal.Groups["extra"];
                string result = extra.Success ? original.Remove(extra.Index, 1) : original;
                if (personal.Groups["action"].Success) return AddSoftSign(result);
                return extra.Success ? result : null;
            }
            var outcome = Result.Match(phrase);
            if (outcome.Success)
            {
                var action = outcome.Groups["action"];
                if (action.Success ? Morphology.Analyze(action.Value).Any(a => a.Standard && a.Has("INFN")) :
                    sentenceEnd || !outcome.Groups["owner"].Success || outcome.Groups["modifier"].Success)
                    return original.Remove(outcome.Groups["extra"].Index, 1);
            }
            // Wait for evidence rather than rewriting the unfinished «Он учиться хочет».
            if (School.IsMatch(phrase)) return original.Remove(phrase.IndexOf("ься", StringComparison.Ordinal), 1);
            if (phrase.EndsWith("ться", StringComparison.Ordinal) && (sentenceEnd || EarlySubject.IsMatch(phrase)))
            {
                string[] words = phrase.Split(' ');
                return ReplaceLast(original, words[words.Length - 1].Length, Predicate(words));
            }
            return null;
        }
    }
}
