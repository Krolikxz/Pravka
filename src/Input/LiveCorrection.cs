using System;
using System.Diagnostics;
using System.Threading;
using System.Windows.Automation;
using System.Windows.Forms;

namespace Pravka
{
    internal sealed class LiveCorrection : IDisposable
    {
        private readonly int pid = Process.GetCurrentProcess().Id;
        private readonly EditorEvents events;
        private readonly ManualResetEvent stop = new ManualResetEvent(false);
        private readonly AutoResetEvent bind = new AutoResetEvent(false);
        private readonly AutoResetEvent changed = new AutoResetEvent(false);
        private volatile int generation, previewRevision;
        private int clearUndo;
        private volatile bool paused, disposed;
        private volatile Settings settings;
        private TextBoxBase editor;
        private IntPtr preview;
        private volatile Subscription active;
        private Request pending;
        public volatile bool DictionaryAvailable, DictionaryChecked;
        public bool Paused { get { return paused; } }

        private sealed class Request
        {
            public Target Target;
            public Settings Settings;
            public int Generation;
            public int Created;
            public IntPtr InitialLayout;
            public Subscription Source;
            public AutomationElement Sender;
            public char Delimiter;
            public PreviewPoint Point;
        }

        // The markup check uses our editor's own text on the UI
        // thread. Retain just the position and revision it was checked at.
        internal sealed class PreviewPoint
        {
            private readonly int position, revision;

            private PreviewPoint(int caret, int version)
            {
                position = caret;
                revision = version;
            }

            internal static PreviewPoint Capture(string text, int expected, int caret, int selected, int version)
            {
                if (caret != expected || selected != 0 || caret < 1 || caret > text.Length ||
                    TextProtection.ProtectedInPreview(text, caret)) return null;
                return new PreviewPoint(caret, version);
            }

            internal bool Matches(Snapshot current, int version)
            {
                return current != null && current.Position == position && revision == version;
            }
        }

        private void PreviewChanged(object sender, EventArgs e) { previewRevision++; }

        private void DetachPreview()
        {
            if (editor == null) return;
            editor.KeyPress -= LocalInput;
            editor.TextChanged -= PreviewChanged;
            editor.LostFocus -= PreviewChanged;
        }

        public IntPtr Preview
        {
            get { return preview; }
            set
            {
                DetachPreview();
                preview = value;
                editor = value == IntPtr.Zero ? null : Control.FromHandle(value) as TextBoxBase;
                if (editor != null)
                {
                    editor.KeyPress += LocalInput;
                    editor.TextChanged += PreviewChanged;
                    editor.LostFocus += PreviewChanged;
                }
                Invalidate();
            }
        }

        public LiveCorrection(Settings initial, bool previewOnly = false, bool startPaused = false)
        {
            paused = startPaused;
            settings = initial.Copy();
            if (!previewOnly)
            {
                events = new EditorEvents(FocusChanged, NativeChange);
                if (!paused) events.Update(settings);
            }
            var worker = new Thread(Loop) { IsBackground = true, Name = "Правка" };
            worker.SetApartmentState(ApartmentState.MTA);
            worker.Start();
            bind.Set();
        }

        public void Update(Settings options, bool pause)
        {
            paused = pause;
            if (!options.LearnFromUndo) Interlocked.Exchange(ref clearUndo, 1);
            settings = options.Copy();
            if (events != null) events.Update(pause ? null : settings);
            Invalidate();
        }

        private void Invalidate()
        {
            generation++; // Focus, editor and settings changes run on the UI thread.
            Interlocked.Exchange(ref pending, null);
            if (!disposed) bind.Set();
        }

        internal static bool IsDelimiter(char c)
        {
            return " \u00a0.,:;!?…".IndexOf(c) >= 0;
        }

        internal static bool EndsWord(string text)
        {
            if (String.IsNullOrEmpty(text)) return false;
            char last = text[text.Length - 1];
            // In an unfinished Latin token the punctuation key may actually
            // mean a Russian letter, for example the comma in Rjhf,km.
            if (text.Length > 1 && ",.;:".IndexOf(last) >= 0)
            {
                char before = text[text.Length - 2];
                if ((before >= 'a' && before <= 'z') || (before >= 'A' && before <= 'Z')) return false;
            }
            return IsDelimiter(last);
        }

        // Only our own preview reports Ctrl+Z. Other programs can indicate an
        // undo solely by restoring the exact original snapshot in a change event.
        private void LocalInput(object sender, KeyPressEventArgs e)
        {
            if (disposed || paused || editor == null || !editor.Focused) return;
            bool undo = e.KeyChar == '\u001a' && settings.LearnFromUndo;
            if (!undo && !IsDelimiter(e.KeyChar)) return;
            var target = Target.Current();
            if (target == null || target.Focus != preview || target.Pid != pid) return;
            var request = CreateRequest(target, null, e.KeyChar);
            int expected = editor.SelectionStart + 1;
            int before = previewRevision;
            editor.BeginInvoke(new Action(delegate
            {
                if (disposed || !Current(request) || editor == null || !editor.Focused) return;
                if (!undo)
                {
                    if (before == previewRevision) return;
                    request.Point = PreviewPoint.Capture(editor.Text, expected, editor.SelectionStart,
                        editor.SelectionLength, previewRevision);
                    if (request.Point == null) return;
                }
                Enqueue(request);
            }));
        }

        private Request CreateRequest(Target target, Subscription source, char delimiter)
        {
            var options = settings;
            return new Request { Generation = source == null ? generation : source.Generation,
                Target = target, Settings = options,
                InitialLayout = options.Layout && options.SwitchToRussian
                    ? InputLanguageSwitch.Active(target.Focus) : IntPtr.Zero,
                Source = source, Delimiter = delimiter, Created = Environment.TickCount };
        }

        private void Enqueue(Request request)
        {
            if (paused || disposed) return;
            Interlocked.Exchange(ref pending, request);
            try { changed.Set(); }
            catch (ObjectDisposedException) { } // An accessibility event was already in flight.
        }

        internal static bool Fresh(int created, int now)
        {
            return unchecked((uint)(now - created)) < 500;
        }

        private bool Current(Request req)
        {
            return !disposed && !paused && settings == req.Settings && generation == req.Generation &&
                (req.Source == null || req.Source == active) &&
                Fresh(req.Created, Environment.TickCount) && req.Target.IsCurrent();
        }

        private void NativeChange(IntPtr handle)
        {
            var source = active;
            if (source != null && source.NativeHandle == handle) source.Notify(source.Element);
        }

        private void FocusChanged()
        {
            if (disposed || paused) return;
            // A focus change and return to the same HWND must still cancel
            // work already running against the previous selection.
            try { Invalidate(); }
            catch (ObjectDisposedException) { }
        }

        private bool Rebind(bool allowDeferral)
        {
            int version = generation;
            var old = active;
            active = null;
            if (old != null) old.Dispose();
            if (events == null || paused || disposed || settings.AllowedApps.Length == 0) return false;

            var target = Target.Current();
            if (target == null || target.Pid == pid || !target.Allowed(settings, pid, preview)) return false;
            bool native = NativeField.Handles(target.Focus);
            if (native && !new NativeField(target.Focus).Editable()) return false;
            // WPF initializes its text provider when the focused control is
            // queried. Registering against its parent alone can miss all edits.
            AutomationElement field;
            var pattern = AccessibleField.FocusedText(target, out field);
            if (native && pattern == null) return false;
            // Removing a subscription from Chromium's temporary startup pane
            // can block UI Automation for seconds. Wait for focus or one retry
            // before subscribing. Never defer a second time on the same event.
            if (allowDeferral && !native && pattern == null &&
                (field == null || !field.Current.HasKeyboardFocus)) return true;
            if (!native)
            {
                // Multiple controls can share the focused HWND. TextChanged
                // carries no text. Validate its sender on the worker before
                // requesting even one character from the focused control.
                field = AutomationElement.FromHandle(target.Focus);
                if (field == null || field.Current.ProcessId != target.Pid) return false;
            }
            if (disposed || paused || !target.IsCurrent() || !target.Allowed(settings, pid, preview)) return false;
            if (version != generation) return false;
            active = new Subscription(this, target, field, native, version);
            return false;
        }

        // One subscription for one approved focus window. No desktop-wide
        // text event listener. Do not retain text, even for suppressing undo.
        private sealed class Subscription : IDisposable
        {
            private readonly LiveCorrection owner;
            private readonly Target target;
            internal readonly AutomationElement Element;
            internal readonly ProtectedInput Protection = new ProtectedInput();
            internal readonly int Generation;
            private readonly AutomationEventHandler handler;
            internal readonly IntPtr NativeHandle;

            public Subscription(LiveCorrection owner, Target target, AutomationElement field, bool native, int version)
            {
                this.owner = owner;
                this.target = target;
                Generation = version;
                Element = field;
                if (native) { NativeHandle = target.Focus; return; }
                // Chromium can send Edit, Text and Pane events for one keystroke.
                // Filter on metadata captured with the event so a later child
                // notification cannot displace the focused editor's request.
                var cache = new CacheRequest();
                cache.Add(AutomationElement.ControlTypeProperty);
                cache.Add(AutomationElement.HasKeyboardFocusProperty);
                handler = (sender, args) =>
                {
                    var element = sender as AutomationElement;
                    if (element == null || owner.active != this) return;
                    try
                    {
                        if (AccessibleField.IsEditorCandidate(element.Cached.ControlType) &&
                            element.Cached.HasKeyboardFocus) Notify(element);
                    }
                    catch (InvalidOperationException) { } // Provider was disconnected.
                };
                using (cache.Activate())
                    Automation.AddAutomationEventHandler(TextPattern.TextChangedEvent, field, TreeScope.Subtree, handler);
            }

            public void Notify(AutomationElement sender)
            {
                if (sender == null || owner.active != this || owner.generation != Generation ||
                    owner.paused || owner.disposed) return;
                var req = owner.CreateRequest(target, this, '\0');
                req.Sender = sender;
                owner.Enqueue(req);
            }

            public void Dispose()
            {
                if (handler != null) Automation.RemoveAutomationEventHandler(TextPattern.TextChangedEvent, Element, handler);
            }
        }

        private static Edit Propose(Snapshot original, Settings options, Corrector corrector, UndoMemory undo,
            bool allowLong, out string fixedText, out bool converted)
        {
            string proposed = corrector.Apply(original.Text, options, false, original.AtStart, out converted, allowLong);
            fixedText = options.LearnFromUndo ? undo.PreserveWord(original.Text, proposed) : proposed;
            if (fixedText != proposed) converted = false;
            return allowLong ? Edit.SentenceDifference(original.Text, fixedText) : Edit.Difference(original.Text, fixedText);
        }

        private void ProcessRequest(Request req, Corrector corrector, UndoMemory undo)
        {
            if (!Current(req) || !req.Target.Allowed(req.Settings, pid, preview)) return;
            bool local = req.Source == null && req.Target.Focus == preview && req.Target.Pid == pid;
            if (req.Source == null && !local) return;
            bool allowLong = req.Settings.Punctuation;
            Func<bool> sentenceAllowed = delegate
            {
                if (!allowLong || !Current(req) || !req.Target.Allowed(req.Settings, pid, preview)) return false;
                if (local || req.Source.NativeHandle == IntPtr.Zero) return true;
                AutomationElement focused;
                return AccessibleField.FocusedText(req.Target, out focused) != null &&
                    Automation.Compare(req.Sender, focused) && Current(req);
            };
            IField field;
            Snapshot original = null;
            Snapshot context = null;
            uint inputTime = 0;
            Func<bool> sameEditor = delegate
            {
                return Current(req) && (!local || (req.Point != null && req.Point.Matches(original, previewRevision)));
            };
            Func<bool> writeAllowed = delegate
            {
                return sameEditor() && Native.KeysReleased() && Native.LastInput() == inputTime;
            };
            if (req.Source == null || req.Source.NativeHandle != IntPtr.Zero)
            {
                if (!NativeField.Handles(req.Target.Focus)) return;
                var native = new NativeField(req.Target.Focus, local, sentenceAllowed, req.Settings.DoubleSpace,
                    writeAllowed, sameEditor);
                if (req.Source == null && req.Delimiter == '\u001a')
                {
                    var restored = native.ReadPreviewUndo();
                    if (Current(req)) undo.Observe(restored, Environment.TickCount);
                    return;
                }
                field = native;
                if (local)
                {
                    original = native.Read();
                    if (req.Point == null || !req.Point.Matches(original, previewRevision)) return;
                }
                else
                {
                    var boundary = new AccessibleField(req.Target, req.Sender);
                    if (!native.Editable() || !boundary.AtBoundary()) return;
                    original = native.Read();
                    if (original != null && original.Position > original.Text.Length &&
                        original.Text.Length < Snapshot.Limit && Current(req))
                        context = ProtectedInput.WithPreviousLine(original, boundary.ReadAtBoundary());
                }
            }
            else
            {
                var accessible = new AccessibleField(req.Target, req.Sender,
                    allowLong ? sentenceAllowed : null, req.Settings.DoubleSpace, writeAllowed);
                field = accessible;
                original = accessible.ReadAtBoundary();
            }
            if (!Current(req)) return;
            if (req.Source == null) undo.ForgetLast();
            else if (undo.Observe(original, Environment.TickCount)) return;
            if (original == null || original.Text.Length == 0) return;
            char last = original.Text[original.Text.Length - 1];
            if (!EndsWord(original.Text) || (local && last != req.Delimiter)) return;
            if (!local && req.Source.Protection.Suppresses(context ?? original, undo)) return;
            bool converted;
            string fixedText;
            var edit = Propose(original, req.Settings, corrector, undo, allowLong, out fixedText, out converted);
            // A word correction at the caret and a distant comma cannot be
            // combined in one long edit. Keep the ordinary short correction.
            if (allowLong && edit == null && original.Text != fixedText && Current(req))
                edit = Propose(original, req.Settings, corrector, undo, false, out fixedText, out converted);
            if (edit == null || !Current(req)) return;
            string pair = req.Settings.LearnFromUndo ? undo.Pair(original.Text, fixedText) : null;
            // Give Shift a chance to be released after a punctuation mark.
            if (".,:;!?…".IndexOf(last) >= 0 && stop.WaitOne(80)) return;
            // Both providers recapture the complete bounded snapshot inside
            // Replace, then call writeAllowed again immediately before writing.
            inputTime = Native.LastInput();
            if (!Current(req) || !req.Target.Allowed(req.Settings, pid, preview) ||
                !writeAllowed() || !field.Replace(original, edit)) return;
            bool switchLanguage = InputLanguageSwitch.ShouldSwitch(req.Settings, converted, req.InitialLayout);
            if (!switchLanguage && req.Source == null && pair == null) return;
            // A provider can take a moment to reflect the replacement.
            for (int read = 0; read < 4 && Current(req); read++)
            {
                var accepted = field.Read();
                if (original.Confirms(accepted, edit) && Current(req))
                {
                    undo.Confirmed(original, accepted, pair, Environment.TickCount);
                    if (switchLanguage) InputLanguageSwitch.Request(req.Target, req.InitialLayout);
                    return;
                }
                if (field is NativeField) return;
                Thread.Sleep(8);
            }
        }

        private void Loop()
        {
            using (stop)
            using (bind)
            using (changed)
            using (var undo = new UndoMemory())
            using (var dictionary = new WindowsSpelling())
            {
                DictionaryAvailable = dictionary.Available;
                DictionaryChecked = true;
                var corrector = new Corrector(dictionary);
                // Inflate the shared index off the UI thread, before the first live edit.
                if (!Morphology.Available) Debug.WriteLine("Morphology dictionary unavailable");
                var handles = new WaitHandle[] { stop, bind, changed };
                int timeout = Timeout.Infinite;
                while (true)
                {
                    int action = WaitHandle.WaitAny(handles, timeout);
                    if (action == 0) break;
                    try
                    {
                        if (action == 1 || action == WaitHandle.WaitTimeout)
                        {
                            // Retry initialization once per focus change. This
                            // does not request text or poll the keyboard.
                            timeout = Timeout.Infinite;
                            if (Interlocked.Exchange(ref clearUndo, 0) != 0) undo.Clear();
                            else undo.ForgetLast();
                            if (Rebind(action == 1)) timeout = 400;
                        }
                        else
                        {
                            // Coalesce duplicate notifications and let the editor
                            // update its caret before checking the last character.
                            if (stop.WaitOne(18)) break;
                            var req = Interlocked.Exchange(ref pending, null);
                            if (req != null) ProcessRequest(req, corrector, undo);
                        }
                    }
                    catch (Exception ex) { Debug.WriteLine(ex.GetType().Name); }
                }
                try { if (active != null) active.Dispose(); }
                catch (Exception ex) { Debug.WriteLine(ex.GetType().Name); }
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (events != null) events.Dispose();
            DetachPreview();
            stop.Set();
        }
    }
}
