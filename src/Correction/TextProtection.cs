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
        // A single unclosed backtick protects the rest of the line while typing.
        // A fenced block can extend across lines in a pasted document.
        private static readonly Regex Code = new Regex(@"```[\s\S]*?(?:```|\z)|`[^`\r\n]*`?");
        private readonly bool[] skip;

        internal TextProtection(string text)
        {
            if (text.IndexOfAny(Markers) < 0) return;
            skip = new bool[text.Length];
            if (text.IndexOf('`') >= 0)
                foreach (Match code in Code.Matches(text)) Mark(code);
            foreach (Match token in Token.Matches(text))
                if (Technical.IsMatch(token.Value)) Mark(token);
        }

        private void Mark(Match range)
        {
            int end = range.Index + range.Length;
            for (int i = range.Index; i < end; i++) skip[i] = true;
        }

        internal bool At(int index) { return skip != null && skip[index]; }
    }
}
