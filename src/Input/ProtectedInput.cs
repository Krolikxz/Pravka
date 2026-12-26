namespace Pravka
{
    // Per focused subscription, owned by the live worker. Carry only the kind
    // of open delimiter and a keyed overlap stamp. Stored state can veto an
    // edit, never authorize one or supply any text for a replacement.
    internal sealed class ProtectedInput
    {
        private const int Overlap = 24;
        private const string Header = "---\nx: x ";
        private string identity, stamp, opening;
        private bool keepEnding, tooDeep;
        private int position, proseLength = -1;

        private int AppendedAt(Snapshot current, UndoMemory memory)
        {
            if (stamp == null || current.Identity != identity) return -1;
            string text = current.Text;
            // Native AtStart can mean the start of this logical line. A
            // sentence-sized read may omit a fence on a preceding line.
            if (current.AtStart && (identity != "native" || current.Position <= text.Length)) return -1;
            if (identity == "native")
            {
                int delta = current.Position - position;
                int end = text.Length - delta;
                if (delta < 0) return -1;
                if (end >= Overlap && memory.ContextStamp(text, end - Overlap, Overlap) == stamp) return end;
                // A supplementary UIA view may represent an EDIT line break
                // with one character instead of CRLF, or vice versa. Accept
                // only the two exact position counts and a matching stamp.
                if (delta == 0 || text.Length > Snapshot.Limit || delta > 2 * (text.Length - Overlap)) return -1;
                int single = 0, pair = 0;
                for (int i = text.Length - 1; i >= Overlap && single < delta; i--)
                {
                    single++;
                    pair++;
                    if (text[i] == '\r' || text[i] == '\n')
                    {
                        pair++;
                        if (text[i] == '\n' && text[i - 1] == '\r') i--;
                    }
                    if (i >= Overlap && i != end && (single == delta || pair == delta) &&
                        memory.ContextStamp(text, i - Overlap, Overlap) == stamp) return i;
                }
                return -1;
            }

            // UI Automation exposes a suffix length rather than an absolute
            // offset. Only consider word boundaries within one short window.
            int minimum = System.Math.Max(Overlap, text.Length - Snapshot.Limit + Overlap);
            for (int end = text.Length; end >= minimum; end--)
                if (LiveCorrection.IsDelimiter(text[end - 1]) &&
                    memory.ContextStamp(text, end - Overlap, Overlap) == stamp) return end;
            return -1;
        }

        // The native edit snapshot stops at a hard line break. A UIA range
        // ending in the exact same suffix can also expose the previous line.
        // Keep the native caret position for verifying the next overlap.
        internal static Snapshot WithPreviousLine(Snapshot native, Snapshot view)
        {
            if (view == null || view.Text.Length <= native.Text.Length ||
                view.Text.Length > Snapshot.Limit || view.Text.Length > native.Position ||
                !view.Text.Replace('\u00a0', ' ').EndsWith(native.Text.Replace('\u00a0', ' '),
                    System.StringComparison.Ordinal)) return native;
            return new Snapshot(view.Text, view.AtStart, native.Position, native.Identity);
        }

        private void Remember(Snapshot current, UndoMemory memory)
        {
            identity = current.Identity;
            position = current.Position;
            stamp = memory.ContextStamp(current.Text, current.Text.Length - Overlap, Overlap);
        }

        internal bool Suppresses(Snapshot current, UndoMemory memory)
        {
            int added = AppendedAt(current, memory);
            if (tooDeep && added >= 0)
            {
                Remember(current, memory);
                return true;
            }
            int end = current.Text.Length;
            bool continuing = added >= 0 && opening != null;
            bool resumed = added >= 0 && proseLength >= 0;
            string sample = continuing ? opening + current.Text.Substring(added) :
                resumed ? current.Text.Substring(System.Math.Max(0, added - proseLength)) : current.Text;
            bool pendingHeader = false;
            if (continuing ? opening == Header : current.AtStart && !resumed)
                MarkdownProtection.HeaderEnd(sample, out pendingHeader);
            var ranges = new TextProtection(sample);
            bool sameLine = added >= 0 && current.Text.IndexOf('\n', added) < 0 && current.Text.IndexOf('\r', added) < 0;
            keepEnding = end >= Overlap && (ranges.KeepEnding || (keepEnding && sameLine));
            opening = end < Overlap ? null : pendingHeader ? Header : ranges.Continuation;
            // Repeatedly nested links or tags must not grow the synthetic
            // prefix indefinitely. Veto until a fresh context is available.
            tooDeep = opening != null && opening.Length > Snapshot.SentenceLimit;
            if (tooDeep)
            {
                opening = null;
                proseLength = -1;
                keepEnding = false;
                Remember(current, memory);
                return true;
            }
            // A closing fence can stay visible after its opener has left
            // the window. Do not propagate a second, fictitious open block.
            // Only this veto scan uses the offset. The corrector still gets
            // the unmodified snapshot, with its own independent protection.
            if (opening != null || end < Overlap) proseLength = -1;
            else if (resumed) proseLength += end - added;
            else
            {
                // A larger sentence snapshot can also show both delimiters
                // at once, followed immediately by a shorter word snapshot.
                int last = sample.Length - 1;
                while (last >= 0 && !ranges.At(last)) last--;
                proseLength = last < 0 ? -1 : sample.Length - last - 1;
            }
            if (proseLength >= Snapshot.SentenceLimit) proseLength = -1;
            stamp = null;
            identity = null;
            if (opening != null || keepEnding || proseLength >= 0) Remember(current, memory);
            return pendingHeader || ranges.ProtectedEnding(sample) ||
                (keepEnding && Edit.Space(current.Text[end - 1]) && Edit.Space(current.Text[end - 2]));
        }
    }
}
