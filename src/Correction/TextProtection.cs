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
        // Standalone commands and declarations can contain bare arguments
        // that look like Russian words typed on the wrong keyboard.
        private static readonly Regex Command = new Regex(
            @"^[ \t]*(?:(?:git|npm|npx|pnpm|yarn|pip|dotnet|docker|kubectl|cargo)[ \t]+[-a-zA-Z0-9]" +
            @"|(?:const|let|var|return|function|def)[ \t]+[A-Za-z_$])[^\r\n]*", RegexOptions.Multiline);
        // A single unclosed backtick protects the rest of the line while typing.
        // A fenced block can extend across lines in a pasted document.
        private static readonly Regex Code = new Regex(@"```[\s\S]*?(?:```|\z)|`[^`\r\n]*`?");
        private readonly bool[] skip;

        internal TextProtection(string text)
        {
            Match command = Command.Match(text);
            if (!command.Success && text.IndexOfAny(Markers) < 0) return;
            skip = new bool[text.Length];
            for (; command.Success; command = command.NextMatch()) Mark(command);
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
