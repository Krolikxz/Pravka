using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Automation;
using System.Windows.Automation.Text;

namespace Pravka
{
    // Capture twice so a slow spell checker cannot edit a newer message.
    // The larger window is reserved for a completed sentence in an eligible field.
    internal sealed class Snapshot
    {
        internal const int Limit = 192;
        internal const int SentenceLimit = 1024;
        internal static bool SentenceEnd(char last, char previous, bool doubleSpace)
        {
            if (".!?…".IndexOf(last) >= 0) return true;
            return Edit.Space(last) && (".!?…".IndexOf(previous) >= 0 ||
                (doubleSpace && Edit.Space(previous)));
        }
        public readonly string Text;
        public readonly bool AtStart;
        public readonly int Position;
        public readonly string Identity;

        public Snapshot(string text, bool start, int position, string identity)
        {
            Text = text;
            AtStart = start;
            Position = position;
            Identity = identity;
        }

        public bool IsSame(Snapshot other)
        {
            return other != null && other.Position == Position && other.Identity == Identity &&
                other.AtStart == AtStart && other.Text == Text;
        }

        public bool Confirms(Snapshot after, Edit edit)
        {
            if (after == null || after.Identity != Identity ||
                !Text.EndsWith(edit.OldText, StringComparison.Ordinal)) return false;
            if (Identity == "native" && after.Position != Position + edit.NewText.Length - edit.OldText.Length)
                return false;
            // Providers can wrap the text or return a nonbreaking space after a
            // word. Require the complete changed suffix at the new caret.
            return after.Text.Replace('\u00a0', ' ').EndsWith(
                edit.NewText.Replace('\u00a0', ' '), StringComparison.Ordinal);
        }
    }

    internal sealed class Edit
    {
        public readonly string OldText, NewText;
        // Offsets are relative to OldText. No word is ever retyped by the
        // accessibility provider when applying a long punctuation edit.
        internal readonly int[] CommaOffsets;
        internal readonly char Ending;
        internal bool LongPunctuation { get { return CommaOffsets != null; } }
        private Edit(string oldText, string newText, int[] commas = null, char ending = '\0')
        {
            OldText = oldText;
            NewText = newText;
            CommaOffsets = commas;
            Ending = ending;
        }

        public static Edit Difference(string before, string after)
        {
            if (before == after) return null;
            int i = 0;
            while (i < before.Length && i < after.Length && before[i] == after[i]) i++;
            string oldPart = before.Substring(i), newPart = after.Substring(i);
            // Never select across grapheme clusters, emoji, markup or line ends.
            if (!Simple(oldPart, true) || !Simple(newPart, false)) return null;
            return new Edit(oldPart, newPart);
        }

        private static bool Russian(char c) { return (c >= 'А' && c <= 'я') || c == 'ё' || c == 'Ё'; }
        internal static bool Space(char c) { return c == ' ' || c == '\u00a0'; }

        // Never extend a spelling or layout edit. The only long replacement
        // permitted inserts commas between intact Russian words,
        // optionally completing the same two-space ending as Corrector.Finish.
        internal static Edit SentenceDifference(string before, string after)
        {
            var ordinary = Difference(before, after);
            if (ordinary != null || before == after || before.Length > Snapshot.SentenceLimit) return ordinary;
            int first = 0;
            while (first < before.Length && first < after.Length && before[first] == after[first]) first++;
            if (first == 0 || first >= before.Length || first >= after.Length || after[first] != ',' ||
                after.Length - first > Snapshot.SentenceLimit) return null;

            int end = before.Length;
            while (end > first && Space(before[end - 1])) end--;
            bool doubleSpace = before.Length - end == 2 && end > first && Russian(before[end - 1]);
            if (!doubleSpace && (end == first || ".!?…".IndexOf(before[end - 1]) < 0)) return null;
            while (end > first && ".!?…".IndexOf(before[end - 1]) >= 0) end--;
            int next = first;
            var commas = new List<int>();
            for (int i = first; i < end; i++)
            {
                char c = before[i];
                if (!Russian(c) && c != ',' && !Space(c)) return null;
                if (next < after.Length && after[next] == ',' && Space(c) && Russian(before[i - 1]) &&
                    i + 1 < end && Russian(before[i + 1]))
                {
                    commas.Add(i - first);
                    next++;
                }
                if (next >= after.Length || after[next++] != c) return null;
            }
            string tail = after.Substring(next);
            char ending = '\0';
            if (tail != before.Substring(end))
            {
                if (!doubleSpace || (tail != ". " && tail != "? ")) return null;
                ending = tail[0];
            }
            if (commas.Count == 0 || commas[0] != 0) return null;
            return new Edit(before.Substring(first), after.Substring(first), commas.ToArray(), ending);
        }

        private static bool Simple(string part, bool source)
        {
            if (part.Length == 0 || part.Length > 56) return false;
            foreach (char c in part)
            {
                if ((c >= 'А' && c <= 'я') || "ёЁ \u00a0,.?!…:;-".IndexOf(c) >= 0) continue;
                if (source && ((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') ||
                    "`~[]{}'\"<>".IndexOf(c) >= 0)) continue;
                return false;
            }
            return true;
        }
    }

    internal sealed class Target
    {
        public IntPtr Window, Focus;
        public uint Pid;
        public bool IsCurrent()
        {
            Target other = Current();
            return other != null && other.Window == Window && other.Focus == Focus && other.Pid == Pid;
        }

        public static Target Current()
        {
            var window = Native.GetForegroundWindow();
            uint pid;
            if (window == IntPtr.Zero || Native.GetWindowThreadProcessId(window, out pid) == 0) return null;
            var info = new Native.GuiInfo();
            info.Size = Marshal.SizeOf(info);
            if (!Native.GetGUIThreadInfo(0, ref info) || info.Active != window || info.Focus == IntPtr.Zero ||
                info.MenuOwner != IntPtr.Zero || info.MoveSize != IntPtr.Zero) return null;
            uint childPid;
            if (Native.GetWindowThreadProcessId(info.Focus, out childPid) == 0 || childPid != pid) return null;
            return new Target { Window = window, Focus = info.Focus, Pid = pid };
        }

        public bool Allowed(Settings settings, int ownPid, IntPtr preview)
        {
            if (Pid == ownPid) return Focus == preview;
            return AppAllowed(settings, Pid);
        }

        public static bool AppAllowed(Settings settings, uint pid)
        {
            if (String.IsNullOrEmpty(settings.AllowedApps)) return false;
            using (var process = Process.GetProcessById((int)pid))
            {
                if (Restricted(process.ProcessName) || settings.Excluded(process.ProcessName)) return false;
                return settings.Permits(process.MainModule.FileName);
            }
        }

        internal static bool Restricted(string name)
        {
            switch (name.ToLowerInvariant())
            {
                case "credentialuibroker": case "logonui": case "keepass": case "keepassxc":
                case "1password": case "bitwarden": case "lastpass": case "dashlane":
                case "conhost": case "windowsterminal": case "powershell": case "pwsh":
                case "cmd": case "code": case "cursor": case "devenv": case "rider64":
                case "mstsc": case "putty": case "searchhost": case "startmenuexperiencehost":
                    return true;
            }
            return false;
        }
    }

    internal interface IField
    {
        Snapshot Read();
        bool Replace(Snapshot snapshot, Edit edit);
    }

    internal sealed class NativeField : IField
    {
        private const uint GetSel = 0xb0, SetSel = 0xb1, GetLine = 0xc4, LineFromChar = 0xc9,
            LineIndex = 0xbb, LineLength = 0xc1, ReplaceSel = 0xc2, PasswordChar = 0xd2, GetLimit = 0xd5, GetLength = 0xe;
        private const int EsPassword = 0x20, EsReadOnly = 0x800, EsNumber = 0x2000;
        private const int MaxLine = 2048;
        private readonly IntPtr handle;
        private readonly bool preview;
        private readonly Func<bool> sentenceAllowed, writeAllowed, canDeselect;
        private readonly bool doubleSpace;
        private static readonly int OwnPid = Process.GetCurrentProcess().Id;

        public NativeField(IntPtr hwnd, bool preview = false, Func<bool> sentenceAllowed = null, bool doubleSpace = true,
            Func<bool> writeAllowed = null, Func<bool> canDeselect = null)
        {
            handle = hwnd;
            this.preview = preview;
            this.sentenceAllowed = sentenceAllowed;
            this.doubleSpace = doubleSpace;
            this.writeAllowed = writeAllowed;
            this.canDeselect = canDeselect;
        }

        private bool CanExtend() { return sentenceAllowed != null ? sentenceAllowed() : preview; }
        private bool CanWrite() { return writeAllowed == null || writeAllowed(); }

        public static bool Handles(IntPtr hwnd)
        {
            var buffer = new StringBuilder(160);
            if (Native.GetClassName(hwnd, buffer, buffer.Capacity) == 0) return false;
            string cls = buffer.ToString().ToUpperInvariant();
            return cls == "EDIT" || cls.StartsWith("RICHEDIT") ||
                cls.StartsWith("WINDOWSFORMS10.EDIT.") || cls.StartsWith("WINDOWSFORMS10.RICHEDIT");
        }

        private long Message(uint message, int wParam, IntPtr lParam)
        {
            IntPtr result;
            if (Native.SendMessageTimeout(handle, message, new IntPtr(wParam), lParam, 0x23, 100, out result)
                == IntPtr.Zero) throw new TimeoutException();
            return result.ToInt64();
        }

        private bool Selection(out int start, out int end)
        {
            IntPtr memory = Marshal.AllocHGlobal(8);
            try
            {
                Marshal.WriteInt64(memory, -1);
                IntPtr ignored;
                bool ok = Native.SendMessageTimeout(handle, GetSel, memory, IntPtr.Add(memory, 4),
                    0x23, 100, out ignored) != IntPtr.Zero;
                start = Marshal.ReadInt32(memory);
                end = Marshal.ReadInt32(memory, 4);
                return ok && start >= 0 && end >= start;
            }
            finally { Marshal.FreeHGlobal(memory); }
        }

        internal bool Editable()
        {
            uint owner;
            if (preview && (Native.GetWindowThreadProcessId(handle, out owner) == 0 || owner != OwnPid)) return false;
            return Native.IsWindowUnicode(handle) && Native.IsWindowEnabled(handle) &&
                (Native.GetWindowLong(handle, -16) & (EsPassword | EsReadOnly | EsNumber)) == 0 &&
                Message(PasswordChar, 0, IntPtr.Zero) == 0;
        }

        public Snapshot Read() { return Read(false); }

        // A native Undo can select the restored suffix in our own preview.
        // This read is for comparison only and never feeds a new edit.
        internal Snapshot ReadPreviewUndo() { return Read(true); }

        private Snapshot Read(bool previewUndo)
        {
            if (!Editable()) return null;
            int start, end;
            if (!Selection(out start, out end) || end == 0) return null;
            if (start != end)
            {
                if (!previewUndo || end - start > 56) return null;
                start = end;
            }
            // A delimiter can be the last character before a soft wrap.
            int line = (int)Message(LineFromChar, preview || sentenceAllowed != null ? start - 1 : start, IntPtr.Zero);
            int first = (int)Message(LineIndex, line, IntPtr.Zero);
            int column = start - first;
            if (line < 0 || first < 0 || column <= 0 || column > MaxLine) return null;
            IntPtr data = Marshal.AllocHGlobal((MaxLine + 1) * 2);
            try
            {
                Marshal.WriteInt16(data, MaxLine);
                int count = (int)Message(GetLine, line, data);
                if (count < column || count > MaxLine) return null;
                char last = (char)Marshal.ReadInt16(data, (column - 1) * 2);
                char prior = column > 1 ? (char)Marshal.ReadInt16(data, (column - 2) * 2) : '\0';
                bool wrappedSpace = column == 1 && Edit.Space(last);
                bool extend = (wrappedSpace || Snapshot.SentenceEnd(last, prior, doubleSpace)) && CanExtend();
                int limit = extend && !wrappedSpace ? Snapshot.SentenceLimit : Snapshot.Limit;
                int length = Math.Min(column, limit);
                string text = Marshal.PtrToStringUni(IntPtr.Add(data, 2 * (column - length)), length);
                // Adjacent display lines share the same logical line only
                // when no CR/LF separates their character offsets.
                bool beginning = length == column;
                while (beginning && first > 0 && line > 0)
                {
                    int previous = (int)Message(LineIndex, line - 1, IntPtr.Zero);
                    if (previous < 0 || previous >= first) return null;
                    int previousLength = (int)Message(LineLength, previous, IntPtr.Zero);
                    if (previousLength < 0 || previousLength > first - previous) return null;
                    if (previousLength < first - previous) break;
                    if (!extend || text.Length == limit) { beginning = false; break; }
                    if (previousLength > MaxLine) return null;
                    Marshal.WriteInt16(data, MaxLine);
                    if (Message(GetLine, --line, data) != previousLength) return null;
                    // A lone space on this line can end a word or a sentence.
                    // Check the adjacent character before increasing the limit.
                    if (wrappedSpace && text.Length == 1 &&
                        Snapshot.SentenceEnd(last, (char)Marshal.ReadInt16(data, (previousLength - 1) * 2), doubleSpace))
                        limit = Snapshot.SentenceLimit;
                    int take = Math.Min(previousLength, limit - text.Length);
                    text = Marshal.PtrToStringUni(IntPtr.Add(data, 2 * (previousLength - take)), take) + text;
                    beginning = take == previousLength;
                    first = previous;
                }
                return new Snapshot(text, beginning, start, "native");
            }
            finally { Marshal.FreeHGlobal(data); }
        }

        public bool Replace(Snapshot snapshot, Edit edit)
        {
            uint inputTime = edit.LongPunctuation && !preview ? Native.LastInput() : 0;
            if ((edit.LongPunctuation && !CanExtend()) || !snapshot.IsSame(Read()) ||
                !snapshot.Text.EndsWith(edit.OldText, StringComparison.Ordinal)) return false;
            int caret = snapshot.Position, from = caret - edit.OldText.Length;
            if (from < 0) return false;
            int growth = edit.NewText.Length - edit.OldText.Length;
            if (growth > 0)
            {
                long limit = Message(GetLimit, 0, IntPtr.Zero);
                if (limit > 0 && Message(GetLength, 0, IntPtr.Zero) + growth > limit) return false;
            }
            int start, end;
            if (!Selection(out start, out end) || start != caret || end != caret) return false;
            if (edit.LongPunctuation && !preview)
            {
                var name = new StringBuilder(160);
                if (Native.GetClassName(handle, name, name.Capacity) == 0) return false;
                if (!CanExtend() || !Editable() || !Native.KeysReleased() || Native.LastInput() != inputTime ||
                    !Selection(out start, out end) || start != caret || end != caret) return false;
                // Replacing an entire RichEdit selection would lose formatting.
                if (name.ToString().IndexOf("RICHEDIT", StringComparison.OrdinalIgnoreCase) >= 0)
                    return CanWrite() && Native.TypePunctuation(edit, handle, inputTime);
            }
            IntPtr replacement = Marshal.StringToHGlobalUni(edit.NewText);
            try
            {
                if (!CanWrite()) return false;
                Message(SetSel, from, new IntPtr(caret));
                if (!Selection(out start, out end) || start != from || end != caret) return false;
                if (!CanWrite())
                {
                    // A key release or mouse move can cancel the edit after
                    // EM_SETSEL. Don't leave our suffix selected for the next
                    // keystroke. Never move a different selection or change focus.
                    if (from != caret && canDeselect != null && canDeselect() && Editable() &&
                        Selection(out start, out end) && start == from && end == caret && canDeselect())
                        Message(SetSel, caret, new IntPtr(caret));
                    return false;
                }
                Message(ReplaceSel, 1, replacement); // TRUE enables the field's native undo.
                return true;
            }
            finally { Marshal.FreeHGlobal(replacement); }
        }
    }

    // Use the accessibility provider for modern editors. No clipboard access,
    // document-wide reads or blind removal of characters in unsupported controls.
    internal sealed class AccessibleField : IField
    {
        private readonly Target target;
        private readonly AutomationElement source;
        private readonly Func<bool> sentenceAllowed, writeAllowed;
        private readonly bool doubleSpace;
        private TextPatternRange caret, originalCaret;
        public AccessibleField(Target target, AutomationElement source, Func<bool> sentenceAllowed = null,
            bool doubleSpace = true, Func<bool> writeAllowed = null)
        {
            this.target = target;
            this.source = source;
            this.sentenceAllowed = sentenceAllowed;
            this.doubleSpace = doubleSpace;
            this.writeAllowed = writeAllowed;
        }

        internal static bool IsEditorCandidate(ControlType type)
        {
            return type == ControlType.Edit || type == ControlType.Document || type == ControlType.Group;
        }

        internal static bool IsRichEditor(string framework, bool focusable, object readOnly)
        {
            return framework == "Chrome" && focusable && Object.Equals(readOnly, false);
        }

        private const TextPatternRangeEndpoint Start = TextPatternRangeEndpoint.Start;
        private const TextPatternRangeEndpoint End = TextPatternRangeEndpoint.End;

        private bool EndsAtBoundary(TextPatternRange document, out bool complete)
        {
            complete = false;
            var tail = caret.Clone();
            if (tail.MoveEndpointByUnit(Start, TextUnit.Character, -1) != -1 ||
                tail.CompareEndpoints(Start, document, Start) < 0) return false;
            string value = tail.GetText(2);
            if (value == null || value.Length != 1 || !LiveCorrection.IsDelimiter(value[0])) return false;
            char previous = '\0';
            if (sentenceAllowed != null && Edit.Space(value[0]) &&
                tail.MoveEndpointByUnit(Start, TextUnit.Character, -1) == -1 &&
                tail.CompareEndpoints(Start, document, Start) >= 0)
            {
                var pair = tail.GetText(3);
                if (pair != null && pair.Length == 2 && pair[1] == value[0]) previous = pair[0];
            }
            complete = Snapshot.SentenceEnd(value[0], previous, doubleSpace);
            return true;
        }

        internal static TextPattern FocusedText(Target target, out AutomationElement element)
        {
            element = AutomationElement.FocusedElement;
            if (element == null || element.Current.ProcessId != target.Pid ||
                !element.Current.HasKeyboardFocus || !element.Current.IsEnabled ||
                !Object.Equals(element.GetCurrentPropertyValue(AutomationElement.IsPasswordProperty, true), false))
                return null;
            var type = element.Current.ControlType;
            if (!IsEditorCandidate(type)) return null;
            object value;
            bool editable = false;
            if (element.TryGetCurrentPattern(ValuePattern.Pattern, out value))
            {
                if (((ValuePattern)value).Current.IsReadOnly) return null;
                editable = true;
            }
            if (!element.TryGetCurrentPattern(TextPattern.Pattern, out value)) return null;
            var pattern = (TextPattern)value;
            // A bare contenteditable (without role="textbox") is exposed as
            // Group in Chromium. Require explicit evidence of editability.
            if (type == ControlType.Group)
            {
                if (!IsRichEditor(element.Current.FrameworkId, element.Current.IsKeyboardFocusable,
                    pattern.DocumentRange.GetAttributeValue(TextPattern.IsReadOnlyAttribute))) return null;
            }
            else if (!editable && !Object.Equals(pattern.DocumentRange.GetAttributeValue(TextPattern.IsReadOnlyAttribute), false))
                return null;
            return pattern;
        }

        private TextPatternRange FocusedDocument()
        {
            AutomationElement element;
            var pattern = FocusedText(target, out element);
            if (pattern == null || !Automation.Compare(source, element)) return null;
            var ranges = pattern.GetSelection();
            if (ranges == null || ranges.Length != 1) return null;
            caret = ranges[0];
            if (caret.CompareEndpoints(Start, caret, End) != 0 ||
                Object.Equals(caret.GetAttributeValue(TextPattern.IsReadOnlyAttribute), true)) return null;
            var document = pattern.DocumentRange;
            if (caret.CompareEndpoints(Start, document, Start) <= 0) return null;
            if (caret.CompareEndpoints(End, document, End) > 0)
            {
                // Chromium can describe the same insertion point as the end of
                // a text node or the end of the editor. Accept it only when a
                // step back from both lands on exactly the same character.
                var previous = caret.Clone();
                var last = document.Clone();
                last.MoveEndpointByRange(Start, document, End);
                if (previous.MoveEndpointByUnit(Start, TextUnit.Character, -1) != -1 ||
                    last.MoveEndpointByUnit(Start, TextUnit.Character, -1) != -1 ||
                    last.CompareEndpoints(Start, document, Start) < 0 ||
                    previous.CompareEndpoints(Start, last, Start) != 0) return null;
                caret = document.Clone();
                caret.MoveEndpointByRange(Start, document, End);
            }
            return document;
        }

        public bool AtBoundary()
        {
            var document = FocusedDocument();
            bool complete;
            return document != null && EndsAtBoundary(document, out complete);
        }

        public Snapshot ReadAtBoundary()
        {
            originalCaret = null;
            return Read(true);
        }
        public Snapshot Read() { return Read(false); }

        private Snapshot Read(bool requireBoundary)
        {
            var document = FocusedDocument();
            if (document == null) return null;
            bool complete;
            if (!EndsAtBoundary(document, out complete) && requireBoundary) return null;
            int limit = complete && sentenceAllowed != null && sentenceAllowed()
                ? Snapshot.SentenceLimit : Snapshot.Limit;
            var range = caret.Clone();
            if (range.MoveEndpointByUnit(Start, TextUnit.Character, -limit) >= 0) return null;
            // Some Chromium providers move past the beginning of a contenteditable
            // into other controls. Clamp the range before requesting any text.
            int offset = range.CompareEndpoints(Start, document, Start);
            if (offset < 0) range.MoveEndpointByRange(Start, document, Start);
            if (range.CompareEndpoints(Start, document, Start) < 0 ||
                range.CompareEndpoints(End, document, End) > 0) return null;
            string text = range.GetText(limit + 1);
            if (String.IsNullOrEmpty(text) || text.Length > limit) return null;
            int[] id = source.GetRuntimeId();
            if (id == null || id.Length == 0) return null;
            if (requireBoundary) originalCaret = caret.Clone();
            return new Snapshot(text, offset <= 0, text.Length, String.Join(".", id));
        }

        public bool Replace(Snapshot snapshot, Edit change)
        {
            uint time = Native.LastInput();
            if (originalCaret == null || (change.LongPunctuation && (sentenceAllowed == null || !sentenceAllowed())) ||
                !snapshot.IsSame(Read()) || !snapshot.Text.EndsWith(change.OldText, StringComparison.Ordinal)) return false;
            var document = FocusedDocument();
            if (document == null) return false;
            // Two positions in the same editor may have identical visible
            // suffixes, e.g. a word inside a code block and one in prose.
            if (caret.CompareEndpoints(Start, originalCaret, Start) != 0) return false;
            var suffix = caret.Clone();
            if (suffix.MoveEndpointByUnit(TextPatternRangeEndpoint.Start, TextUnit.Character,
                    -change.OldText.Length) != -change.OldText.Length ||
                suffix.CompareEndpoints(Start, document, Start) < 0 ||
                suffix.GetText(change.OldText.Length + 1) != change.OldText) return false;
            // Selection can also change programmatically without a change of
            // focus or a new timestamp from GetLastInputInfo.
            if ((change.LongPunctuation && !sentenceAllowed()) || FocusedDocument() == null ||
                caret.CompareEndpoints(Start, originalCaret, Start) != 0 || !target.IsCurrent() ||
                !Native.KeysReleased() || Native.LastInput() != time ||
                (writeAllowed != null && !writeAllowed())) return false;
            // Submit selection and Unicode text as one input batch. Never send
            // Enter, delete, Ctrl+A, or a clipboard command to another application.
            return change.LongPunctuation ? Native.TypePunctuation(change, target.Focus, time) :
                Native.TypeReplacement(change, target.Focus, time);
        }
    }
}
