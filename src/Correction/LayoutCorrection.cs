using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace Pravka
{
    // US QWERTY to Russian ЙЦУКЕН. Punctuation keys can be Russian letters,
    // including the comma in "Rjhf,km". The caller handles the system layout
    // separately after verifying that the field accepted the replacement.
    internal sealed class LayoutCorrection
    {
        private const string Keys = "`qwertyuiop[]asdfghjkl;'zxcvbnm,." +
                                    "~QWERTYUIOP{}ASDFGHJKL:\"ZXCVBNM<>";
        private const string Letters = "ёйцукенгшщзхъфывапролджэячсмитьбю" +
                                       "ЁЙЦУКЕНГШЩЗХЪФЫВАПРОЛДЖЭЯЧСМИТЬБЮ";
        private static readonly Regex Tokens = new Regex(@"\S+");
        private static readonly HashSet<string> English = new HashSet<string>(
            ("the and you for are her hey she him his who our yes now one not how all " +
             "hello world this that what where here when how have just test code " +
             "windows office google github telegram python email file user time " +
             "home help open save word data text good thanks please love work " +
             "key next exe xfn bpb git npm cli sql vpn sdk api json xml css js " +
             "qwerty asdf asdfgh admin login password").Split(' '), StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> words = new HashSet<string>(StringComparer.Ordinal);

        public LayoutCorrection(Dictionary<string, string> known)
        {
            foreach (var pair in known)
            {
                foreach (string part in pair.Value.Split(' ')) words.Add(part);
                // Allow a subsequent, explicit typo rule to run after remapping.
                if (pair.Key.Length >= 5) words.Add(pair.Key);
            }
            words.UnionWith(("привет здравствуй здравствуйте пока как дела мир слово корабль " +
                "сегодня завтра вчера приветик тест проверка текст пример сообщение " +
                "программа компьютер телефон работа работаю сейчас хорошо класс " +
                "люблю спасибо пожалуйста доброе утро добрый день вечер ночь " +
                "кошка кот дом море солнце яблоко машина друг друзья человек " +
                "можно где когда что кто почему нет очень уже тоже потом надо " +
                "жизнь пишу читать напиши знаешь приветствую русский язык " +
                "раскладка клавиатура ошибка буквы буква исправить вопрос ответ").Split(' '));
        }

        private string Candidate(string source, Settings options, WindowsSpelling dictionary)
        {
            if (source.Length < 3 || source.Length > 32 || English.Contains(source)) return null;
            var mapped = new StringBuilder(source.Length);
            bool plain = true;
            int letters = 0;
            foreach (char c in source)
            {
                int index = Keys.IndexOf(c);
                if (index < 0) return null;
                mapped.Append(Letters[index]);
                if (Char.IsLetter(c)) letters++;
                else plain = false;
            }
            if (letters < 2) return null;
            string value = mapped.ToString(), lower = value.ToLowerInvariant();
            bool upper = value == value.ToUpperInvariant();
            if (upper && source.Length < 5) return null;
            if (!upper && value != lower && value != Char.ToUpperInvariant(lower[0]) + lower.Substring(1))
                return null;
            if (options.ProtectedWord(source) || options.ProtectedWord(lower)) return null;

            bool useWindows = options.Windows && dictionary != null;
            if (!words.Contains(lower) && (!useWindows || lower.Length < 4 || !dictionary.IsRussian(upper ? lower : value)))
                return null;
            if (plain && useWindows && dictionary.IsEnglish(source.ToLowerInvariant())) return null;
            return value;
        }

        private string Token(string token, Settings options, WindowsSpelling dictionary)
        {
            // Validate a complete token, never a substring of a handle, path,
            // identifier, web address or a mixed Cyrillic/Latin spelling.
            if (token.Length < 3 || token.Length > 40) return token;
            int a = 0, b = token.Length;
            while (a < b && "«„“(".IndexOf(token[a]) >= 0) a++;
            while (b > a && "»”!?…)".IndexOf(token[b - 1]) >= 0) b--;
            int body = b;
            while (body > a && ",.;:".IndexOf(token[body - 1]) >= 0) body--;
            // Prefer a complete word followed by punctuation. If it isn't a word,
            // try interpreting the last key as a letter, as in "k.,k." (люблю).
            for (int end = body; end <= b && end <= body + 1; end++)
            {
                // A period can also be the Russian key «ю». Do not try it as
                // another letter if the stem is already an English word.
                if (end > body && body - a >= 2)
                {
                    string stem = token.Substring(a, body - a);
                    if (English.Contains(stem) || (options.Windows && dictionary != null &&
                        Regex.IsMatch(stem, @"\A[A-Za-z]+\z") && dictionary.IsEnglish(stem.ToLowerInvariant())))
                        return token;
                }
                string candidate = Candidate(token.Substring(a, end - a), options, dictionary);
                if (candidate != null) return token.Substring(0, a) + candidate + token.Substring(end);
            }
            return token;
        }

        public string Apply(string text, Settings options, WindowsSpelling dictionary, bool whole, bool atStart,
            TextProtection protection)
        {
            if (whole)
                return Tokens.Replace(text, m => protection.At(m.Index) ? m.Value : Token(m.Value, options, dictionary));
            int end = text.Length;
            while (end > 0 && (text[end - 1] == ' ' || text[end - 1] == '\u00a0')) end--;
            if (end == 0 || text.Length - end > 2) return text;
            int start = end;
            while (start > 0 && !Char.IsWhiteSpace(text[start - 1])) start--;
            if (start == end || (start == 0 && !atStart) || protection.At(start)) return text;
            string raw = text.Substring(start, end - start);
            string result = Token(raw, options, dictionary);
            if (result == raw) return text;
            return text.Substring(0, start) + result + text.Substring(end);
        }
    }
}
