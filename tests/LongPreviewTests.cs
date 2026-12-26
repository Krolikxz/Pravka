using System;
using System.Windows.Forms;

namespace Pravka
{
    internal static partial class Tests
    {
        private static void PreviewPointChecks()
        {
            Equal(true, LiveCorrection.Fresh(100, 599), "last valid millisecond");
            Equal(false, LiveCorrection.Fresh(100, 600), "expired at 500 milliseconds");
            Equal(false, LiveCorrection.Fresh(100, 99), "invalid time");
            Equal(true, LiveCorrection.Fresh(Int32.MaxValue - 10, Int32.MinValue + 1), "clock rollover");
            Equal(false, LiveCorrection.Fresh(Int32.MaxValue - 10, Int32.MinValue + 500), "expiry after rollover");

            const string lineBreak = "\r\n";
            string line = new string('я', Snapshot.Limit + 10) + " превет ";
            string text = line + lineBreak + "~~~" + lineBreak + line;
            int first = line.Length, second = text.Length;
            var point = LiveCorrection.PreviewPoint.Capture(text, first, first, 0, 12);
            Equal(true, point != null, "preview checked at the prose caret");
            if (point == null) return;
            Equal(null, LiveCorrection.PreviewPoint.Capture(text, first, second, 0, 12), "caret moved before callback");
            Equal(null, LiveCorrection.PreviewPoint.Capture(text, second, second, 0, 12), "same suffix inside code");
            Equal(null, LiveCorrection.PreviewPoint.Capture(text, first, first, 1, 12), "selection in preview");
            Equal(null, LiveCorrection.PreviewPoint.Capture(text, -1, -1, 0, 12), "invalid position");
            Equal(false, point.Matches(null, 12), "unreadable preview");
            using (var box = new TextBox { Multiline = true, WordWrap = false, Text = text })
            {
                var field = new NativeField(box.Handle, true);
                box.Select(first, 0);
                var prose = field.Read();
                Equal(true, point.Matches(prose, 12), "current preview text");
                box.Select(second, 0);
                var code = field.Read();
                Equal(prose.Text, code.Text, "identical bounded snapshots");
                Equal(false, point.Matches(code, 12), "different position after callback");

                // Change only a delimiter outside the bounded window, then
                // restore it. The original validation must remain invalid.
                string changed = "~~~" + text.Substring(3);
                box.Text = changed;
                box.Select(first, 0);
                var newer = field.Read();
                Equal(true, prose.IsSame(newer), "same caret, new markup outside window");
                Equal(false, point.Matches(newer, 13), "new revision");
                Equal(null, LiveCorrection.PreviewPoint.Capture(changed, first, first, 0, 13), "new fence");
                box.Text = text;
                box.Select(first, 0);
                Equal(false, point.Matches(field.Read(), 14), "original text restored");
            }
        }

        private static void LongPreviewChecks()
        {
            PreviewPointChecks();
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
