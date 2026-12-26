namespace Pravka
{
    // Per focused subscription, owned by the live worker. Carry only the kind
    // of open delimiter and a keyed overlap stamp. Stored state can veto an
    // edit, never authorize one or supply any text for a replacement.
    internal sealed class ProtectedInput
    {
        private const int Overlap = 24;
        private string identity, stamp, opening;
        private bool keepEnding;
        private int position;

        private int AppendedAt(Snapshot current, UndoMemory memory)
        {
            if (stamp == null || current.AtStart || current.Identity != identity) return -1;
            string text = current.Text;
            if (identity == "native")
            {
                int delta = current.Position - position;
                int end = text.Length - delta;
                return delta >= 0 && end >= Overlap &&
                    memory.ContextStamp(text, end - Overlap, Overlap) == stamp ? end : -1;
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
                !view.Text.EndsWith(native.Text, System.StringComparison.Ordinal)) return native;
            return new Snapshot(view.Text, view.AtStart, native.Position, native.Identity);
        }

        internal bool Suppresses(Snapshot current, UndoMemory memory)
        {
            int added = AppendedAt(current, memory);
            string sample = added < 0 || opening == null ? current.Text : opening + current.Text.Substring(added);
            var ranges = new TextProtection(sample);
            int end = current.Text.Length;
            bool sameLine = added >= 0 && current.Text.IndexOf('\n', added) < 0 && current.Text.IndexOf('\r', added) < 0;
            keepEnding = end >= Overlap && (ranges.KeepEnding || (keepEnding && sameLine));
            opening = end >= Overlap ? ranges.Continuation : null;
            stamp = null;
            identity = null;
            if (opening != null || keepEnding)
            {
                identity = current.Identity;
                position = current.Position;
                stamp = memory.ContextStamp(current.Text, end - Overlap, Overlap);
            }
            return ranges.ProtectedEnding(sample) ||
                (keepEnding && Edit.Space(current.Text[end - 1]) && Edit.Space(current.Text[end - 2]));
        }
    }
}
