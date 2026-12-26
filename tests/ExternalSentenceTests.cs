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

        private static void CombinedSentenceEdits()
        {
            // Both the original and the new suffix must fit into 56 characters.
            const string fits = "Я знаю что вы автоматически проверяет электронные документы.";
            const string fixedBoth = "Я знаю, что вы автоматически проверяете электронные документы.";
            Equal(54, fits.Length - "Я знаю".Length, "combined edit source");
            Equal(56, fixedBoth.Length - "Я знаю".Length, "combined edit target");
            Live(fits, fixedBoth);
            Equal(fixedBoth, Preview(fits, defaults), "short combined edit");

            const string edge = "Я знаю что вы автоматически обрабатывает персональные данные.";
            const string onlyComma = "Я знаю, что вы автоматически обрабатывает персональные данные.";
            const string fixedEdge = "Я знаю, что вы автоматически обрабатываете персональные данные.";
            Equal(null, Edit.SentenceDifference(edge, fixedEdge), "cannot extend verb replacement");
            Live(edge, onlyComma);
            Equal(onlyComma, Preview(edge, defaults), "ordinary comma survives");
            Equal(fixedEdge, Preview(onlyComma, defaults), "word alone still fits");
            Full(edge, fixedEdge);
            foreach (string tail in new[] { ". ", "… ", "?!", "  ", "\u00a0 " })
            {
                string original = edge.TrimEnd('.') + tail;
                string expected = onlyComma.TrimEnd('.') + (Edit.Space(tail[0]) ? ". " : tail);
                string output = Preview(original, defaults);
                Equal(expected, output, "punctuation fallback with tail " + tail);
                var change = Edit.SentenceDifference(original, output);
                Equal(true, change != null && change.LongPunctuation, "long edit contains only punctuation");
                Equal(1, change.CommaOffsets.Length, "one inserted comma");
            }

            // The spelling pass shrinks the final word by two characters.
            // The original suffix, not the intermediate one, governs safety.
            const string typo = "Я знаю что сотрудники тоже знают наш новый электронный адрессс.";
            const string local = "Я знаю что сотрудники тоже знают наш новый электронный адрес.";
            const string complete = "Я знаю, что сотрудники тоже знают наш новый электронный адрес.";
            Equal(null, Edit.SentenceDifference(typo, complete), "oversized combined edit");
            Live(typo, local);
            Equal(local, Preview(typo, defaults), "keep the short spelling edit");
            Full(typo, complete);
        }

        private static void ShortFieldEdits()
        {
            const string typo = "превет ", corrected = "привет ";
            var edit = Edit.Difference(typo, corrected);
            string line = new string('я', Snapshot.Limit) + " " + typo;
            string text = line + "\r\n" + line;
            using (var box = new TextBox { Multiline = true, WordWrap = false, Text = text })
            {
                bool allowed = true, revokedDuringSelection = false;
                var field = new NativeField(box.Handle, sentenceAllowed: () => false,
                    writeAllowed: () => allowed && (!revokedDuringSelection || box.SelectionLength == 0),
                    canDeselect: () => allowed);
                box.Select(line.Length, 0);
                var first = field.Read();
                box.Select(box.TextLength, 0);
                var original = field.Read();
                Equal(Snapshot.Limit, original.Text.Length, "short input window");
                Equal(first.Text, original.Text, "identical suffixes at two carets");
                Equal(false, field.Replace(first, edit), "short edit at another identical suffix");
                Equal(text, box.Text, "other occurrence untouched");

                box.Select(box.TextLength - edit.OldText.Length, edit.OldText.Length);
                Equal(false, field.Replace(original, edit), "short edit after selection");
                Equal(edit.OldText, box.SelectedText, "existing selection untouched");

                string changed = text.Substring(0, text.Length - typo.Length - 2) + "ю " + typo;
                box.Text = changed;
                box.Select(box.TextLength, 0);
                Equal(original.Position, field.Read().Position, "same short edit position");
                Equal(false, field.Replace(original, edit), "short edit after context changed");
                Equal(changed, box.Text, "new context untouched");

                box.Text = text;
                box.Select(box.TextLength, 0);
                original = field.Read();
                allowed = false;
                Equal(false, field.Replace(original, edit), "short write permission revoked");
                Equal(0, box.SelectionLength, "denied edit did not select text");
                allowed = true;
                box.ReadOnly = true;
                Equal(false, field.Replace(original, edit), "short edit after read-only change");
                box.ReadOnly = false;
                box.Select(box.TextLength, 0);
                Equal(false, field.Replace(original, Edit.Difference("привот ", corrected)), "wrong short edit suffix");
                revokedDuringSelection = true;
                Equal(false, field.Replace(original, edit), "permission lost between selection and replacement");
                Equal(text, box.Text, "denied short edits left text intact");
                Equal(0, box.SelectionLength, "cancelled edit must not leave the suffix selected");
                Equal(original.Position, box.SelectionStart, "cancelled edit restores the caret");

                revokedDuringSelection = false;
                Equal(true, field.Replace(original, edit), "short edit without long sentence permission");
                Equal(text.Substring(0, text.Length - typo.Length) + corrected, box.Text, "only last word changed");
            }
        }

        // Simulate cancellation between EM_SETSEL and EM_REPLACESEL on an
        // isolated native control. No global keyboard state or focus needed.
        private static void CancelSelection(string text, Edit edit)
        {
            using (var box = new TextBox { Multiline = true, WordWrap = false, Text = text })
            {
                bool active = true;
                Action cancel = null;
                var field = new NativeField(box.Handle, preview: true, writeAllowed: delegate
                {
                    if (box.SelectionLength == 0) return true;
                    if (cancel != null) cancel();
                    return false;
                }, canDeselect: () => active);
                box.Select(text.Length, 0);
                var original = field.Read();
                Equal(false, field.Replace(original, edit), "new input during native selection");
                Equal(text, box.Text, "cancel before writing");
                Equal(text.Length, box.SelectionStart, "return to the original caret");
                Equal(0, box.SelectionLength, "release the temporary selection");
                box.SelectedText = "Я";
                Equal(text + "Я", box.Text, "next character doesn't overwrite the selected suffix");

                box.Text = text;
                box.Select(text.Length, 0);
                cancel = () => box.Select(0, 2);
                Equal(false, field.Replace(original, edit), "user moved the selection");
                Equal(0, box.SelectionStart, "preserve new selection start");
                Equal(2, box.SelectionLength, "preserve new selection length");

                box.Select(text.Length, 0);
                cancel = () => active = false;
                Equal(false, field.Replace(original, edit), "field changed during selection");
                Equal(edit.OldText, box.SelectedText, "no caret commands after losing the field");
                Equal(text, box.Text, "no text changed after cancellation");
            }
        }

        private static void ExternalSentenceChecks()
        {
            CombinedSentenceEdits();
            ShortFieldEdits();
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
            CancelSelection(finished, edit);
            CancelSelection("Превет ", Edit.Difference("Превет ", "Привет "));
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
                var denied = new NativeField(box.Handle, false, () => allowed, writeAllowed: () => false);
                Equal(false, denied.Replace(original, edit), "long context without write permission");
                Equal(0, box.SelectionLength, "denied long edit did not select text");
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
