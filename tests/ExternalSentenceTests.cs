using System;
using System.Text;
using System.Windows.Forms;

namespace Pravka
{
    internal static partial class Tests
    {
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
