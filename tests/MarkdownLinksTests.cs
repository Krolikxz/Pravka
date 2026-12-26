namespace Pravka
{
    internal static partial class Tests
    {
        private static void MarkdownLinksChecks()
        {
            foreach (string br in new[] { "\n", "\r\n", "\r" })
            {
                foreach (string markup in new[] {
                    "[превет" + br + "проетк](пример \"превет\")",
                    "[текст](" + br + "проетк" + br + ")",
                    "![текст](" + br + "  проетк" + br + "  \"превет ghbdtn\"" + br + ")",
                    "[текст](файл" + br + "  'превет ) ghbdtn')",
                    "[текст](файл \"пример" + br + "  превет ghbdtn\")",
                    "[ссылка](<файл)проетк> \"превет ghbdtn\")",
                    "[метка][имя" + br + "  проетк]",
                    "<span" + br + " title=\"превет > ghbdtn\">",
                    "<code" + br + " class=\"превет\">" + br + "превет ghbdtn" + br + "</code>",
                    "<PRE " + br + "id='превет'>превет ghbdtn</pre" + br + ">",
                    "<script" + br + " async>превет ghbdtn</script>" })
                {
                    Full("Превет " + markup + " и проетк.", "Привет " + markup + " и проект.");
                    Live(markup + " проетк ", markup + " проект ");
                    Live(markup + " ", markup + " ");
                }

                foreach (string definition in new[] {
                    "[имя]:" + br + "  проетк",
                    "[превет]:" + br + "  проетк" + br + "  \"превет ghbdtn\"",
                    "[превет]: <путь с именем>" + br + "  (проетк ghbdtn)",
                    "[имя" + br + "  превет]: проетк 'пример" + br + "  превет ghbdtn'",
                    "[имя]: проетк \"пример \\\" и" + br + "  превет ghbdtn\"" })
                {
                    Full(definition + br + "проетк", definition + br + "Проект.");
                    Live(definition + br + "проетк ", definition + br + "Проект ");
                }

                Full("Набор [превет" + br + "проетк", "Набор [превет" + br + "Проект.");
                Full("[начало" + br + br + "проетк]", "[начало" + br + br + "Проект]");
                Full("[текст](путь" + br + "проетк", "[текст](путь" + br + "Проект.");
                Full("[имя]:" + br + "превет как дела?", "[имя]:" + br + "Привет, как дела?");
                Full("[имя]: путь" + br + "\"превет\" и проетк.", "[имя]: путь" + br + "\"Привет\" и проект.");
                Full("<span" + br + br + "проетк", "<span" + br + br + "Проект.");
                foreach (string partial in new[] {
                    "[текст](" + br + "  превет ",
                    "[текст](путь" + br + "  \"превет ghbdtn ",
                    "<span" + br + " title=\"пример превет ghbdtn ",
                    "<img alt=\"пример" + br + "  превет ghbdtn ",
                    "[имя]:" + br + "  проетк ",
                    "[имя]: проетк" + br + "  \"превет ghbdtn " })
                {
                    bool converted;
                    Equal(partial, engine.Apply(partial, defaults, false, true, out converted), "unfinished link");
                    Equal(false, converted, "unfinished link never switches layout");
                    Equal(true, TextProtection.ProtectedInPreview(partial, partial.Length), "link at caret");
                }
            }
        }
    }
}
