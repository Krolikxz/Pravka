using System;
using System.Windows.Forms;

namespace Pravka
{
    internal static partial class Tests
    {
        private static void LongPreviewChecks()
        {
            const string sentence = "Когда я вернусь мы поговорим о том как прошла наша встреча " +
                "с коллегами из другого города и почему нам было так важно обсудить " +
                "все детали нового проекта до начала следующей недели в спокойной обстановке " +
                "за большим круглым столом в нашем офисе";
            string corrected = sentence.Replace("вернусь мы", "вернусь, мы").Replace("том как", "том, как");
            string input = sentence + ".", expected = corrected + ".";
            Equal(true, input.Length > Snapshot.Limit, "sentence exceeds word context");
            Equal(null, Edit.Difference(input, expected), "ordinary edit remains short");
            var edit = Edit.SentenceDifference(input, expected);
            Equal(true, edit != null && edit.LongPunctuation, "preview commas only");
            if (edit == null) return;
            Equal(expected, input.Substring(0, input.Length - edit.OldText.Length) + edit.NewText, "preview patch");
            Equal(false, Edit.SentenceDifference("превет ", "Привет ").LongPunctuation, "ordinary preview word");
            Equal(null, Edit.SentenceDifference(input, input), "no preview edit");
            foreach (string tail in new[] { "!", "…", "?!", ". ", "  ", "\u00a0 " })
                Equal(true, Edit.SentenceDifference(sentence + tail, corrected + tail) != null, "preview tail " + tail);
            Equal(true, Edit.SentenceDifference(sentence + "  ", corrected + ". ") != null, "preview double space");
            Equal(null, Edit.SentenceDifference(sentence + " ", corrected + " "), "unfinished preview");
            Equal(null, Edit.SentenceDifference(input, corrected + "?"), "do not replace terminal punctuation");
            Equal(null, Edit.SentenceDifference(input, expected.Replace("наша", "ваша")), "changed word");
            Equal(null, Edit.SentenceDifference(input, expected.Replace("нашем", "Нашем")), "changed case");
            Equal(null, Edit.SentenceDifference(input, expected.Replace("город", "гор,од")), "comma inside word");
            Equal(null, Edit.SentenceDifference(input, expected.Replace("столом", "столом,,")), "duplicate comma");
            Equal(null, Edit.SentenceDifference(expected, input), "do not remove commas");
            foreach (string marker in new[] { "💬", "\u0060код\u0060", "A", "2", "\r\n", ". " })
                Equal(null, Edit.SentenceDifference(input.Replace("офисе", marker), expected.Replace("офисе", marker)),
                    "long preview boundary " + marker);

            using (var box = new TextBox { Multiline = true, WordWrap = true, Width = 165, Height = 90,
                ScrollBars = ScrollBars.Vertical })
            {
                const string prefix = "Первая строка.\r\n", suffix = " Следующее предложение.";
                box.Text = prefix + input + suffix;
                int caret = prefix.Length + input.Length;
                box.Select(caret, 0);
                var field = new NativeField(box.Handle, true);
                var external = new NativeField(box.Handle);
                Equal(true, box.GetLineFromCharIndex(caret - 1) > 1, "preview wraps");
                var original = field.Read();
                Equal(true, original != null, "read wrapped preview");
                if (original == null) return;
                Equal(input, original.Text, "complete logical line before caret");
                Equal(true, original.AtStart, "hard line break starts a new sentence");
                Equal(false, external.Replace(original, edit), "no long edit without permission");
                box.Text = prefix + input.Replace("наша", "ваша") + suffix;
                box.Select(caret, 0);
                Equal(false, field.Replace(original, edit), "same caret with newer text");
                box.Text = prefix + input + suffix;
                box.Select(caret, 0);
                Equal(true, field.Replace(original, edit), "replace across soft wraps");
                Equal(prefix + expected + suffix, box.Text, "unchanged prefix and tail");
                Equal(true, original.Confirms(field.Read(), edit), "confirm wrapped preview");
                box.Undo();
                Equal(prefix + input + suffix, box.Text, "native undo for long punctuation");
                box.Text = sentence + "  ";
                box.Select(box.TextLength, 0);
                original = field.Read();
                Equal(sentence + "  ", original == null ? null : original.Text, "preview double space across wraps");

                box.Text = new string('я', Snapshot.SentenceLimit) + " " + input;
                box.Select(box.TextLength, 0);
                original = field.Read();
                Equal(true, original != null && !original.AtStart, "truncated preview is not a sentence start");
                Equal(box.Text.Substring(box.TextLength - Snapshot.SentenceLimit),
                    original == null ? null : original.Text, "bounded preview");
                box.Select(0, 3);
                Equal(null, field.Read(), "skip selected preview");
                box.Select(box.TextLength, 0);
                box.ReadOnly = true;
                Equal(null, field.Read(), "skip read-only preview");
            }

            using (var box = new TextBox { Multiline = true, WordWrap = false, Text = input })
            {
                box.Select(box.TextLength, 0);
                var field = new NativeField(box.Handle, true);
                var ordinary = new NativeField(box.Handle).Read();
                Equal(true, ordinary != null && ordinary.Text.Length == Snapshot.Limit && !ordinary.AtStart,
                    "ordinary native context unchanged");
                box.Text = sentence + " ";
                box.Select(box.TextLength, 0);
                var word = field.Read();
                Equal(true, word != null && word.Text.Length == Snapshot.Limit, "normal word keeps short context");
            }
        }
    }
}
