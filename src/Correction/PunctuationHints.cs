using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Pravka
{
    // Review only. A complete short sentence must contain both the candidate
    // phrase and the grammatical evidence for its boundary.
    internal static class PunctuationHints
    {
        private static readonly Regex Line = new Regex(@"[^\r\n]+");
        private static readonly Regex Container = new Regex(
            @"\A[ \t]*(?:>|(?:[-*+]|\d{1,9}[.)])(?:[ \t]|\z)|/\*|<[a-zA-Z])");
        private static readonly Regex Underline = new Regex(
            @"\G(?:\r\n|[\r\n]) {0,3}(?:=+|-+)[ \t]*(?:[\r\n]|\z)");
        private static readonly Regex QuotedUrl = new Regex(@"\G[«""“„']https?://",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex Sentence = new Regex(
            @"(?:\A|(?<=[.!?…])(?=[ \u00a0]))[ \u00a0]{0,8}" +
            @"(?<phrase>[а-яёА-ЯЁ]{1,40}(?:[ \u00a0][а-яёА-ЯЁ]{1,40}){1,11})" +
            @"(?=[.!?…]+(?:[ \u00a0]|\z)|[ \u00a0]*\z)");
        private static readonly Regex Word = new Regex("[а-яёА-ЯЁ]+");
        private static readonly HashSet<string> Titles = new HashSet<string>(
            "уважаемые дорогие милые любимые юные".Split());
        private static readonly HashSet<string> Times = new HashSet<string>(
            "сегодня вчера позавчера утром днём днем вечером ночью недавно заранее ранее накануне летом зимой весной осенью".Split());
        private static readonly HashSet<string> Transition = new HashSet<string>(
            "уже сразу вскоре наконец теперь потом снова ещё еще".Split());

        // Code is masked by TextProtection. Other Markdown (a heading, list,
        // table or emphasis) may allow spelling, but does not establish a
        // sentence boundary. Also skip quotations crossing a line break.
        private static bool PlainLine(string value, int start, TextProtection protection, ref char close, ref int width)
        {
            bool plain = close == '\0';
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (protection.At(start + i))
                {
                    plain = false;
                    // Token protection can cover a quote right next to a URL.
                    bool closing = c == close && (i + 1 == value.Length || !protection.At(start + i + 1));
                    if (!closing && ("«\"“„'".IndexOf(c) < 0 || !QuotedUrl.IsMatch(value, i))) continue;
                }
                if ((c >= 'а' && c <= 'я') || (c >= 'А' && c <= 'Я') || "ёЁ ,.?!…\u00a0".IndexOf(c) >= 0)
                    continue;
                plain = false;
                int first = i;
                if ("*_~".IndexOf(c) >= 0)
                    while (i + 1 < value.Length && value[i + 1] == c) i++;
                if (close != '\0')
                {
                    if (c == close && i - first + 1 >= width) close = '\0';
                    continue;
                }
                width = i - first + 1;
                if (c == '«') close = '»';
                else if (c == '„') close = '“';
                else if (c == '“') close = '”';
                else if ((c == '"' || c == '\'') && (i == 0 || !Char.IsLetterOrDigit(value[i - 1]))) close = c;
                else if ((c == '*' || c == '_' || (c == '~' && width >= 2)) &&
                    (first == 0 || !Char.IsLetterOrDigit(value[first - 1])) &&
                    i + 1 < value.Length && !Char.IsWhiteSpace(value[i + 1]))
                    close = c;
            }
            return plain;
        }

        internal static IEnumerable<ReviewChange> Find(string text, Settings settings, TextProtection protection)
        {
            char close = '\0';
            int next = 0, width = 1;
            bool container = false;
            foreach (Match line in Line.Matches(text))
            {
                string value = line.Value;
                // Markdown may continue a quote or list in the same paragraph
                // without repeating its marker on the following lines.
                if (line.Index > next || String.IsNullOrWhiteSpace(value))
                {
                    container = false;
                    if ("*_~".IndexOf(close) >= 0) close = '\0';
                }
                int end = line.Index + line.Length;
                next = end + (end + 1 < text.Length && text[end] == '\r' && text[end + 1] == '\n' ? 2 : 1);
                if (Container.IsMatch(value) && (!protection.At(line.Index) ||
                    value.StartsWith("/*", StringComparison.Ordinal) || value.StartsWith("<", StringComparison.Ordinal)))
                    container = true;
                if (container || !PlainLine(value, line.Index, protection, ref close, ref width) ||
                    Underline.IsMatch(text, end)) continue;
                foreach (Match match in Sentence.Matches(value))
                {
                    var phrase = match.Groups["phrase"];
                    string source = phrase.Value;
                    if (!ReviewHints.Allowed(source, settings)) continue;
                    var words = Word.Matches(source).Cast<Match>().Select(m => new SyntaxWord(m)).ToArray();
                    if (words.Any(w => w.Forms.Length == 0)) continue;
                    int context = Math.Min(96, phrase.Index);
                    if (match.Index > 0 && !Corrector.StartsSentence(
                        value.Substring(phrase.Index - context, context), words[0].Lower)) continue;

                    int offset = line.Index + phrase.Index;
                    int split = Address(words);
                    if (split > 0)
                        yield return new ReviewChange(offset + End(words[split - 1]), "", ",", "Обращение",
                            "Если вы обращаетесь к собеседникам, отделите обращение запятой.", true, context: source);
                    else if ((split = Gerund(words)) > 0)
                        yield return new ReviewChange(offset + End(words[split - 1]), "", ",", "Деепричастный оборот",
                            "В начале предложения названо добавочное действие. Оборот отделяется запятой от основной части.",
                            true, context: source);
                    else if ((split = Participle(words)) > 0)
                    {
                        // One contiguous choice. Never insert just one half of a pair.
                        int start = End(words[0]);
                        string span = source.Substring(start, End(words[split - 1]) - start);
                        yield return new ReviewChange(offset + start, span, "," + span + ",", "Причастный оборот",
                            "Оборот уточняет слово «" + words[0].Text + "» и стоит после него. Обе запятые ставятся вместе.",
                            true, context: source);
                    }
                }
            }
        }

        private static int End(SyntaxWord word) { return word.Start + word.Text.Length; }

        private static int Address(SyntaxWord[] words)
        {
            int head = Titles.Contains(words[0].Lower) ? 1 : 0;
            if (head + 1 >= words.Length) return 0;
            var forms = words[head].Forms;
            if (!forms.Any(f => f.Has("NOUN") && f.Has("anim") && f.Has("plur") && f.Has("nomn") && !f.Proper))
                return 0;
            // «Учителя пригласите» may mean «Please invite the teacher».
            if (forms.Any(f => f.Has("accs") && (head == 0 || f.Has("plur")))) return 0;
            // A singular genitive may look like an address: «Рыбы ешьте
            // побольше», «Собаки вы не боитесь?».
            bool genitive = head == 0 && forms.Any(f => f.Has("gent"));
            if (genitive && words[head].Lower != "коллеги") return 0;
            int verb = head + 1;
            bool explicitYou = words[verb].Lower == "вы";
            if (explicitYou) verb++;
            if (genitive && explicitYou && verb < words.Length && words[verb].Lower == "не") return 0;
            if (verb < words.Length && words[verb].Lower == "не") verb++;
            if (verb >= words.Length || !words[verb].Forms.Any(f => f.Has("VERB") && f.Has("plur") &&
                (explicitYou ? f.Has("indc") && f.Has("2per") : f.Has("impr")))) return 0;
            if (genitive && words[verb].Forms.Any(f => f.Lemma == "бояться" || f.Lemma == "опасаться" ||
                f.Lemma == "остерегаться" || f.Lemma == "избегать")) return 0;
            return head + 1;
        }

        // Require an explicit subject and a matching finite predicate. Avoid
        // treating a genitive or an object of the gerund as the subject.
        private static int Gerund(SyntaxWord[] words)
        {
            if (words.Length < 4) return 0;
            int action = words[0].Lower == "не" ? 1 : 0;
            var forms = words[action].Forms;
            if (forms.Any(f => !f.Has("GRND"))) return 0;
            int obj = action + 1;
            if (forms.All(f => f.Has("perf")) && forms.Any(f => f.Has("tran")))
            {
                // Fixed expressions such as «засучив рукава» can indicate manner.
                if (forms.Any(f => f.Lemma == "засучить" || f.Lemma == "затаить" ||
                    f.Lemma == "повесить" || f.Lemma == "скрепить" || f.Lemma == "сломить")) return 0;
                bool modified = words[obj].Forms.Any(f => f.Has("ADJF") && f.Has("accs") && !f.Has("Apro"));
                if (modified) obj++;
                if (obj + 2 >= words.Length || !words[obj].Forms.Any(f => f.Has("NOUN") && f.Has("accs") &&
                    !f.Proper && (!modified || words[obj - 1].Forms.Any(a => a.Has("ADJF") && a.Has("accs") &&
                        ClausePunctuation.Agrees(f, a))))) return 0;
            }
            else if (action == 1 && forms.All(f => f.Lemma == "дождаться"))
            {
                if (!words[obj].Forms.Any(f => f.Has("NOUN") && f.Has("gent"))) return 0;
            }
            else if (words[obj].Lower != "домой" || !forms.All(f => f.Lemma == "возвращаться" ||
                f.Lemma == "вернуться" || f.Lemma == "прийти")) return 0;
            int head = obj + 1, verb = head + 1;
            if (verb < words.Length && Transition.Contains(words[verb].Lower)) verb++;
            if (verb < words.Length && words[verb].Lower == "не") verb++;
            if (verb >= words.Length) return 0;
            var subject = words[head].Forms;
            bool pronoun = subject.Any(f => f.Has("NPRO") && f.Has("nomn") &&
                (f.Has("1per") || f.Has("2per") || f.Has("3per")));
            if (!pronoun && subject.Any(f => !f.Has("NOUN") || !f.Has("nomn") || f.Proper)) return 0;
            return subject.Any(s => s.Has("nomn") && words[verb].Forms.Any(v => v.Has("VERB") &&
                v.Has("indc") && !v.Has("Impe") && !(v.Has("neut") && (s.Has("1per") || s.Has("2per"))) &&
                ClausePunctuation.Agrees(s, v))) ? head : 0;
        }

        private static int Participle(SyntaxWord[] words)
        {
            if (words.Length < 4 || !words[1].Forms.Any(f => f.Has("PRTF"))) return 0;
            // In «Экзамены сдавшие вчера уже уехали» the participants
            // themselves are the subject, and «экзамены» can be an object.
            if (words[0].Forms.Any(n => n.Has("ADVB")) ||
                (words[0].Forms.Any(n => n.Has("accs")) &&
                words[1].Forms.Any(p => p.Has("PRTF") && p.Has("actv") && p.Has("tran")))) return 0;
            // Accept a single time modifier or agent. A prepositional group
            // also needs a transition to make the right edge clear.
            int end = 3;
            bool agent = words[2].Forms.Any(f => f.Has("NOUN") && f.Has("anim") && f.Has("ablt"));
            bool place = words[2].Lower == "в" || words[2].Lower == "на";
            if (place)
            {
                if (words.Length < 6 || !words[3].Forms.Any(f => f.Has("NOUN") && f.Has("loct")) ||
                    !Transition.Contains(words[4].Lower)) return 0;
                end = 4;
            }
            else if (!agent && !Times.Contains(words[2].Lower) && words[2].Lower != "мимо") return 0;
            int verb = end;
            if (Transition.Contains(words[verb].Lower)) verb++;
            if (verb < words.Length && words[verb].Lower == "не") verb++;
            if (verb >= words.Length || verb + 2 < words.Length) return 0;

            foreach (var noun in words[0].Forms.Where(f => f.Has("NOUN") && f.Has("nomn") && !f.Proper))
            {
                if (!words[1].Forms.Any(p => p.Has("PRTF") && p.Has("nomn") && !p.Has("Subx") &&
                    (!agent || p.Has("pssv")) && ClausePunctuation.Agrees(noun, p))) continue;
                foreach (var v in words[verb].Forms)
                {
                    if (!ClausePunctuation.Agrees(noun, v)) continue;
                    if ((v.Has("PRTS") || v.Has("ADJS")) && verb + 1 == words.Length) return end;
                    if (!v.Has("VERB") || !v.Has("indc") || !v.Has("intr") || v.Has("Impe")) continue;
                    if (verb + 1 == words.Length || words[verb + 1].Forms.Any(f => f.Has("ADVB") ||
                        (v.Lemma == "оказаться" && f.Has("ADJF") && f.Has("ablt") &&
                            ClausePunctuation.Agrees(noun, f)))) return end;
                }
            }
            return 0;
        }
    }
}
