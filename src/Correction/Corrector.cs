using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

namespace Pravka
{
    internal sealed class Corrector
    {
        private readonly WindowsSpelling dictionary;
        private static readonly Dictionary<string, string> Known = LoadWords();
        private static readonly HashSet<string> Corrections = new HashSet<string>(Known.Values, StringComparer.Ordinal);
        private static readonly LayoutCorrection Layout = new LayoutCorrection(Known);
        // A partially joined phrase of N words has at most N - 1 input tokens.
        private static readonly int MaxFragments = Math.Max(ContextSpelling.MaxWords, Known.Values.Max(p => p.Count(c => c == ' ')));
        private static readonly HashSet<string> PhraseStarts = IndexPhraseStarts();
        private const RegexOptions Insensitive = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
        // A word in an identifier, a URL, a handle or a compound isn't a replacement target.
        private const string WordStart = @"(?<![\p{L}\p{M}\d_@#$/\\\-])";
        private const string WordEnd = @"(?![\p{L}\p{M}\d_@#/\\\-])";
        private const string RussianWord = @"[а-яёА-ЯЁ]+";
        private static readonly Regex Word = new Regex(WordStart + RussianWord + WordEnd);
        private static readonly Regex EmphasizedWord = new Regex(Word.ToString() + Emphasis("_") + Emphasis("__"));

        // Only allow an underscore as a boundary if the same delimiter also
        // bounds the other end of the phrase. Never split snake_case. Look
        // through a short run of prose, not across lines or other delimiters.
        private static string Emphasis(string marker)
        {
            string start = WordStart + marker, end = marker + WordEnd;
            const string prose = @"[\p{L}\p{M}\d ,;:!?…«»—–.\u00a0-]{0,255}";
            const string separator = @"[ ,;:!?….\u00a0]";
            return "|(?<=" + start + ")" + RussianWord + "(?=(?:" + separator + prose + @"(?<!\s))?" + end + ")" +
                "|(?<=" + separator + ")(?=" + RussianWord + end + ")(?<=" + start + @"\p{L}" + prose +
                separator + ")" + RussianWord;
        }
        private static readonly Regex Capital = new Regex(@"(?:^|[\r\n]|[.?!…][ \u00a0]+)[ \t\u00a0«„“""(]*$");
        private static readonly Regex Abbreviation = new Regex(
            @"\b(?:см|ср|напр|рис|табл|стр|разд|пп|подп|гл|им|ул|пер|просп|кв|др|т\.[ \u00a0]*[чекндп])$", Insensitive);
        private static readonly Regex Initials = new Regex(@"\b[А-ЯЁ]\.[ \u00a0]*[А-ЯЁ]$");
        private static readonly Regex NameAndInitial = new Regex(@"\b[А-ЯЁ][а-яё]{2,}[ \u00a0][А-ЯЁ]$");
        private static readonly Regex LetterLabel = new Regex(
            @"\b(?:букв[ауыое]|литер[ауыое]|групп[ауыое]|класс|пункт|вариант|план|точк[аиуе]|витамин|категори[яию])$", Insensitive);
        private static readonly Regex UpperLetterLabel = new Regex(
            @"\b(?:от|до|есть|столб(?:ец|ц(?:[аеу]|ом))|марк[аиуе]|строк[аиуе]|приложени[еяию]|" +
            @"(?:класс|пункт|вариант|план|ответ|проект|этап|раздел|блок|тип|сектор|код|город|ряд|объект|корпус)(?:[аеу]|ом)?)$", Insensitive);
        private const string NoModifier = @"(?:одно|сво[её]|маленькое|небольшое|большое|важное|серь[её]зное|существенное)";
        private static readonly Regex NominalNo = new Regex(
            @"(?:^|[.?!…:][ \u00a0]+)(?:есть|" + NoModifier + @")$|\b(?:никаких|без(?:[ \u00a0]всяких)?|ни[ \u00a0]одного|" +
            @"(?:тут|здесь|но|у[ \u00a0](?:меня|тебя|него|не[её]|нас|вас|них))[ \u00a0]есть|" +
            @"(?:есть|было|будет|нашлось|осталось|возникло|появилось|ещ[её]|только|одно|тут|здесь|нас|меня|них|и)(?:[ \u00a0]" +
            NoModifier + @"){1,2})$", Insensitive);
        private static readonly Regex Question = new Regex(
            @"^(?:(?:привет|здравствуй(?:те)?|добрый (?:день|вечер)|(?:под)?скажи(?:те)?(?:, пожалуйста)?)[,!: ]+)?" +
            @"(?:(?:а |ну )?(?:как|когда|где|почему|зачем|кто|что|сколько|куда|откуда|какой|какая|какие|какое|чей|чья|знаешь|сможешь|можешь|можете|можно ли|есть ли|неужели)\s+\S.*" +
            @"|(?:а |ну )?в смысле|во сколько(?:\s+\S.*)?|в ч[её]м (?:дело|смысл|проблема|разница)|" +
            @"(?:ты|вы|он|она|они) (?:где|как|тут|здесь|дома|придёшь|придешь|будешь|будете|свободен|свободна|готов|готова|готовы|сможешь|можешь|можете))$", Insensitive);
        private static readonly Regex Greeting = new Regex(
            @"(?:^|[.!?\r\n]\s*)(?:привет(?:ик)?|здравствуй(?:те)?|доброе утро|добрый (?:день|вечер))$", Insensitive);
        private static readonly Regex BeforeChto = new Regex(
            @"\b(?:дума(?:ю|ешь|ет|ем|ете|ют|л[аи]?)|зна(?:ю|ешь|ет|ем|ете|ют|л[аи]?)|помню|считаю|считаешь|вижу|видел[аи]?|слышал[аи]?|слышно|казалось|кажется|понял[аи]?|понимаю|понимаешь|верю|уверен[аы]?|надеюсь|рад[аы]?|жаль|обидно|главное|спасибо|благодарю|извини(?:те)?|прости(?:те)?|сказал[аи]?|скажи(?:те)?|говорю|говорит|говорил[аи]?|написал[аи]?|думал[аи]?|хорошо|плохо|важно|правда|оказалось|получается|дело в том|за то|о том|для того)$", Insensitive);
        // «Сказал что попало» and «скажи что угодно» have no subordinate
        // clause. Wait one more word for verbs that can take such an object.
        private static readonly Regex WaitAfterChto = new Regex(
            @"\b(?:скажи(?:те)?|сказал[аи]?|говор(?:ю|ит|ил[аи]?)|написал[аи]?|знаю|вижу|видел[аи]?|понял[аи]?)$", Insensitive);
        private static readonly Regex BeforeQuestionWord = new Regex(
            @"\b(?:знаю|знаешь|знаете|думаешь|скажи(?:те)?|подскажи(?:те)?|расскажи(?:те)?|напиши(?:те)?|сообщи(?:те)?|спросил[аи]?|помню|понимаю|объясни(?:те)?|интересно|посмотри(?:те)?|увидел[аи]?|узнаю|хочу узнать)$", Insensitive);
        private static readonly Regex BeforePlease = new Regex(
            @"\b(?:скажи|напиши|подскажи|пришли|помоги|сделай|проверь|ответь|дай|покажи|объясни|позвони|передай|посмотри|извини|прости)(?:те)?$", Insensitive);
        private static readonly Regex Intro = new Regex(
            @"(?:^|[.!?\r\n]\s*)(?:конечно(?: же)?|к сожалению|к счастью|во-первых|во-вторых|кстати|например|по-моему|пожалуйста)$", Insensitive);
        private static readonly Regex LastSentence = new Regex(@"[^.?!…\r\n]*$");
        private const string Delimiter = @"(?:[,:;…]|\.{1,3}|[!?]{1,3})";
        private static readonly Regex OnlyBoundary = new Regex(@"^ ?" + Delimiter + @"?[ \u00a0]{0,2}\z");
        private static readonly Regex SpaceBeforeMark = new Regex(
            @"(?<=[а-яёА-ЯЁ]) (" + Delimiter + @")([ \u00a0]?)\z");
        private static readonly Regex RussianEnd = new Regex(@"[а-яёА-ЯЁ]$");

        public Corrector(WindowsSpelling windows) { dictionary = windows; }

        private static HashSet<string> IndexPhraseStarts()
        {
            var starts = new HashSet<string>(StringComparer.Ordinal);
            foreach (string phrase in Known.Values)
            {
                if (phrase.IndexOf(' ') < 0) continue;
                string[] words = phrase.Replace('ё', 'е').Split(' ');
                string prefix = "";
                for (int i = 0; i < words.Length - 1; i++)
                {
                    prefix += words[i];
                    starts.Add(prefix);
                }
            }
            return starts;
        }

        private static Dictionary<string, string> LoadWords()
        {
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("ru.txt"))
            using (var reader = new StreamReader(stream, Encoding.UTF8))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (line.Length == 0 || line.StartsWith("#")) continue;
                    string[] parts = line.Split('=');
                    foreach (var typo in parts[1].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                        result.Add(typo, parts[0]);
                }
            }
            return result;
        }

        private static string Previous(string text, MatchCollection matches, int index, bool atStart,
            TextProtection protection, Settings settings)
        {
            if (index <= 0) return null;
            Match previous = matches[index - 1];
            int end = previous.Index + previous.Length;
            if (matches[index].Index != end + 1 || !Space(text[end]) || (previous.Index == 0 && !atStart) ||
                protection.At(previous.Index) || settings.ProtectedWord(previous.Value)) return null;
            return previous.Value;
        }

        private static bool AtCaret(string text, int end)
        {
            // A stray space, up to three punctuation marks and two trailing spaces.
            return text.Length - end <= 6 && OnlyBoundary.IsMatch(text.Substring(end));
        }

        internal static string PersonalWord(string original, Settings settings)
        {
            if (original.Length < 2 || original.Length > 40 || settings.ProtectedWord(original)) return original;
            string lower = original.ToLowerInvariant(), replacement;
            if (!settings.Replacements.TryGet(lower, out replacement) || settings.ProtectedWord(replacement))
                return original;
            if (original == lower) return replacement;
            if (original == original.ToUpperInvariant()) return replacement.ToUpperInvariant();
            return original == UpperFirst(lower) ? UpperFirst(replacement) : original;
        }

        private string Spell(string text, MatchCollection matches, int index, bool atStart,
            TextProtection protection, Settings settings)
        {
            string original = matches[index].Value;
            if (!settings.Spelling || original.Length < 3 || original.Length > 40) return original;
            string lower = original.ToLowerInvariant();
            bool caps = original.ToUpperInvariant() == original;
            if (original != lower && !caps && original != UpperFirst(lower)) return original;
            string fixedWord;
            if (settings.Replacements.IsTarget(lower) || settings.Replacements.IsSource(lower)) return original;
            if (Known.TryGetValue(lower, out fixedWord))
            {
                string previous = Previous(text, matches, index, atStart, protection, settings);
                if (previous != null && MorphContext.KeepWord(original, previous,
                    Previous(text, matches, index - 1, atStart, protection, settings))) return original;
            }
            else
            {
                if (dictionary == null || !settings.Windows || caps || Corrections.Contains(lower) ||
                    DomainLexicon.Accepts(lower)) return original;
                if (Morphology.Analyze(lower).Any(r => r.Standard && !r.Has("Abbr"))) return original;
                if (Char.IsUpper(original[0]) && MorphContext.LikelyName(
                    Previous(text, matches, index, atStart, protection, settings))) return original;
                // Ask about the original spelling, including its initial capital.
                // Lowercasing a correctly typed name could turn it into an error.
                fixedWord = dictionary.Suggest(original);
            }
            if (caps) return fixedWord.ToUpperInvariant();
            return Char.IsUpper(original[0]) ? UpperFirst(fixedWord) : fixedWord;
        }

        internal static string UpperFirst(string word)
        {
            return Char.ToUpperInvariant(word[0]) + word.Substring(1);
        }

        internal static bool StartsSentence(string context, string word)
        {
            Match boundary = Capital.Match(context);
            if (!boundary.Success) return false;
            if (boundary.Index == 0 || context[boundary.Index] != '.') return true;
            string left = context.Substring(0, boundary.Index);
            // A dot inside «т. ч.» or after «см.» need not end a sentence.
            if (word.Length == 1 && "чекндп".Contains(word) && Regex.IsMatch(left, @"\bт$", Insensitive)) return false;
            if (Regex.IsMatch(left, @"\b[гдпс]$")) return false;
            if (Abbreviation.IsMatch(left)) return Regex.IsMatch(left, @"\d[ \u00a0]*см$", Insensitive);
            if (Initials.IsMatch(left)) return false;
            if (!NameAndInitial.IsMatch(left)) return true;
            string name = left.Substring(0, left.Length - 2);
            return LetterLabel.IsMatch(name) || UpperLetterLabel.IsMatch(name);
        }

        private static bool Comma(string left, string word, bool letterA)
        {
            if (left.Length == 0 || !RussianEnd.IsMatch(left)) return false;
            if (Greeting.IsMatch(left) && word != "и" && word != "от" && word != "из" && word != "всем") return true;
            if (Intro.IsMatch(left) && word != "же") return true;
            if (left.EndsWith(", пожалуйста", StringComparison.OrdinalIgnoreCase)) return true;
            // A whole context match can arrive here as one unit ("Да он стл").
            if (Regex.IsMatch(left, @"(?:^|[.!?\r\n]\s*)(?:да|нет)$", Insensitive) &&
                Regex.IsMatch(word, @"^(?:я|мы|он|она|они|вы|ты|это|мне|спасибо)(?:[ \u00a0]|$)")) return true;
            if (word == "когда" && Regex.IsMatch(left, @"\b(?:приду|напишу|позвоню|вернусь|скажу|сообщу|приеду|выйду|отвечу)$", Insensitive))
                return true;
            if (word == "пожалуйста") return BeforePlease.IsMatch(left);
            if (word == "что") return BeforeChto.IsMatch(left) && !WaitAfterChto.IsMatch(left);
            if (word == "когда" || word == "где" || word == "куда" ||
                word == "почему" || word == "сколько" || word == "зачем" || word == "кто")
                return BeforeQuestionWord.IsMatch(left);
            // Do not insert a comma before the next word disambiguates "за то, что".
            if (word == "зато") return !Regex.IsMatch(left, @"\b(?:спасибо|благодарю|благодарим)$", Insensitive);
            if (word == "но") return !NominalNo.IsMatch(left);
            if (word == "однако") return true;
            if (word == "а") return !letterA && !LetterLabel.IsMatch(left);
            if (word == "чтобы") return !Regex.IsMatch(left, @"\b(?:лишь|только|не|вместо|и|а|но|то|того|тем|что|или)$", Insensitive);
            if (word == "если") return !Regex.IsMatch(left, @"\b(?:даже|только|особенно|и|а|но|ведь|лишь|что|чтобы|как|случае|разве|ну|или|либо|когда|хотя|ни)$", Insensitive);
            // Wait for the rest of «хотя бы», «в который раз» and relative clauses.
            return false;
        }

        private static bool Space(char c) { return c == ' ' || c == '\u00a0'; }

        // Match only missing spaces. An existing boundary inside a correct word
        // (e.g. "наса момделе") must never be moved. Preserve case and NBSPs.
        private static string RestoreSpaces(string input, string phrase)
        {
            var result = new StringBuilder(phrase.Length);
            int pos = 0;
            foreach (char c in phrase)
            {
                if (c == ' ')
                {
                    result.Append(pos < input.Length && Space(input[pos]) ? input[pos++] : ' ');
                    continue;
                }
                if (pos == input.Length || Space(input[pos])) return null;
                char typed = input[pos++];
                char lower = Char.ToLowerInvariant(typed);
                if (lower != c && !(lower == 'е' && c == 'ё')) return null;
                result.Append(Char.IsUpper(typed) ? Char.ToUpperInvariant(c) : c);
            }
            return pos == input.Length ? result.ToString() : null;
        }

        private static bool HasReflexiveTarget(MatchCollection matches, int first)
        {
            for (int k = first + 1; k < matches.Count && k <= first + 2; k++)
            {
                string word = matches[k].Value, replacement;
                if (ReflexiveVerbs.IsTarget(word) || (word.EndsWith("тса", StringComparison.OrdinalIgnoreCase) &&
                    Known.TryGetValue(word.ToLowerInvariant(), out replacement) && ReflexiveVerbs.IsTarget(replacement)))
                    return true;
            }
            return false;
        }

        private static bool JoinedWish(string word)
        {
            return word == "хотелосьбы" || word == "хотелбы";
        }

        private string FindPhrase(string text, MatchCollection matches, int first,
            bool whole, bool atStart, Settings settings, TextProtection protection, out int last)
        {
            last = first;
            string best = null;
            string key = "";
            int start = matches[first].Index, end = start;
            string initial = matches[first].Value.ToLowerInvariant();
            // Avoid parsing every word as a possible subject or modal verb.
            bool contextual = ContextSpelling.CanStart(initial) || HasReflexiveTarget(matches, first);
            if (!contextual && !PhraseStarts.Contains(initial.Replace('ё', 'е'))) return null;
            bool clause = false;
            string leading = null;
            for (int j = first; j < matches.Count && j - first < MaxFragments; j++)
            {
                Match part = matches[j];
                if (j != first && (part.Index != end + 1 || !Space(text[end])))
                {
                    // A previous keystroke can already have inserted the comma in "важно, что".
                    if (j != first + 1 || !ContextSpelling.CanPrecedeClause(initial) ||
                        part.Index != end + 2 || text[end] != ',' || !Space(text[end + 1])) break;
                    clause = true;
                }
                end = part.Index + part.Length;
                string original = part.Value, lower = j == first ? initial : original.ToLowerInvariant();
                if (original != lower && original != UpperFirst(lower) && original != original.ToUpperInvariant()) break;
                if (settings.ProtectedWord(original) || protection.At(part.Index) ||
                    settings.Replacements.IsSource(lower)) break;
                // In the editor, fix a misspelt governor or subject first,
                // just as when the user types one word at a time.
                string replacement;
                if (whole && contextual && j == first && Known.TryGetValue(initial, out replacement) &&
                    !settings.ProtectedWord(replacement) &&
                    (ReflexiveVerbs.CanStart(replacement) || JoinedWish(initial) ||
                     (replacement.IndexOf(' ') < 0 && HasReflexiveTarget(matches, first))))
                    leading = PersonalWord(Spell(text, matches, first, atStart, protection, settings), settings);
                key += lower.Replace('ё', 'е');
                if (j == first || (!whole && j != matches.Count - 1)) continue;

                if (contextual && j - first < ContextSpelling.MaxWords)
                {
                    string fragment = leading == null ? text.Substring(start, end - start) :
                        leading + text.Substring(start + initial.Length, end - start - initial.Length);
                    string expandedWish = null;
                    // Resolve the final token before checking context, including
                    // the missing space in «так же хотелосьбы».
                    if (Known.TryGetValue(lower, out replacement) && !settings.ProtectedWord(replacement) &&
                        ((j == first + 1 && ContextSpelling.IsEndCommand(initial)) ||
                         (j == first + 2 && initial == "так" && JoinedWish(lower)) ||
                         (ReflexiveVerbs.IsTarget(replacement) && replacement.IndexOf(' ') < 0 &&
                          !settings.Replacements.IsSource(replacement) && !settings.Replacements.IsTarget(replacement))))
                    {
                        string corrected = Spell(text, matches, j, atStart, protection, settings);
                        fragment = fragment.Substring(0, fragment.Length - original.Length) + PersonalWord(corrected, settings);
                        if (JoinedWish(lower) && corrected != original) expandedWish = corrected;
                    }
                    string correction = ContextSpelling.Match(fragment, text, start, end, atStart, whole, settings);
                    if (correction != null)
                    {
                        best = correction;
                        last = j;
                        // Leave an unchanged suffix for the next rule, e.g.
                        // «так же хотелось бы» + «хотелось бы встретится».
                        if (whole && j + 1 < matches.Count)
                        {
                            for (int k = first + 1; k <= j; k++)
                            {
                                bool expanded = k == j && expandedWish != null;
                                if (!expanded && !ContextSpelling.CanStart(matches[k].Value.ToLowerInvariant())) continue;
                                int separator = matches[k].Index - 1;
                                string suffix = expanded ? text[separator] + expandedWish : text.Substring(separator, end - separator);
                                if (suffix.Length >= correction.Length || !correction.EndsWith(suffix, StringComparison.Ordinal)) continue;
                                best = correction.Substring(0, correction.Length - suffix.Length);
                                last = k - 1;
                                break;
                            }
                        }
                        continue;
                    }
                }
                string phrase;
                if (clause || !Known.TryGetValue(key, out phrase) || phrase.Length <= end - start) continue;
                string restored = RestoreSpaces(text.Substring(start, end - start), phrase);
                if (restored == null) continue;
                best = restored;
                last = j;
            }
            // A personal target may give its neighbour context, but the
            // phrase rule must not replace the target itself (e.g. «он стл»).
            if (best != null && settings.Replacements != PersonalReplacements.Empty)
            {
                for (int k = first; k <= last; k++)
                {
                    string token = matches[k].Value;
                    if (settings.Replacements.IsTarget(token.ToLowerInvariant()) &&
                        !Word.Matches(best).Cast<Match>().Any(m => m.Value == token))
                    {
                        last = first;
                        return null;
                    }
                }
            }
            return best;
        }

        private static string AddComma(string prefix, string original, Settings settings, bool initial)
        {
            if (prefix.Length == 0) return prefix;
            char space = prefix[prefix.Length - 1];
            if (space != ' ' && space != '\u00a0') return prefix;
            string left = prefix.Substring(0, prefix.Length - 1);
            string word = original.ToLowerInvariant();
            // In capitals «СТОЛБЕЦ А» can be a label or the beginning of «СТОЛБЕЦ А ЗАТЕМ».
            if (left.Length > 2 && Space(left[left.Length - 2]) &&
                left.EndsWith("а", StringComparison.OrdinalIgnoreCase) && !settings.ProtectedWord("а") &&
                Regex.IsMatch(word, @"^(?:затем|потом|также|именно|я|ты|он|она|мы|вы|они)$"))
            {
                string previous = left.Substring(0, left.Length - 2);
                bool upper = left.EndsWith("А", StringComparison.Ordinal);
                if (!upper || (Char.IsUpper(previous[previous.Length - 1]) && previous.IndexOf(' ') >= 0))
                {
                    Match label = LetterLabel.Match(previous);
                    if (!label.Success && upper) label = UpperLetterLabel.Match(previous);
                    if (label.Success && !settings.ProtectedWord(label.Value)) return prefix.Insert(left.Length - 2, ",");
                }
            }
            // A following word distinguishes a question from «как раз»,
            // «как минимум» or a comparison without a subordinate clause.
            if (left.Length > 4 && left.EndsWith("как", StringComparison.OrdinalIgnoreCase) &&
                Space(left[left.Length - 4]) && !settings.ProtectedWord("как") &&
                word != "раз" && word != "минимум" && word != "максимум" && word != "будто" && word != "угодно" &&
                word != "есть" && word != "ни")
            {
                var governor = BeforeQuestionWord.Match(left.Substring(0, left.Length - 4));
                if (governor.Success && !settings.ProtectedWord(governor.Value))
                    return prefix.Insert(left.Length - 4, ",");
            }
            if (word != "угодно" && word != "попало" && left.Length > 4 &&
                left.EndsWith("что", StringComparison.OrdinalIgnoreCase) && Space(left[left.Length - 4]) &&
                !settings.ProtectedWord("что"))
            {
                var governor = WaitAfterChto.Match(left.Substring(0, left.Length - 4));
                if (governor.Success && !settings.ProtectedWord(governor.Value))
                    return prefix.Insert(left.Length - 4, ",");
            }
            // Handle both the freshly expanded "восколько" and the two words
            // as they arrive on separate keystrokes.
            if (word == "во сколько" && BeforeQuestionWord.IsMatch(left)) return left + "," + space;
            if (word == "сколько" && left.EndsWith(" во", StringComparison.OrdinalIgnoreCase))
            {
                string clause = left.Substring(0, left.Length - 3);
                if (BeforeQuestionWord.IsMatch(clause)) return prefix.Insert(clause.Length, ",");
            }
            if (word == "что" && Regex.IsMatch(left, @"[ \u00a0]потому$", Insensitive))
            {
                int position = left.Length - " потому".Length;
                if (Regex.IsMatch(left, @"\b(?:не|только|именно|лишь)[ \u00a0]потому$", Insensitive))
                    return left + "," + space;
                if (position > 0 && Char.IsLetter(left[position - 1]) &&
                    !Regex.IsMatch(left, @"\b(?:и|а|но|или)[ \u00a0]потому$", Insensitive))
                    return prefix.Insert(position, ",");
            }
            if (word == "потому что" && RussianEnd.IsMatch(left)) return left + "," + space;
            if (Comma(left, word, original == "А" && (initial || UpperLetterLabel.IsMatch(left)))) return left + "," + space;
            return prefix;
        }

        private static string Finish(string text, bool doubleSpace, bool statement)
        {
            string body = text.TrimEnd(' ', '\u00a0');
            if (!RussianEnd.IsMatch(body)) return text;
            string sentence = LastSentence.Match(body).Value.TrimStart(' ', '«', '"', '\u00a0');
            bool ask = !statement && Question.IsMatch(sentence) &&
                !Regex.IsMatch(sentence, @"^что бы (?:(?:я|ты|он|она|мы|вы|они) )?ни\b", Insensitive);
            return body + (ask ? "?" : ".") + (doubleSpace ? " " : text.Substring(body.Length));
        }

        // Live mode touches only the word or phrase completed at the caret.
        // Whole mode is for the explicit editor button.
        public string Apply(string text, Settings settings, bool whole, bool startsAtBeginning)
        {
            bool converted;
            return Apply(text, settings, whole, startsAtBeginning, out converted);
        }

        public string Apply(string text, Settings settings, bool whole, bool startsAtBeginning, out bool converted,
            bool allowLong = false)
        {
            return Run(text, settings, whole, startsAtBeginning, out converted, allowLong, null);
        }

        internal string ForReview(string text, Settings settings, ReviewTrace trace)
        {
            bool converted;
            return Run(text, settings, true, true, out converted, false, trace);
        }

        private string Run(string text, Settings settings, bool whole, bool startsAtBeginning, out bool converted,
            bool allowLong, ReviewTrace trace)
        {
            converted = false;
            if (String.IsNullOrEmpty(text)) return text;
            string originalText = text;
            var protection = new TextProtection(text);
            if (settings.Layout)
            {
                string mapped = Layout.Apply(text, settings, dictionary, whole, startsAtBeginning, protection);
                converted = mapped != text;
                if (converted && trace != null) trace.Layout(text, mapped);
                text = mapped;
            }
            // Resolve explicit pairs before looking for a phrase, so the button
            // and typing see the same neighbours. A live pass must never revisit
            // an earlier word, which the user might have just restored.
            bool personal = settings.Spelling && settings.Replacements != PersonalReplacements.Empty;
            Regex words = text.IndexOf('_') < 0 ? Word : EmphasizedWord;
            if (personal)
            {
                string mapped = words.Replace(text, m =>
                {
                    if ((!startsAtBeginning && m.Index == 0) || (!whole && !AtCaret(text, m.Index + m.Length)) ||
                        protection.At(m.Index)) return m.Value;
                    string value = PersonalWord(m.Value, settings);
                    if (trace != null)
                        trace.Replace(m.Index + trace.Length - text.Length, m.Value, value, ReviewTrace.Rule.Personal);
                    return value;
                });
                if (mapped != text)
                {
                    text = mapped;
                    protection = new TextProtection(text);
                }
            }
            var output = new StringBuilder(text.Length + 8);
            int consumed = 0;
            bool processedLast = false;
            var matches = words.Matches(text);
            for (int i = whole ? 0 : Math.Max(0, matches.Count - MaxFragments); i < matches.Count; i++)
            {
                Match m = matches[i];
                if (protection.At(m.Index)) continue;
                string phrase = null;
                if (settings.Spelling && i + 1 < matches.Count && (startsAtBeginning || m.Index > 0))
                {
                    int lastPart;
                    phrase = FindPhrase(text, matches, i, whole, startsAtBeginning, settings, protection, out lastPart);
                    i = lastPart;
                }
                int end = matches[i].Index + matches[i].Length;
                bool last = AtCaret(text, end);
                if (!whole && !last) continue;
                processedLast = last;
                output.Append(text, consumed, m.Index - consumed);
                consumed = end;
                int offset = Math.Max(0, output.Length - 140);
                string before = output.ToString(offset, output.Length - offset);
                bool protect = settings.ProtectedWord(m.Value);
                string word = phrase ?? (protect ? m.Value : Spell(text, matches, i, startsAtBeginning, protection, settings));
                // An automatic correction can yield a personal key. Resolve it
                // now, once, instead of changing the result on a second click.
                if (personal && word != m.Value)
                    word = Word.Replace(word, part => PersonalWord(part.Value, settings));
                bool truncated = offset > 0 || !startsAtBeginning;
                string context = truncated ? "~" + before : before;
                if (settings.Punctuation)
                {
                    if (Regex.IsMatch(context, @"[а-яёА-ЯЁ](?:[,:;…]|[!?]{1,3}|\.{3})$")) context += " ";
                    if (!protect && (i == 0 || !settings.ProtectedWord(matches[i - 1].Value)))
                        context = AddComma(context, word, settings, end < text.Length && text[end] == '.');
                    output.Length = offset;
                    string updated = truncated ? context.Substring(1) : context;
                    if (trace != null) trace.Replace(offset, before, updated, ReviewTrace.Rule.Punctuation);
                    output.Append(updated);
                }
                if (!protect && settings.Capitals && StartsSentence(context, word)) word = UpperFirst(word);
                if (trace != null && (phrase != null || word != m.Value))
                {
                    string source = text.Substring(m.Index, end - m.Index);
                    var rule = String.Equals(source, word, StringComparison.OrdinalIgnoreCase) ? ReviewTrace.Rule.Capital :
                        phrase != null ? ReviewTrace.Rule.Context :
                        personal && settings.Replacements.IsTarget(word.ToLowerInvariant()) ? ReviewTrace.Rule.Personal :
                        ReviewTrace.Rule.Spelling;
                    trace.Replace(output.Length, source, word, rule);
                }
                output.Append(word);
            }
            output.Append(text, consumed, text.Length - consumed);
            string result = output.ToString();
            bool finish = settings.Punctuation && processedLast && !protection.KeepEnding;
            if (finish)
            {
                string spaced = SpaceBeforeMark.Replace(result, "$1$2");
                if (trace != null) trace.Replace(0, result, spaced, ReviewTrace.Rule.Punctuation);
                result = spaced;
            }
            bool doubleSpace = finish && !whole && settings.DoubleSpace && Regex.IsMatch(result, @"\S[ \u00a0]{2}\z");
            bool statement = false;
            if ((settings.Punctuation || (settings.Spelling && settings.Syntax)) && (whole || processedLast))
            {
                string local = result;
                result = SentenceSyntax.Apply(result, settings, whole, startsAtBeginning, doubleSpace, out statement,
                    allowLong, trace);
                // A shortened word can make a distant comma appear to fit
                // the edit limit. Verify against the original caret snapshot.
                if (!whole && originalText != local && local != result &&
                    (allowLong ? Edit.SentenceDifference(originalText, result) : Edit.Difference(originalText, result)) == null &&
                    Edit.Difference(originalText, local) != null) result = local;
            }
            if (!finish || (!whole && !doubleSpace)) return result;
            string final = Finish(result, doubleSpace, statement);
            if (trace != null) trace.Replace(0, result, final, ReviewTrace.Rule.Punctuation);
            return final;
        }
    }
}
