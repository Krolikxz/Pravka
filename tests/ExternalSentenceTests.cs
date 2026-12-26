using System;
using System.Text;
using System.Windows.Forms;

namespace Pravka
{
    internal static partial class Tests
    {
        private static void CheckWrappedSpace(string tail, bool allowLong, bool allowLongWithoutDoubleSpace)
        {
            // Locate a wrap at the last space with the current font and DPI.
            using (var box = new TextBox { Multiline = true, WordWrap = true, Height = 90 })
            {
                for (int width = 60; width <= 96; width++)
                {
                    box.Width = width;
                    for (int n = Snapshot.Limit + 1; n <= Snapshot.Limit + 32; n++)
                    {
                        box.Text = new string('я', n) + tail;
                        box.Select(box.TextLength, 0);
                        int last = box.TextLength - 1;
                        int line = box.GetLineFromCharIndex(last);
                        if (line <= 0 || box.GetFirstCharIndexFromLine(line) != last) continue;
                        foreach (bool doubleSpace in new[] { true, false })
                        {
                            var field = new NativeField(box.Handle, false, () => true, doubleSpace);
                            var read = field.Read();
                            bool complete = doubleSpace ? allowLong : allowLongWithoutDoubleSpace;
                            string expected = complete ? box.Text : box.Text.Substring(box.TextLength - Snapshot.Limit);
                            Equal(expected, read == null ? null : read.Text, "context across a wrapped space");
                            Equal(complete, read != null && read.AtStart, "boundary across a wrapped space");
                        }
                        return;
                    }
                }
                Equal(true, false, "could not place the last space on a separate display line");
            }
        }

        private static void ExternalSentenceChecks()
        {
            string input = LongSentence.Replace(",", "");
            foreach (char delimiter in ".!?…")
            {
                Equal(true, LiveCorrection.IsDelimiter(delimiter), "external sentence delimiter " + delimiter);
                Equal(true, Snapshot.SentenceEnd(delimiter, 'а', false), "sentence end");
                Equal(true, Snapshot.SentenceEnd(' ', delimiter, false), "spaced sentence end");
            }
            Equal(true, Snapshot.SentenceEnd(' ', '\u00a0', true), "enabled double space");
            Equal(false, Snapshot.SentenceEnd(' ', ' ', false), "disabled double space");
            Equal(false, Snapshot.SentenceEnd(' ', 'а', true), "ordinary space");
            Equal(false, Snapshot.SentenceEnd(',', 'а', true), "unfinished text");
            CheckWrappedSpace("\u00a0", false, false);
            CheckWrappedSpace(" \u00a0", true, false);
            CheckWrappedSpace(".\u00a0", true, true);

            foreach (string tail in new[] { ".", "…", "! ", "? ", "  ", "\u00a0 " })
            {
                string text = "Первая фраза. " + input + tail;
                string fixedText = Preview(text, defaults);
                var change = Edit.SentenceDifference(text, fixedText);
                Equal(true, change != null && change.LongPunctuation, "long edit " + tail);
                if (change == null || !change.LongPunctuation) continue;
                Equal(5, change.CommaOffsets.Length, "one offset per new comma");
                Equal(0, change.CommaOffsets[0], "relative to first insertion point");
                var patch = new StringBuilder(change.OldText);
                if (change.Ending != '\0') patch.Remove(patch.Length - 2, 2).Append(change.Ending).Append(' ');
                for (int j = change.CommaOffsets.Length - 1; j >= 0; j--)
                {
                    int gap = change.CommaOffsets[j];
                    Equal(true, Edit.Space(patch[gap]), "insert only before an existing gap");
                    patch.Insert(gap, ',');
                }
                Equal(change.NewText, patch.ToString(), "cursor moves reproduce the checked text");
            }
            string finished = input + ".";
            var edit = Edit.SentenceDifference(finished, LongSentence + ".");
            bool allowed = true;
            using (var box = new TextBox { Multiline = true, WordWrap = false, Text = finished })
            {
                box.Select(box.TextLength, 0);
                var field = new NativeField(box.Handle, false, () => allowed);
                var original = field.Read();
                Equal(finished, original.Text, "approved field gets complete sentence");
                allowed = false;
                Equal(Snapshot.Limit, field.Read().Text.Length, "long context revoked");
                Equal(false, field.Replace(original, edit), "revoke after capture");
                allowed = true;
                box.Select(0, box.TextLength);
                Equal(null, field.Read(), "selection prevents long read");
                Equal(false, field.Replace(original, edit), "selection after capture");
                box.Select(box.TextLength - 1, 0);
                Equal(false, field.Replace(original, edit), "caret moved");
                box.Text = finished.Replace("книгу", "папку");
                box.Select(box.TextLength, 0);
                Equal(false, field.Replace(original, edit), "same length different text");
                box.Text = input + " ";
                box.Select(box.TextLength, 0);
                Equal(Snapshot.Limit, field.Read().Text.Length, "ordinary word in approved editor");
                box.Text += " ";
                box.Select(box.TextLength, 0);
                Equal(input + "  ", field.Read().Text, "double space in approved editor");
                Equal(Snapshot.Limit, new NativeField(box.Handle, false, () => true, false).Read().Text.Length,
                    "double space opt-out");
                box.Text = finished;
                box.Select(box.TextLength, 0);
                box.ReadOnly = true;
                Equal(null, field.Read(), "read-only after capture");
                Equal(false, field.Replace(original, edit), "read-only edit rejected");
                box.ReadOnly = false;
                box.MaxLength = finished.Length + 1;
                Equal(false, field.Replace(original, edit), "insufficient space for all commas");
                Equal(finished, box.Text, "no partial native edit");
            }
        }
    }
}
