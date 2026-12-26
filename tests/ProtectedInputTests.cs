namespace Pravka
{
    internal static partial class Tests
    {
        private static Snapshot InputWindow(string source, string identity, int size = Snapshot.Limit)
        {
            string text = source.Length <= size ? source : source.Substring(source.Length - size);
            return new Snapshot(text, source.Length <= size, identity == "native" ? source.Length : text.Length, identity);
        }

        private static void NativeFenceChecks(UndoMemory memory)
        {
            foreach (string marker in new[] { "~~~", "```" })
            {
                string prefix = "Предыдущая строка с обычным текстом.\r\n" + marker + "\r\n";
                string body = new string('я', 158) + " начало ";
                var context = new ProtectedInput();
                var line = new Snapshot(body, true, prefix.Length + body.Length, "native");
                var joined = ProtectedInput.WithPreviousLine(line, InputWindow(prefix + body, "uia.23"));
                Equal(Snapshot.Limit, joined.Text.Length, "opening in previous line " + marker);
                Equal(true, context.Suppresses(joined, memory), "joined fence " + marker);

                // At a sentence end the native provider can supply the entire
                // logical line, but its beginning is not the document start.
                body += new string('б', 55) + " превет. ";
                var sentence = new Snapshot(body, true, prefix.Length + body.Length, "native");
                Equal(true, body.Length > Snapshot.Limit && sentence.Position > body.Length, "long native line");
                Equal(true, context.Suppresses(sentence, memory), "fence before long native line " + marker);
                Equal(false, new ProtectedInput().Suppresses(sentence, memory), "new native subscription " + marker);
                Equal(false, context.Suppresses(InputWindow(body, "uia.24"), memory), "different field " + marker);
                Equal(false, context.Suppresses(sentence, memory), "previous field state discarded " + marker);
            }
        }

        private static void ChangingInputWindows(UndoMemory memory)
        {
            foreach (string visibleBreak in new[] { "\n", "\r", "\r\n" })
            {
                string block = "~~~\r\n" + new string('я', 164) + " слово ";
                string line = new string('б', 32) + " превет ";
                string visible = (block + "\r\n" + line).Replace("\r\n", visibleBreak);
                var context = new ProtectedInput();
                Equal(true, context.Suppresses(InputWindow(block, "native"), memory), "first line in code");
                var native = new Snapshot(line, true, block.Length + 2 + line.Length, "native");
                var view = InputWindow(visible.TrimEnd() + "\u00a0", "uia.23");
                var joined = ProtectedInput.WithPreviousLine(native, view);
                Equal(Snapshot.Limit, joined.Text.Length, "normalized presentation of terminal space");
                Equal(true, context.Suppresses(joined, memory), "normalized display line break");
                Equal(false, new ProtectedInput().Suppresses(joined, memory), "no permission from previous field");
            }

            foreach (string field in new[] { "native", "uia.23" })
            {
                var state = new ProtectedInput();
                string text = "~~~\n" + new string('а', 260) + "\n~~~\nОбычная строка. ";
                var complete = InputWindow(text, field, Snapshot.SentenceLimit);
                Equal(false, state.Suppresses(complete, memory), "both fences visible at sentence end");
                text += "второе ";
                Equal(false, state.Suppresses(InputWindow(text, field), memory), "only closing fence still visible");
                text += new string('я', 128) + " ";
                Equal(false, state.Suppresses(InputWindow(text, field), memory), "prose while window shifts");
                text += new string('б', 75) + " ";
                Equal(false, state.Suppresses(InputWindow(text, field), memory), "previous fence left the window");
                text += "\n~~~\n" + new string('в', 81) + " ";
                Equal(true, state.Suppresses(InputWindow(text, field), memory), "a new opening fence");
                text += new string('г', 125) + " превет ";
                Equal(true, state.Suppresses(InputWindow(text, field), memory), "new block after previous closing");
            }
        }

        private static void ProtectedInputChecks()
        {
            using (var memory = new UndoMemory())
            {
                NativeFenceChecks(memory);
                ChangingInputWindows(memory);
                foreach (string field in new[] { "native", "uia.23" })
                {
                    var deeplyNested = new ProtectedInput();
                    string nestedText = "";
                    for (int i = 0; i < 22; i++)
                    {
                        nestedText += new string('[', 88) + " статус " + i + " ";
                        Equal(true, deeplyNested.Suppresses(InputWindow(nestedText, field), memory), "deeply nested links");
                    }
                    foreach (var member in typeof(ProtectedInput).GetFields(
                        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance))
                    {
                        string value = member.GetValue(deeplyNested) as string;
                        if (value != null)
                            Equal(true, value.Length <= Snapshot.SentenceLimit && !value.Contains("статус"), "bounded input state");
                    }
                    Equal(false, deeplyNested.Suppresses(InputWindow("Превет ", field), memory), "fresh context after nesting");

                    var yaml = new ProtectedInput();
                    string header = "---\ntitle: " + new string('я', 136) + " ";
                    Equal(true, yaml.Suppresses(InputWindow(header, field), memory), "first metadata key");
                    header += new string('б', 70) + " проетк ";
                    Equal(true, yaml.Suppresses(InputWindow(header, field), memory), "long metadata value");
                    header += "\ntags:\n  - превет ";
                    Equal(true, yaml.Suppresses(InputWindow(header, field), memory), "metadata list");
                    header += "\n---\nпревет ";
                    Equal(false, yaml.Suppresses(InputWindow(header, field), memory), "prose after metadata");
                    Equal(false, new ProtectedInput().Suppresses(InputWindow("---\nпревет ", field), memory),
                        "horizontal rule before prose");
                    foreach (string[] example in new[] {
                        new[] { "git commit -m \"", "\", затем " },
                        new[] { "\"C:\\Каталог с пробелами\\", "\", затем " },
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
                        // The closing delimiter is still in the short window.
                        // It must not be remembered as a new opening delimiter.
                        foreach (string part in new[] { "второе ", new string('в', 100) + " ",
                            new string('г', 100) + " ", "превет " })
                        {
                            source += part;
                            Equal(false, context.Suppresses(InputWindow(source, field), memory),
                                "prose after closing marker " + field + " " + example[0] + " " + source.Length);
                        }
                    }

                    // Some providers report the space at the caret as a NBSP
                    // until another word is appended and it becomes a space.
                    string code = "~~~\r\n" + new string('я', 165) + " слово";
                    var spaces = new ProtectedInput();
                    Equal(true, spaces.Suppresses(InputWindow(code + "\u00a0", field), memory), "NBSP in code " + field);
                    code += " ещё фрагмент теста превет ";
                    Equal(true, spaces.Suppresses(InputWindow(code, field), memory), "normalized overlap " + field);

                    string command = "git commit -m \"fix [" + new string('я', 136) + " ";
                    var quoted = new ProtectedInput();
                    Equal(true, quoted.Suppresses(InputWindow(command, field), memory), "quoted bracket " + field);
                    command += new string('б', 80) + " ";
                    Equal(true, quoted.Suppresses(InputWindow(command, field), memory), "long quoted bracket " + field);
                    command += "] превет ";
                    Equal(true, quoted.Suppresses(InputWindow(command, field), memory), "still in command " + field);
                    command += "\", затем проетк ";
                    Equal(false, quoted.Suppresses(InputWindow(command, field), memory), "after command " + field);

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
