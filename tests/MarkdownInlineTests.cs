using System.Linq;

namespace Pravka
{
    internal static partial class Tests
    {
        private static void CheckMarkdownNeighbours(string source, string expected)
        {
            Full(source, expected);
            var review = CorrectionReview.Create(engine, source, defaults);
            Equal(expected, review.Result(), "review next to markup " + source);
            Equal(false, review.Choices.Any(c => c.Optional), "no hints inside markup " + source);
        }

        private static void MarkdownInlineChecks()
        {
            const string sample = "текст ghbdtn превет одеть пальто конец";
            foreach (string markup in new[] {
                "<kbd>" + sample + "</kbd>",
                "<SAMP class='samples'>" + sample + "</samp>",
                "<textarea name=\"превет\">" + sample + "</textarea>",
                "<tt>" + sample + "</tt>",
                "<kbd><kbd>Alt</kbd> " + sample + "</kbd>",
                "<kbd><kbd data-attr='>' /> " + sample + "</kbd>",
                "<pre><!-- </pre> --> " + sample + "</pre>",
                "<pre><code title='</pre>'>" + sample + "</code></pre >",
                "<math>" + sample + "</math>",
                "<var>" + sample + "</var>",
                @"$x + \$ + " + sample + " + y$",
                @"$$x + \$30 + " + sample + " + y$$",
                @"$$ x + $1 + " + sample + " + y $$",
                @"$\text{цена \$30 и " + sample + "} + x$",
                "[пример с <span title=']'>код</span> и " + sample + "](адрес)",
                "[пример с <!-- ] --> и " + sample + "](адрес)",
                "[пример с `]` и " + sample + "](адрес)",
                "![пример с ``[`` и " + sample + "](превет.md)",
                @"[пример с \] и " + sample + @"](путь\)файл)",
                "[ссылка](<a\\>b> \"текст \\\" " + sample + "\")",
                "`C:\\путь с пробелами\\превет ghbdtn одеть пальто.txt`"
            })
            {
                CheckMarkdownNeighbours("Превет " + markup + " и проетк.", "Привет " + markup + " и проект.");
                Live(markup + " проетк ", markup + " проект ");
            }

            // An escaped opening delimiter must not consume the prose after it.
            Full(@"Стоимость \$10 за проетк.", @"Стоимость \$10 за проект.");
            Live("Сумма $10 за проетк ", "Сумма $10 за проект ");
            Live("Цена $USD за проетк ", "Цена $USD за проект ");
            Live("Формула $x + превет ", "Формула $x + превет ");
            Live(@"Формула $\text{текст проетк ", @"Формула $\text{текст проетк ");
            Live("Пример $$ x + ghbdtn ", "Пример $$ x + ghbdtn ");
            Live("Формула $x + превет + y$ и проетк ", "Формула $x + превет + y$ и проект ");
            const string line = "Пример $текст превет ";
            Equal(true, TextProtection.ProtectedInPreview(line + "дальше$ и проетк.", line.Length),
                "caret inside already delimited formula");
            Equal(false, TextProtection.ProtectedInPreview("За $10 проетк и $15", "За $10 проетк ".Length),
                "caret between prices");
            Full("<span>проетк и превет</span>", "<span>проект и привет</span>");
            Full("Вот проетк[1](https://a.org/превет).", "Вот проект[1](https://a.org/превет).");
            Full("Путь https://site.test/проетк[1](url).", "Путь https://site.test/проетк[1](url).");
            Full("[demo]: <file\\>name>\n  \"текст ghbdtn превет одеть пальто\"\nпроетк.",
                "[demo]: <file\\>name>\n  \"текст ghbdtn превет одеть пальто\"\nПроект.");
            foreach (string marker in new[] { "_", "__" })
            {
                string phrase = marker + "превет и проетк" + marker;
                string fixedPhrase = marker + "привет и проект" + marker;
                CheckMarkdownNeighbours("Текст " + phrase + ".", "Текст " + fixedPhrase + ".");
                Full(phrase + " и " + phrase, fixedPhrase + " и " + fixedPhrase);
                Full("Не менять имя" + phrase + " и " + phrase + "имя.",
                    "Не менять имя" + phrase + " и " + phrase + "имя.");
                Full("Код " + marker + "превет_и_проетк" + marker + ".", "Код " + marker + "превет_и_проетк" + marker + ".");
                Full("Слово " + marker + "превет в конце\nпроетк" + marker, "Слово " + marker + "превет в конце\nпроетк" + marker);
                Full("Вот " + marker + "превет, проетк" + marker + ".", "Вот " + marker + "привет, проект" + marker + ".");
            }
            Full(@"Введи \` и проетк.", @"Введи \` и проект.");
            Full(@"Введи \\`" + sample + "` и проетк.", @"Введи \\`" + sample + "` и проект.");

            foreach (string newline in new[] { "\n", "\r\n" })
            foreach (string marker in new[] { "- ", "1. ", "10. ", "- - " })
            {
                string quote = new string(' ', marker.Length) + "> ";
                string start = marker + "> ~~~md" + newline + quote;
                string block = start + sample + newline + quote + "~~~" + newline;
                CheckMarkdownNeighbours(block + "проетк.", block + "Проект.");
                Live(start + "ghbdtn ", start + "ghbdtn ");
                Live(block + "проетк ", block + "Проект ");
            }
        }
    }
}
