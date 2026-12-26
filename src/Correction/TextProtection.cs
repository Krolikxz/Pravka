using System.Text.RegularExpressions;

namespace Pravka
{
    // Both passes use the original offsets. Layout remapping is one key per
    // letter and never changes the length of the input.
    internal sealed class TextProtection
    {
        private static readonly char[] Markers = { '.', '/', '\\', '#', '@', '$', '=', '`', ':', '{', '%', '(' };
        private static readonly Regex Token = new Regex(@"\S+");
        private static readonly Regex Technical = new Regex(
            @"[/\\#@$=`]|::|[\w-]\.\w|\w\(|\{[\w.-]+\}|%\w+%");
        // Bare arguments and variable names can look like layout mistakes.
        // Accept a prompt or an explicit command in prose, but not just
        // any mention of Git or npm followed by ordinary text.
        private static readonly Regex Command = new Regex(
            @"(?:^|(?<=[\r>$:]))[ \t]*(?:(?:git|npm|npx|pnpm|yarn|pip3?|dotnet|docker(?:-compose)?|" +
            @"kubectl|cargo)(?:\.exe)?[ \t]+(?=[-a-zA-Z0-9])" +
            @"|(?i:python3?|py)(?:\.exe)?[ \t]+(?=-|\S+\.py\b)" +
            @"|(?:const|let|var|return|function|def)[ \t]+(?=[\p{L}_$])" +
            @"|(?:if|for|while)[ \t]*\(|[a-zA-Z_]\w*[ \t]+=[ \t]+)" +
            @"|(?<![^\s>])(?i:git(?:\.exe)?[ \t]+(?:checkout|switch|branch|clone|commit|add|push|pull|merge|rebase|status|diff)" +
            @"|(?:npm|pnpm|yarn|pip3?)[ \t]+(?:run|install|add|uninstall))\b",
            RegexOptions.Multiline | RegexOptions.CultureInvariant);
        private static readonly Regex ProseAfterComma = new Regex(
            @"\G[ \t]+(?:а|и|затем|потом|чтобы|после|когда)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex PathStart = new Regex(
            @"[""'«“„](?:[A-Za-z]:[\\/]|\\\\|~?/|\.{1,2}[\\/]|%[\w()]+%[\\/])");
        private static readonly Regex QuotedMailbox = new Regex(
            @"(?<!\\)""(?:[^""\\\r\n]|\\[^\r\n])*""@[\w.-]+");
        private readonly bool[] skip;
        internal readonly bool KeepEnding;
        // A canonical opening delimiter for a protection-only scan at the
        // next boundary. Contains no words, names or paths from the document.
        internal readonly string Continuation;

        internal TextProtection(string text)
        {
            Match command = Command.Match(text);
            bool markdown = MarkdownProtection.Possible(text);
            if (!markdown && !command.Success && text.IndexOfAny(Markers) < 0) return;
            skip = new bool[text.Length];
            if (markdown) KeepEnding = MarkdownProtection.Scan(text, skip, out Continuation);
            if (text.IndexOf('@') >= 0)
                foreach (Match mailbox in QuotedMailbox.Matches(text)) Mark(mailbox);
            foreach (Match path in PathStart.Matches(text))
            {
                if (At(path.Index)) continue;
                int end = QuoteEnd(text, path.Index);
                Mark(path.Index, end);
                char open = text[path.Index];
                if (end == text.Length && text[end - 1] != ClosingQuote(open))
                    Continuation = open + @"C:\x ";
            }
            for (; command.Success; command = command.NextMatch())
            {
                if (At(command.Index)) continue;
                char quote;
                int end = CommandEnd(text, command.Index + command.Length, out quote);
                Mark(command.Index, end);
                // A command outside markup owns its quoted argument, even
                // when the argument itself contains an opening Markdown tag.
                if (end == text.Length && (Continuation == null || quote != '\0'))
                {
                    // Reuse CommandEnd on the next suffix, including an open
                    // quoted argument. A pending stop needs its following space.
                    char last = text[end - 1];
                    string pending = ".!?…,—–".IndexOf(last) >= 0 ? last.ToString() : " ";
                    if (end > 1 && text[end - 2] == ',' && Edit.Space(last)) pending = ", ";
                    Continuation = "git status " + (quote == '\0' ? "" : quote.ToString()) + "x" + pending;
                }
            }
            foreach (Match token in Token.Matches(text))
            {
                // A closing quote may be immediately followed by prose.
                int start = token.Index, end = start + token.Length;
                while (start < end && skip[start]) start++;
                if (start == end) continue;
                // A slash in </span> or a URL inside a Markdown footnote
                // should not turn adjacent prose into a path. Real technical
                // markers outside the masked region still protect the token.
                for (Match hit = Technical.Match(text, start, end - start); hit.Success; hit = hit.NextMatch())
                {
                    if (skip[hit.Index]) continue;
                    Mark(start, end);
                    break;
                }
            }
        }

        private static char ClosingQuote(char open)
        {
            return open == '«' ? '»' : open == '“' ? '”' : open == '„' ? '“' : open;
        }

        // A pasted command can have a complete multiline argument. Without
        // its closing quote only the current line is known to be protected.
        private static int QuoteEnd(string text, int start, bool command = false)
        {
            char close = ClosingQuote(text[start]);
            int boundary = text.Length;
            for (int i = start + 1; i < text.Length; i++)
            {
                if (text[i] == close) return i + 1;
                if (text[i] != '\r' && text[i] != '\n') continue;
                if (!command) return i;
                if (boundary == text.Length) boundary = i;
            }
            return boundary;
        }

        private static int CommandEnd(string text, int i, out char quote)
        {
            quote = '\0';
            for (; i < text.Length && text[i] != '\r' && text[i] != '\n'; i++)
            {
                char c = text[i];
                if (c == '"' || c == '\'' || c == '«' || c == '“' || c == '„')
                {
                    int next = QuoteEnd(text, i, true);
                    if (next == text.Length && (next == i + 1 || text[next - 1] != ClosingQuote(c))) quote = c;
                    i = next - 1;
                }
                else if (c == ',' && ProseAfterComma.IsMatch(text, i + 1)) return i + 1;
                else if (i + 1 < text.Length && char.IsWhiteSpace(text[i + 1]) &&
                    (c == '—' || c == '–' || (".!?…".IndexOf(c) >= 0 && !char.IsWhiteSpace(text[i - 1]))))
                    return i + 1;
            }
            return i;
        }

        private void Mark(Match range) { Mark(range.Index, range.Index + range.Length); }

        private void Mark(int start, int end)
        {
            for (int i = start; i < end; i++) skip[i] = true;
        }

        internal bool At(int index) { return skip != null && skip[index]; }

        // Our editor owns the document. Before queueing a bounded suffix, check
        // whether its opening delimiter would be outside the worker's view.
        // Never request a full document from an external application.
        internal static bool ProtectedInPreview(string document, int caret)
        {
            if (caret < 1 || caret > document.Length) return true;
            bool pending;
            if (caret <= MarkdownProtection.HeaderEnd(document, out pending) || pending) return true;
            string prefix = document.Substring(0, caret);
            if (new TextProtection(prefix).ProtectedEnding(prefix)) return true;
            // A soft break in existing code, a label or a command argument
            // may only become clear from the closing delimiter to the right.
            // Don't scan ordinary trailing prose on every key boundary.
            if (caret == document.Length) return false;
            const string open = "$`[<\"'«“„";
            for (int i = 0; i < open.Length; i++)
            {
                char start = open[i];
                char close = start == '[' ? ']' : start == '<' ? '>' : ClosingQuote(start);
                // A reference definition can have a parenthesized title
                // extending beyond the line containing the complete label.
                if (prefix.IndexOf(start) >= 0 && (document.IndexOf(close, caret) >= 0 ||
                    (start == '[' && document.IndexOf(')', caret) >= 0)))
                    return new TextProtection(document).At(caret - 1);
            }
            return false;
        }

        internal bool ProtectedEnding(string text)
        {
            int last = text.Length - 1;
            while (last >= 0 && Edit.Space(text[last])) last--;
            return last < 0 || At(last) || (KeepEnding && text.Length - last > 2);
        }
    }
}
