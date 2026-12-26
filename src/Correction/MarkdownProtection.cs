using System;
using System.Text;

namespace Pravka
{
    // Keep offsets in the original text. Never strip markup and reassemble it
    // after correction: identical words can occur in both prose and code.
    internal static class MarkdownProtection
    {
        private static readonly char[] Newline = { '\r', '\n' };
        private static readonly char[] Signals = { '`', '~', '#', '*', '_', '>', '|', '[', '<', '\t', '$', '\ufeff' };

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

        private static void ReadQuotes(string text, ref int i, int end, ref int margin, ref int depth, int listIndent)
        {
            while (i < end && text[i] == '>' && i - margin <= listIndent + 3)
            {
                depth++;
                margin = i + 1;
                if (margin < end && text[margin] == ' ') margin++;
                i = SkipSpace(text, margin, end);
            }
        }

        private static int LineEnd(string text, int start)
        {
            int end = text.IndexOfAny(Newline, start);
            return end < 0 ? text.Length : end;
        }

        private static int NextLine(string text, int end)
        {
            if (end == text.Length) return end;
            int next = end + 1;
            if (text[end] == '\r' && next < text.Length && text[next] == '\n') next++;
            return next;
        }

        // A leading horizontal rule alone isn't a YAML header. Require a key
        // and a closing marker on its own line before skipping the metadata.
        internal static int HeaderEnd(string text)
        {
            bool pending;
            return HeaderEnd(text, out pending);
        }

        // The live veto can also recognize a key already typed at the
        // beginning of a document before the final separator is present.
        internal static int HeaderEnd(string text, out bool pending)
        {
            pending = false;
            if (text.Length == 0) return 0;
            int first = text[0] == '\ufeff' ? 1 : 0;
            if (text.Length - first < 4 || String.CompareOrdinal(text, first, "---", 0, 3) != 0 ||
                LineEnd(text, first) != first + 3) return 0;
            bool key = false;
            for (int line = NextLine(text, first + 3); line < text.Length; )
            {
                int end = LineEnd(text, line);
                if (end - line == 3 && (String.CompareOrdinal(text, line, "---", 0, 3) == 0 ||
                    String.CompareOrdinal(text, line, "...", 0, 3) == 0))
                    return key ? NextLine(text, end) : 0;
                if (line < end && text[line] != '#' && (!key || (!Char.IsWhiteSpace(text[line]) &&
                    !(text[line] == '-' && SpaceAfter(text, line + 1, end)))))
                {
                    int i = line;
                    while (i < end && (Char.IsLetterOrDigit(text[i]) || text[i] == '_' || text[i] == '-')) i++;
                    if (i == line || i == end || text[i] != ':' || !SpaceAfter(text, i + 1, end)) return 0;
                    key = true;
                }
                line = NextLine(text, end);
            }
            pending = key;
            return 0;
        }

        // Continue a link or tag across a soft break, never across paragraphs.
        private static int Continuation(string text, int end, int quotes)
        {
            if (end >= text.Length) return -1;
            int next = SkipSpace(text, NextLine(text, end), text.Length);
            // Inside a quote, the repeated prefix isn't part of a URL,
            // title or HTML tag. A further '>' may itself close a tag.
            while (quotes > 0 && next < text.Length && text[next] == '>')
            {
                next = SkipSpace(text, next + 1, text.Length);
                quotes--;
            }
            return next < text.Length && text[next] != '\r' && text[next] != '\n' ? next : -1;
        }

        // An unmatched '[' must not protect the rest of the document.
        // Once '](' is confirmed, its destination and title may be on
        // separate lines, including while the closing ')' is being typed.
        private static int Balanced(string text, int start, int end, char close,
            int quotes, int labelClosers, out string opening)
        {
            opening = null;
            int depth = 1, fallback = end;
            char quote = '\0';
            for (int i = start + 1; i < text.Length; i++)
            {
                bool continued = i == end;
                if (continued)
                {
                    if (close == ']' && (depth > labelClosers || (end == fallback && text.IndexOf(']', end) < 0)))
                        break;
                    int next = Continuation(text, end, quotes);
                    if (next < 0) break;
                    if (close == ')' && depth == 1 && quote == '\0' &&
                        SkipSpace(text, start + 1, end) != end && "\"'()".IndexOf(text[next]) < 0) break;
                    i = next;
                    end = LineEnd(text, next);
                    if (close == ')') fallback = end;
                }
                char c = text[i];
                if (c == '\\' && i + 1 < end) { i++; continue; }
                if (quote != '\0') { if (c == quote) quote = '\0'; continue; }
                // Brackets inside inline code or an HTML attribute/comment
                // are literal characters, not the end of the link label.
                if (close == ']' && (c == '`' || c == '<'))
                {
                    string open;
                    int after = c == '`' ? SpanEnd(text, i, end, out open) : HtmlEnd(text, i, end, quotes, out open);
                    if (after > i)
                    {
                        if (open != null && after == text.Length)
                        {
                            opening = new string('[', depth) + "x " + open;
                            return after;
                        }
                        if (after > end) end = LineEnd(text, after);
                        i = after - 1;
                        continue;
                    }
                }
                if (close == ')' && c == '<' && (continued || i == start + 1 || Char.IsWhiteSpace(text[i - 1])))
                { quote = '>'; continue; }
                if (close == ')' && (c == '"' || c == '\'') && (continued || Char.IsWhiteSpace(text[i - 1])))
                { quote = c; continue; }
                if (c == text[start]) depth++;
                if (c == close && --depth == 0) return i + 1;
            }
            if (fallback == text.Length)
            {
                if (close == ']') opening = new string('[', depth) + "x ";
                else
                {
                    string title = quote == '>' ? "<x " : quote == '\0' ? "x " : "x " + quote + "x ";
                    opening = "[x]" + new string('(', depth) + title;
                }
            }
            return fallback;
        }

        // [label]: destination "title" allows a break before each part.
        // Only a quoted or parenthesized title can extend past the URL line.
        private static int DefinitionEnd(string text, int colon, int quotes)
        {
            int original = LineEnd(text, colon), end = original;
            int i = SkipSpace(text, colon + 1, end);
            if (i == end)
            {
                i = Continuation(text, end, quotes);
                if (i < 0) return end;
                end = LineEnd(text, i);
            }
            if (text[i] == '<')
            {
                int angle = i + 1;
                while (angle < end && text[angle] != '>')
                    angle += text[angle] == '\\' ? 2 : 1;
                if (angle >= end) return end;
                i = angle + 1;
            }
            else while (i < end && !Char.IsWhiteSpace(text[i])) i++;
            i = SkipSpace(text, i, end);
            if (i == end) i = Continuation(text, end, quotes);
            else if ("\"'(".IndexOf(text[i]) < 0) return original;
            if (i < 0 || "\"'(".IndexOf(text[i]) < 0) return end;
            char close = text[i] == '(' ? ')' : text[i];
            int first = LineEnd(text, i);
            for (int j = i + 1; j < text.Length; j++)
            {
                if (text[j] == '\r' || text[j] == '\n')
                {
                    j = Continuation(text, j, quotes);
                    if (j < 0) break;
                }
                if (text[j] == '\\' && j + 1 < text.Length && !Char.IsWhiteSpace(text[j + 1])) { j++; continue; }
                if (text[j] == close)
                {
                    int last = LineEnd(text, j);
                    return SkipSpace(text, j + 1, last) == last ? last : end;
                }
            }
            return first;
        }

        private static int SpanEnd(string text, int i, int end, out string continuation)
        {
            continuation = null;
            int width = Run(text, i, end);
            i += width;
            // A code span can cross a soft line break. Don't consume a new
            // paragraph or an unrelated fenced block if the span is unfinished.
            while (i < text.Length)
            {
                if (i >= end && (text[i] == '\r' || text[i] == '\n'))
                {
                    if (text[i++] == '\r' && i < text.Length && text[i] == '\n') i++;
                    i = SkipSpace(text, i, text.Length);
                    if (i == text.Length || text[i] == '\r' || text[i] == '\n' ||
                        (text[i] == '`' || text[i] == '~') && Run(text, i, text.Length) >= 3) break;
                    continue;
                }
                if (text[i] != '`') { i++; continue; }
                int count = Run(text, i, text.Length);
                i += count;
                if (width == count) return i;
            }
            if (end == text.Length) continuation = "x " + new string('`', width) + "x ";
            return end;
        }

        private static bool MathPrefix(string text, int first, int end)
        {
            if (first + 1 >= end) return false;
            if (text[first] == '\\') return Char.IsLetter(text[first + 1]);
            if (!Char.IsLetter(text[first])) return false;
            int op = SkipSpace(text, first + 1, end);
            return op < end && "_^+-*=\\{".IndexOf(text[op]) >= 0;
        }

        private static int MathEnd(string text, int start, int end, int width, out string continuation)
        {
            continuation = null;
            int first = start + width;
            if (width > 2 || first == end || (width == 1 && Char.IsWhiteSpace(text[first]))) return start;
            for (int i = first; i < end; i++)
            {
                if (text[i] == '\\') { i++; continue; }
                if (text[i] != '$') continue;
                int size = Run(text, i, end);
                if (size != width) { i += size - 1; continue; }
                // Do not turn two separate prices into an inline formula.
                if (width == 1 && Char.IsWhiteSpace(text[i - 1])) return start;
                return i + width;
            }
            // Before the closing dollar is typed, require positive evidence
            // such as a TeX command or a variable followed by an operator.
            if (width == 1 && !MathPrefix(text, first, end)) return start;
            if (end == text.Length) continuation = width == 1 ? "$x + " : "$$x + ";
            return end;
        }

        // Consume a raw HTML element without letting a quoted attribute, a
        // comment, or a nested key such as <kbd><kbd>Alt</kbd>… end it early.
        // Never recurse on untrusted nesting depth.
        private static int ElementEnd(string text, int start, string name, out int depth)
        {
            depth = 1;
            while (start < text.Length)
            {
                int tag = text.IndexOf('<', start);
                if (tag < 0 || tag + 1 == text.Length) break;
                start = tag + 1;
                if (text.Length - tag >= 4 && String.CompareOrdinal(text, tag, "<!--", 0, 4) == 0)
                {
                    int close = text.IndexOf("-->", tag + 4, StringComparison.Ordinal);
                    if (close < 0) break;
                    start = close + 3;
                    continue;
                }
                bool closing = text[start] == '/';
                int word = start + (closing ? 1 : 0);
                if (word == text.Length || !Char.IsLetter(text[word])) continue;
                int next = word + name.Length;
                bool same = next < text.Length && (text[next] == '>' || Char.IsWhiteSpace(text[next])) &&
                    String.Compare(text, word, name, 0, name.Length, StringComparison.OrdinalIgnoreCase) == 0;
                if (closing && same)
                {
                    while (next < text.Length && Char.IsWhiteSpace(text[next])) next++;
                    if (next < text.Length && text[next] == '>')
                    {
                        if (--depth == 0) return next + 1;
                        start = next + 1;
                        continue;
                    }
                }
                char quote = '\0';
                for (start = word + 1; start < text.Length; start++)
                {
                    char c = text[start];
                    if (quote != '\0') { if (c == quote) quote = '\0'; continue; }
                    if (c == '<') break;
                    if (c == '"' || c == '\'') quote = c;
                    if (c != '>') continue;
                    if (!closing && same && text[start - 1] != '/') depth++;
                    start++;
                    break;
                }
            }
            return -1;
        }

        private static int HtmlEnd(string text, int start, int end, int quotes, out string opening)
        {
            opening = null;
            if (end - start >= 4 && String.CompareOrdinal(text, start, "<!--", 0, 4) == 0)
            {
                int close = text.IndexOf("-->", start + 4, StringComparison.Ordinal);
                if (close >= 0) return close + 3;
                opening = "<!-- ";
                return text.Length;
            }
            if (start + 1 == end || (!Char.IsLetter(text[start + 1]) && text[start + 1] != '/')) return start;
            char quote = '\0';
            int fallback = end;
            for (int i = start + 1; i < text.Length; i++)
            {
                if (i == end)
                {
                    i = Continuation(text, end, quotes);
                    if (i < 0) break;
                    end = LineEnd(text, i);
                    // Attribute values are already protected before the
                    // author types the closing quote and the final '>'.
                    if (quote != '\0' || text.IndexOf('=', i, end - i) >= 0) fallback = end;
                }
                char c = text[i];
                if (quote != '\0') { if (c == quote) quote = '\0'; continue; }
                if (c == '"' || c == '\'') { quote = c; continue; }
                if (c == '<') break;
                if (c != '>') continue;
                if (text[i - 1] == '/') return i + 1;
                // Raw code elements can include arbitrary Markdown characters.
                int n = start + 1;
                while (n < i && Char.IsLetter(text[n])) n++;
                if (n - start > 9 || (n < i && !Char.IsWhiteSpace(text[n]))) return i + 1;
                string tag = text.Substring(start + 1, n - start - 1).ToLowerInvariant();
                if (tag != "code" && tag != "pre" && tag != "script" && tag != "style" &&
                    tag != "kbd" && tag != "samp" && tag != "textarea" && tag != "tt" &&
                    tag != "var" && tag != "math") return i + 1;
                int depth;
                int after = ElementEnd(text, i + 1, tag, out depth);
                if (after >= 0) return after;
                var context = new StringBuilder();
                for (int level = 0; level < depth; level++) context.Append('<').Append(tag).Append('>');
                opening = context.Append("x ").ToString();
                return text.Length;
            }
            return fallback;
        }

        private static void Protect(bool[] skip, int from, int to)
        {
            for (int i = from; i < to; i++) skip[i] = true;
        }

        // Structural lines (titles, lists, quotes, tables) still contain
        // editable prose. A final period or a consumed hard break would
        // change their formatting, even if all words are spelled correctly.
        internal static bool Scan(string text, bool[] skip, out string continuation)
        {
            continuation = null;
            char fence = '\0';
            int fenceWidth = 0, fenceDepth = 0, fenceIndent = 0, protectedUntil = 0;
            // A document with many lines starting with '[' but only one ']'
            // shouldn't rescan all following lines for each possible label.
            int labelClosers = 0;
            for (int n = text.IndexOf(']'); n >= 0; n = text.IndexOf(']', n + 1)) labelClosers++;
            int itemMargin = 0;
            bool keepEnding = false;
            bool hardBreak = text.EndsWith("  ", StringComparison.Ordinal);
            int body = HeaderEnd(text);
            Protect(skip, 0, body);
            for (int line = body; line < text.Length; )
            {
                int end = LineEnd(text, line);
                int start = line == 0 && text[0] == '\ufeff' ? 1 : line;
                line = NextLine(text, end);
                keepEnding = false;
                int previousMargin = itemMargin;
                itemMargin = 0;
                int i = SkipSpace(text, start, end);
                if (i == end) continue;
                int depth = 0, margin = start;
                ReadQuotes(text, ref i, end, ref margin, ref depth, fence == '\0' ? 0 : fenceIndent);
                if (depth != 0) keepEnding = true;
                bool tab = text.IndexOf('\t', margin, i - margin) >= 0;
                bool indent = i - margin >= 4 || tab;
                if (fence != '\0')
                {
                    // A quoted example of a fence is still code. Only a
                    // delimiter in the original container can close the block.
                    if (depth == fenceDepth && !tab && i - margin <= fenceIndent + 3 &&
                        i < end && text[i] == fence)
                    {
                        int run = Run(text, i, end);
                        if (run >= fenceWidth && SkipSpace(text, i + run, end) == end) fence = '\0';
                    }
                    Protect(skip, start, end);
                    continue;
                }
                int definitionStart = -1;
                if (protectedUntil > start)
                {
                    if (protectedUntil >= end) continue;
                    i = protectedUntil;
                }
                else
                {
                    if (indent)
                    {
                        if (end == text.Length) continuation = "    x ";
                        Protect(skip, start, end);
                        continue;
                    }
                    int listIndent = 0, prefix;
                    while ((prefix = ListPrefix(text, i, end)) != i)
                    {
                        keepEnding = true;
                        i = SkipSpace(text, prefix, end);
                        if (i - prefix > 4)
                        {
                            if (end == text.Length) continuation = "    x ";
                            Protect(skip, start, end);
                            i = end;
                            break;
                        }
                        listIndent += i - margin;
                        margin = i;
                        ReadQuotes(text, ref i, end, ref margin, ref depth, 0);
                    }
                    if (i == end) continue;
                    // A list item can wrap without repeating the marker.
                    // Require the indentation of the original text column
                    // and stop at an empty line or a return to the margin.
                    if (depth == 0)
                    {
                        if (listIndent > 0) itemMargin = i - start;
                        else if (previousMargin > 0 && i - start >= previousMargin)
                        {
                            keepEnding = true;
                            itemMargin = previousMargin;
                        }
                    }
                    char c = text[i];
                    if (c == '`' || c == '~' || c == '$')
                    {
                        int width = Run(text, i, end);
                        if (c == '$' ? width == 2 && SkipSpace(text, i + width, end) == end :
                            width >= 3 && (c != '`' || text.IndexOf('`', i + width, end - i - width) < 0))
                        {
                            fence = c;
                            fenceWidth = width;
                            fenceDepth = depth;
                            fenceIndent = listIndent;
                            Protect(skip, start, end);
                            continue;
                        }
                    }
                    if (c == '#')
                    {
                        int hashes = Run(text, i, end);
                        if (hashes <= 6 && SpaceAfter(text, i + hashes, end)) keepEnding = true;
                    }
                    if (c == '[') definitionStart = i;
                }
                while (i < end)
                {
                    int from = i;
                    char c = text[i];
                    if (c == '\\' && i + 1 < end) { i += 2; continue; }
                    if (c == '`') i = SpanEnd(text, i, end, out continuation);
                    else if (c == '$')
                    {
                        int width = Run(text, i, end);
                        int after = MathEnd(text, i, end, width, out continuation);
                        if (after == i) { i += width; continue; }
                        i = after;
                    }
                    else if (c == '[')
                    {
                        i = Balanced(text, i, end, ']', depth, labelClosers, out continuation);
                        if (from == definitionStart && i < text.Length && text[i] == ':')
                        {
                            from = start;
                            i = DefinitionEnd(text, i, depth);
                        }
                        else if (i < text.Length && (text[i] == '(' || text[i] == '['))
                            i = Balanced(text, i, i < end ? end : LineEnd(text, i), text[i] == '(' ? ')' : ']',
                                depth, labelClosers, out continuation);
                    }
                    else if (c == '<')
                    {
                        i = HtmlEnd(text, i, end, depth, out continuation);
                        if (i == from) { i++; continue; }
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
            // Recreate only delimiter syntax, never a substring of the editor.
            if (fence != '\0')
            {
                // Represent the width of a list marker with anonymous bullets.
                // A later window can then recognize an indented closing fence.
                var context = new StringBuilder();
                if (fenceIndent % 2 != 0) context.Append(' ');
                for (int width = 2; width <= fenceIndent; width += 2) context.Append("- ");
                continuation = context.Append('>', fenceDepth).Append(fence, fenceWidth).Append("\nx ").ToString();
            }
            return keepEnding;
        }
    }
}
