using System;

namespace Pravka
{
    // Keep offsets in the original text. Never strip markup and reassemble it
    // after correction: identical words can occur in both prose and code.
    internal static class MarkdownProtection
    {
        private static readonly char[] Newline = { '\r', '\n' };
        private static readonly char[] Signals = { '`', '~', '#', '*', '_', '>', '|', '[', '<', '\t' };

        internal static bool Possible(string text)
        {
            if (text.IndexOfAny(Signals) >= 0) return true;
            // A list item or indented code can also start on a later line.
            for (int i = 0; i < text.Length; i++)
            {
                if (i > 0 && text[i - 1] != '\n' && text[i - 1] != '\r') continue;
                char c = text[i];
                if (c == ' ' || c == '-' || c == '+' || (c >= '0' && c <= '9')) return true;
            }
            return false;
        }

        private static int Run(string text, int start, int end)
        {
            int i = start + 1;
            while (i < end && text[i] == text[start]) i++;
            return i - start;
        }

        private static int SkipSpace(string text, int start, int end)
        {
            while (start < end && (text[start] == ' ' || text[start] == '\t')) start++;
            return start;
        }

        private static bool SpaceAfter(string text, int i, int end)
        {
            return i == end || text[i] == ' ' || text[i] == '\t';
        }

        private static int ListPrefix(string text, int i, int end)
        {
            if (i == end) return i;
            if ("-+*".IndexOf(text[i]) >= 0 && SpaceAfter(text, i + 1, end)) return i + 1;
            int n = i;
            while (n < end && n - i < 9 && text[n] >= '0' && text[n] <= '9') n++;
            return n > i && n < end && (text[n] == '.' || text[n] == ')') && SpaceAfter(text, n + 1, end)
                ? n + 1 : i;
        }

        // A missing closing delimiter is normal in an active editor.
        private static int Balanced(string text, int start, int end, char close)
        {
            int depth = 1;
            char quote = '\0';
            for (int i = start + 1; i < end; i++)
            {
                char c = text[i];
                if (c == '\\') { i++; continue; }
                if (quote != '\0') { if (c == quote) quote = '\0'; continue; }
                if (close == ')' && (c == '"' || c == '\'') && Char.IsWhiteSpace(text[i - 1]))
                { quote = c; continue; }
                if (c == text[start]) depth++;
                if (c == close && --depth == 0) return i + 1;
            }
            return end;
        }

        private static int SpanEnd(string text, int i, int end)
        {
            int width = Run(text, i, end);
            i += width;
            while (i < end)
            {
                if (text[i] != '`') { i++; continue; }
                int count = Run(text, i, end);
                i += count;
                if (width == count) break;
            }
            return i;
        }

        private static int TagEnd(string text, int start, int end)
        {
            char quote = '\0';
            for (int i = start + 1; i < end; i++)
            {
                char c = text[i];
                if (quote != '\0') { if (c == quote) quote = '\0'; continue; }
                if (c == '"' || c == '\'') { quote = c; continue; }
                if (c != '>') continue;
                if (text[i - 1] == '/') return i + 1;
                // Raw code elements can include arbitrary Markdown characters.
                int n = start + 1;
                while (n < i && Char.IsLetter(text[n])) n++;
                if (n - start > 7 || !SpaceAfter(text, n, i)) return i + 1;
                string tag = text.Substring(start + 1, n - start - 1).ToLowerInvariant();
                if (tag != "code" && tag != "pre" && tag != "script" && tag != "style") return i + 1;
                string closing = "</" + tag + ">";
                int close = text.IndexOf(closing, i + 1, StringComparison.OrdinalIgnoreCase);
                return close < 0 ? text.Length : close + closing.Length;
            }
            return end;
        }

        private static void Protect(bool[] skip, int from, int to)
        {
            for (int i = from; i < to; i++) skip[i] = true;
        }

        // Structural lines (titles, lists, quotes, tables) still contain
        // editable prose. A final period or a consumed hard break would
        // change their formatting, even if all words are spelled correctly.
        internal static bool Scan(string text, bool[] skip)
        {
            char fence = '\0';
            int fenceWidth = 0, protectedUntil = 0;
            bool keepEnding = false;
            bool hardBreak = text.EndsWith("  ", StringComparison.Ordinal);
            for (int line = 0; line < text.Length; )
            {
                int end = text.IndexOfAny(Newline, line);
                if (end < 0) end = text.Length;
                int start = line;
                line = end + 1;
                if (line < text.Length && text[end] == '\r' && text[line] == '\n') line++;
                keepEnding = false;
                int i = SkipSpace(text, start, end);
                if (i == end) continue;
                bool indent = i - start >= 4 || text[start] == '\t';
                while (i < end && text[i] == '>')
                {
                    keepEnding = true;
                    i = SkipSpace(text, i + 1, end);
                }
                if (fence != '\0')
                {
                    if (!indent && i < end && text[i] == fence)
                    {
                        int run = Run(text, i, end);
                        if (run >= fenceWidth && SkipSpace(text, i + run, end) == end) fence = '\0';
                    }
                    Protect(skip, start, end);
                    continue;
                }
                if (protectedUntil > start)
                {
                    if (protectedUntil >= end) continue;
                    i = protectedUntil;
                }
                else
                {
                    if (indent) { Protect(skip, start, end); continue; }
                    int prefix = ListPrefix(text, i, end);
                    if (prefix != i)
                    {
                        keepEnding = true;
                        i = SkipSpace(text, prefix, end);
                    }
                    if (i == end) continue;
                    char c = text[i];
                    if (c == '`' || c == '~')
                    {
                        int width = Run(text, i, end);
                        if (width >= 3 && (c != '`' || text.IndexOf('`', i + width, end - i - width) < 0))
                        {
                            fence = c;
                            fenceWidth = width;
                            Protect(skip, start, end);
                            continue;
                        }
                    }
                    if (c == '#')
                    {
                        int hashes = Run(text, i, end);
                        if (hashes <= 6 && SpaceAfter(text, i + hashes, end)) keepEnding = true;
                    }
                    if (c == '[')
                    {
                        int after = Balanced(text, i, end, ']');
                        if (after < end && text[after] == ':')
                        {
                            Protect(skip, start, end);
                            continue;
                        }
                    }
                }
                while (i < end)
                {
                    int from = i;
                    char c = text[i];
                    if (c == '\\' && i + 1 < end) { i += 2; continue; }
                    if (c == '`') i = SpanEnd(text, i, end);
                    else if (c == '[')
                    {
                        i = Balanced(text, i, end, ']');
                        if (i < end && text[i] == '(') i = Balanced(text, i, end, ')');
                        else if (i < end && text[i] == '[') i = Balanced(text, i, end, ']');
                    }
                    else if (c == '<' && end - i >= 4 && String.CompareOrdinal(text, i, "<!--", 0, 4) == 0)
                    {
                        int close = text.IndexOf("-->", i + 4, StringComparison.Ordinal);
                        i = close < 0 ? text.Length : close + 3;
                    }
                    else if (c == '<' && i + 1 < end && (Char.IsLetter(text[i + 1]) || text[i + 1] == '/'))
                    {
                        i = TagEnd(text, i, end);
                    }
                    else
                    {
                        if (c == '|' || (hardBreak && (c == '*' || c == '_' || c == '~'))) keepEnding = true;
                        i++;
                        continue;
                    }
                    Protect(skip, from, i);
                    protectedUntil = i;
                    if (hardBreak) keepEnding = true;
                }
            }
            return keepEnding;
        }
    }
}
