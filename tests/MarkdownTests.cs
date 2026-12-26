namespace Pravka
{
    internal static partial class Tests
    {
        private static void MarkdownChecks()
        {
            foreach (string protectedText in new[] {
                "``превет ` ghbdtn в течении дня``",
                "````cs\r\n```\r\nпревет ghbdtn\r\n````",
                "~~~lang\nпревет ghbdtn\nОни работает.\n~~~~",
                "  ~~~\nпревет\n```\nghbdtn\n~~~",
                "> ```\n> превет ghbdtn\n> ```",
                "    превет ghbdtn", "\tпревет ghbdtn",
                "[превет][проетк]", "[[превет ghbdtn]]", "[проетк]: /test \"превет\"",
                "![превет](img/проетк.png \"превет ghbdtn\")",
                "[текст](путь(превет)/проетк \"превет ) ghbdtn\")",
                "<!-- превет как дела.\r\nновая проект. ghbdtn -->",
                "<code>превет ghbdtn</code>", "<PRE class=\"x > превет\">\nпревет ghbdtn\n</pre>",
                "<span title=\"x > превет ghbdtn\">",
                "<div title=\"превет ghbdtn\">", "<https://пример.рф/превет>",
                "***", "---", "|:---|---:|", "~~готово~~"
            })
            {
                Full(protectedText, protectedText);
                Live(protectedText + " ", protectedText + " ");
            }

            foreach (string prefix in new[] { "# ", "### ", "  ## ", "> ", "> > ", "- ", "* ",
                "1. ", "23) ", "- [ ] ", "- [x] ", "| строка | " })
            {
                Full(prefix + "Превет", prefix + "Привет");
                Live(prefix + "Превет  ", prefix + "Привет  ");
            }
            Full("## Заголовок", "## Заголовок");
            foreach (string br in new[] { "\n", "\r", "\r\n" })
            {
                foreach (string marker in new[] { "- ", "  + ", "1. ", "* ", "2) " })
                {
                    string margin = new string(' ', marker.Length);
                    string item = marker + "Пункт" + br + margin + "Его продолжение" + br + margin;
                    if (margin.Length < 4)
                    {
                        Full(item + "Проетк", item + "Проект");
                        Live(item + "Проетк  ", item + "Проект  ");
                    }
                    string line = item + "Пример  ";
                    Equal(true, TextProtection.ProtectedInPreview(line, line.Length), "continued list break");
                }
                foreach (string prefix in new[] { "- Пункт" + br, "1. Пункт" + br + "  ",
                    "- Пункт" + br + br + "  ", "- Пункт" + br + "Текст" + br + "  ", "> Цитата" + br })
                    Live(prefix + "Пример  ", prefix + "Пример. ");
            }
            Full("## превет  ", "## привет  ");
            Full("### Превет ###", "### Привет ###");
            Full("| Превет | `превет` |\n|---|---|\n| проетк | ghbdtn |",
                "| Привет | `превет` |\n|---|---|\n| проект | привет |");
            Full("Превет **проетк** и _спасиба_!", "Привет **проект** и _спасибо_!");
            Full("Проверь ~~превет~~ и `проетк`.", "Проверь ~~привет~~ и `проетк`.");
            Full("Превет [пример](превет) и проетк.", "Привет [пример](превет) и проект.");
            Full("Превет\r\n~~~js\r\nпревет ghbdtn\r\n~~~\r\nспасиба", "Привет\r\n~~~js\r\nпревет ghbdtn\r\n~~~\r\nСпасибо.");
            Full("<!-- превет\nпроетк --> проетк.", "<!-- превет\nпроетк --> проект.");
            Full("Код <code>проетк</code> и превет.", "Код <code>проетк</code> и привет.");
            foreach (string marker in new[] { "~~~", "```" })
            {
                string block = marker + "\n> " + marker + "\nПревет. Они работает.\n" + marker + "\n";
                Full(block + "Превет.", block + "Привет.");
                Full("\ufeff" + block + "Превет.", "\ufeff" + block + "Привет.");
                string list = "10. " + marker + "\n    Превет.\n    " + marker + "\n";
                Full(list + "Превет.", list + "Привет.");
                string quoted = "> " + marker + "\n> превет.\n> " + marker + "\n";
                Full(quoted + "Превет.", quoted + "Привет.");
            }
            foreach (string indent in new[] { ">     ", " \t", "1.     ", " -     " })
                Full(indent + "Превет. Они работает.", indent + "Превет. Они работает.");
            Full("Код `пример\nПревет. Они работает.` и проетк.", "Код `пример\nПревет. Они работает.` и проект.");
            Full("Пример ``abc\r\nПревет. ` ghbdtn`` и превет.", "Пример ``abc\r\nПревет. ` ghbdtn`` и привет.");
            Full("Код `пример\n\nпревет.", "Код `пример\n\nПривет.");
            const string metadata = "---\ntitle: превет\ntags:\n  - проетк\n  - ghbdtn\n---\n";
            Full(metadata + "превет.", metadata + "Привет.");
            Full("\ufeff" + metadata + "превет.", "\ufeff" + metadata + "Привет.");
            Full("---\nпревет.\n---", "---\nПривет.\n---");
            Full("---\nПример: текст\nпревет.\n---", "---\nПример: текст\nПривет.\n---");
            Equal(true, TextProtection.ProtectedInPreview(metadata + "превет.", 17), "inside existing YAML");
            foreach (string input in new[] {
                "---\ntitle: превет ", "\ufeff---\r\nname: ghbdtn ",
                "---\ntags:\n  - проетк ", "---\ntitle: |\n  Превет. Они работает. " })
            {
                Equal(true, TextProtection.ProtectedInPreview(input, input.Length), "pending metadata");
                Equal(null, LiveCorrection.PreviewPoint.Capture(input, input.Length, input.Length, 0, 4),
                    "do not queue a word inside pending metadata");
                string closed = input + "\n---\nПревет ";
                Equal(false, TextProtection.ProtectedInPreview(closed, closed.Length), "resumed after metadata");
            }
            foreach (string input in new[] { "---\nпревет ", "---\nТекст без ключа. ", "---\nname: text\nПревет " })
                Equal(false, TextProtection.ProtectedInPreview(input, input.Length), "horizontal rule before prose");
            Full("$$\nпревет ghbdtn\nОни работает.\n$$\nпроетк.",
                "$$\nпревет ghbdtn\nОни работает.\n$$\nПроект.");
            Full("Формула $x + превет + ghbdtn + y$ и проетк.", "Формула $x + превет + ghbdtn + y$ и проект.");
            Full("Сумма $10 за проетк и $15 за отчёт.", "Сумма $10 за проект и $15 за отчёт.");
            Full("Проверь ``превет ` проетк`` и превет.", "Проверь ``превет ` проетк`` и привет.");
            Live("Здесь [проетк](пример \"превет ", "Здесь [проетк](пример \"превет ");
            Live("Описание <!-- превет ", "Описание <!-- превет ");
            Live("~~~cs\r\nпревет  ", "~~~cs\r\nпревет  ");
            Live("~~~cs\r\nпревет\r\n~~~\r\nпревет ", "~~~cs\r\nпревет\r\n~~~\r\nПривет ");
            Live("Пример [имя](превет) проетк ", "Пример [имя](превет) проект ");
            Live("Текст **проетк ", "Текст **проект ");
            Live("Здесь **выделен** текст  ", "Здесь **выделен** текст  ");
            Live("Здесь [ссылка](url) и текст  ", "Здесь [ссылка](url) и текст  ");
            Full("Слово __проетк__ и имя_превет_тест.", "Слово __проект__ и имя_превет_тест.");
            Full("Имя_превет_ и _превет_имя.", "Имя_превет_ и _превет_имя.");
            foreach (int length in new[] { 191, 192, 193, 1023, 1024, 1025 })
            {
                string text = new string('я', length) + " превет ";
                foreach (string start in new[] { "~~~\r\n", "```cs\r\n", "Код `", "<!--\n", "git commit -m \"" })
                {
                    string partial = start + text;
                    Equal(true, TextProtection.ProtectedInPreview(partial + "дальше", partial.Length),
                        "distant opener before preview caret " + length);
                }
                string after = "~~~\n" + text + "\n~~~\nпроетк ";
                Equal(false, TextProtection.ProtectedInPreview(after, after.Length),
                    "resume after closing fence " + length);
            }

            var settings = defaults.Copy();
            string error;
            PersonalReplacements pairs;
            if (!PersonalReplacements.TryParse("апрв = аппрув", out pairs, out error))
                throw new System.InvalidOperationException(error);
            settings.Replacements = pairs;
            bool converted;
            const string sample = "~~~\nапрв ghbdtn\n~~~\nЖду апрв [апрв](проетк).";
            Equal("~~~\nапрв ghbdtn\n~~~\nЖду аппрув [апрв](проетк).",
                engine.Apply(sample, settings, true, true, out converted), "personal replacement next to markup");
            Equal(false, converted, "no layout switch from a Markdown block");
            foreach (string input in new[] { "``пример ghbdtn ", "~~~\nghbdtn ", "<!-- ghbdtn ", "[текст](файл \"ghbdtn " })
            {
                Equal(input, engine.Apply(input, settings, false, true, out converted), "protected at caret");
                Equal(false, converted, "no layout switch within markup");
            }
        }
    }
}
