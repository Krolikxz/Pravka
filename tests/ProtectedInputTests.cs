namespace Pravka
{
    internal static partial class Tests
    {
        private static Snapshot InputWindow(string source, string identity, int size = Snapshot.Limit)
        {
            string text = source.Length <= size ? source : source.Substring(source.Length - size);
            return new Snapshot(text, source.Length <= size, identity == "native" ? source.Length : text.Length, identity);
        }

        private static void ProtectedInputChecks()
        {
            using (var memory = new UndoMemory())
            {
                foreach (string field in new[] { "native", "uia.23" })
                {
                    foreach (string[] example in new[] {
                        new[] { "git commit -m \"", "\", затем " },
                        new[] { "npm run test ", ", затем " },
                        new[] { "Код `", "` " }, new[] { "Код ``", "`` " },
                        new[] { "[", "](url) " }, new[] { "[ссылка](url \"", "\") " },
                        new[] { "![снимок](<", ">) " }, new[] { "<code>", "</code> " },
                        new[] { "$$\n", "\n$$\n" },
                        new[] { "Формула $x + ", "y$ " },
                        new[] { "Формула $$x + ", "y$$ " },
                        new[] { "10. ~~~\n    ", "\n    ~~~\n" },
                        new[] { "10. > ~~~\n    > ", "\n    > ~~~\n" },
                        new[] { "> 100. ~~~\n>      ", "\n>      ~~~\n" },
                        new[] { "    ", "\r\n" },
                        new[] { "<!-- ", "--> " }, new[] { "```cs\r\n", "\r\n```\r\n" },
                        new[] { "~~~\n", "\n~~~\n" }, new[] { "> ~~~\n> ", "\n> ~~~\n" }
                    })
                    {
                        var context = new ProtectedInput();
                        string source = example[0] + new string('я', 136) + " ";
                        Equal(true, context.Suppresses(InputWindow(source, field), memory), "opener " + example[0]);
                        for (int i = 0; i < 13; i++)
                        {
                            source += new string((char)('а' + i), 80) + " ";
                            Equal(true, context.Suppresses(InputWindow(source, field), memory), "continuous " + example[0]);
                        }
                        foreach (string word in new[] { "апрв ", "ghbdtn ", "превет ", "Они работает. " })
                        {
                            source += word;
                            int size = word.EndsWith(". ") ? Snapshot.SentenceLimit : Snapshot.Limit;
                            Equal(true, context.Suppresses(InputWindow(source, field, size), memory), "long " + example[0]);
                        }
                        source += example[1] + "проетк ";
                        Equal(false, context.Suppresses(InputWindow(source, field), memory), "resume prose " + example[0]);
                    }

                    var nested = new ProtectedInput();
                    string element = "<kbd><kbd>" + new string('я', 144) + " ";
                    Equal(true, nested.Suppresses(InputWindow(element, field), memory), "nested key tag");
                    element += new string('б', 80) + "</kbd> превет ";
                    Equal(true, nested.Suppresses(InputWindow(element, field), memory), "still inside outer key tag");
                    element += "</kbd> проетк ";
                    Equal(false, nested.Suppresses(InputWindow(element, field), memory), "after outer key tag");

                    string start = "git commit -m \"" + new string('а', 160) + " тест ";
                    string next = start + new string('а', 22) + " превет ";
                    var state = new ProtectedInput();
                    string heading = "# " + new string('я', 169) + " ";
                    Equal(false, state.Suppresses(InputWindow(heading, field), memory), "allow words in headings");
                    heading += new string('б', 39) + " ";
                    Equal(false, state.Suppresses(InputWindow(heading, field), memory), "allow words in long headings");
                    Equal(true, state.Suppresses(InputWindow(heading + " ", field), memory), "preserve Markdown hard break");
                    Equal(false, state.Suppresses(InputWindow(heading + " \nОбычная строка  ", field), memory),
                        "resume automatic punctuation after break");
                    state.Suppresses(InputWindow(start, field), memory);
                    Equal(true, state.Suppresses(InputWindow(next, field), memory), "window crossed limit");
                    Equal(true, state.Suppresses(InputWindow(next, field), memory), "duplicate event");
                    Equal(false, state.Suppresses(InputWindow(next.Replace("превет", "проетк"), field), memory),
                        "same caret with unrelated input");
                    state.Suppresses(InputWindow(start, field), memory);
                    Equal(true, state.Suppresses(InputWindow(next + "ответ, ", field), memory), "quoted comma");
                    Equal(true, state.Suppresses(InputWindow(next + "ответ, затем ", field), memory), "still quoted");
                    Equal(true, state.Suppresses(InputWindow(next + "ответ, затем \", ", field), memory), "pending prose");
                    Equal(false, state.Suppresses(InputWindow(next + "ответ, затем \", затем ", field), memory),
                        "resume after a separately typed comma");
                    state.Suppresses(InputWindow(start, field), memory);
                    Equal(false, state.Suppresses(InputWindow(next, "another"), memory), "different element");
                    state.Suppresses(InputWindow(start, field), memory);
                    Equal(false, new ProtectedInput().Suppresses(InputWindow(next, field), memory), "different subscription");
                    Equal(false, state.Suppresses(InputWindow("Превет ", field), memory), "replaced selection");
                }

                var line = new Snapshot("превет ", true, 50, "native");
                var previous = InputWindow("~~~\r\nпревет ", "uia");
                var joined = ProtectedInput.WithPreviousLine(line, previous);
                Equal(line.Position, joined.Position, "original caret");
                Equal(true, new ProtectedInput().Suppresses(joined, memory), "opening on previous line");
                Equal(line, ProtectedInput.WithPreviousLine(line, null), "missing UIA");
                Equal(line, ProtectedInput.WithPreviousLine(line, InputWindow("~~~\r\nдругой ", "uia")), "moved caret");
                Equal(line, ProtectedInput.WithPreviousLine(line, InputWindow(new string('я', 60) + "превет ", "uia")),
                    "outside document");
                Equal(line, ProtectedInput.WithPreviousLine(line, InputWindow(new string('я', 300) + "превет ", "uia", 1024)),
                    "outside word window");
            }
        }
    }
}
