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
        // A single unclosed backtick protects the rest of the line while typing.
        // A fenced block can extend across lines in a pasted document.
        private static readonly Regex Code = new Regex(@"```[\s\S]*?(?:```|\z)|`[^`\r\n]*`?");
        private readonly bool[] skip;

        internal TextProtection(string text)
        {
            Match command = Command.Match(text);
            if (!command.Success && text.IndexOfAny(Markers) < 0) return;
            skip = new bool[text.Length];
            if (text.IndexOf('`') >= 0)
                foreach (Match code in Code.Matches(text)) Mark(code);
            if (text.IndexOf('@') >= 0)
                foreach (Match mailbox in QuotedMailbox.Matches(text)) Mark(mailbox);
            foreach (Match path in PathStart.Matches(text))
                if (!At(path.Index)) Mark(path.Index, QuoteEnd(text, path.Index));
            for (; command.Success; command = command.NextMatch())
                if (!At(command.Index)) Mark(command.Index, CommandEnd(text, command.Index + command.Length));
            foreach (Match token in Token.Matches(text))
            {
                // A closing quote may be immediately followed by prose.
                int start = token.Index, end = start + token.Length;
                while (start < end && skip[start]) start++;
                if (start < end && Technical.Match(text, start, end - start).Success) Mark(start, end);
            }
        }

        // Stop an unfinished quote at the line boundary while typing.
        private static int QuoteEnd(string text, int start)
        {
            char open = text[start];
            char close = open == '«' ? '»' : open == '“' ? '”' : open == '„' ? '“' : open;
            int i = start + 1;
            while (i < text.Length && text[i] != '\r' && text[i] != '\n')
                if (text[i++] == close) break;
            return i;
        }

        private static int CommandEnd(string text, int i)
        {
            for (; i < text.Length && text[i] != '\r' && text[i] != '\n'; i++)
            {
                char c = text[i];
                if (c == '"' || c == '\'' || c == '«' || c == '“' || c == '„') i = QuoteEnd(text, i) - 1;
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
    }
}
