using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Pravka
{
    // Built once when the list is saved. Settings snapshots can safely share it.
    internal sealed class PersonalReplacements
    {
        private static readonly Regex Word = new Regex(@"\A[а-яё]{2,40}\z");
        internal static readonly PersonalReplacements Empty = new PersonalReplacements();
        private readonly Dictionary<string, string> pairs = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly HashSet<string> targets = new HashSet<string>(StringComparer.Ordinal);
        internal string Text { get; private set; }

        private PersonalReplacements() { Text = ""; }

        internal static bool TryParse(string text, out PersonalReplacements result, out string error)
        {
            result = Empty;
            error = null;
            var list = new PersonalReplacements();
            var lines = new List<string>();
            int number = 0;
            foreach (string line in text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
            {
                number++;
                if (String.IsNullOrWhiteSpace(line)) continue;
                string[] parts = line.ToLowerInvariant().Split('=');
                string from = parts[0].Trim(), to = parts.Length == 2 ? parts[1].Trim() : "";
                if (!Word.IsMatch(from) || !Word.IsMatch(to))
                    error = "Введите два слова через знак «=», например апрв = аппрув. В каждом от 2 до 40 русских букв.";
                else if (from == to) error = "Слова слева и справа должны различаться.";
                else if (list.pairs.ContainsKey(from)) error = "Для этого слова уже есть замена.";
                else if (list.targets.Contains(from) || list.pairs.ContainsKey(to))
                    error = "Получается цепочка замен. Укажите итоговое слово сразу.";
                if (error != null)
                {
                    error = "Строка " + number + ". " + error;
                    return false;
                }
                list.pairs.Add(from, to);
                list.targets.Add(to);
                lines.Add(from + " = " + to);
            }
            list.Text = String.Join(Environment.NewLine, lines);
            if (lines.Count > 0) result = list;
            return true;
        }

        internal bool IsSource(string lower) { return pairs.ContainsKey(lower); }
        internal bool IsTarget(string lower) { return targets.Contains(lower); }
        internal bool TryGet(string lower, out string replacement) { return pairs.TryGetValue(lower, out replacement); }
    }
}
