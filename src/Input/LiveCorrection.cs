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
        private volatile int generation;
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
        }

        public IntPtr Preview
        {
            get { return preview; }
            set
            {
                if (editor != null) editor.KeyPress -= LocalInput;
                preview = value;
                editor = value == IntPtr.Zero ? null : Control.FromHandle(value) as TextBoxBase;
                if (editor != null) editor.KeyPress += LocalInput;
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
            settings = options.Copy();
            if (events != null) events.Update(pause ? null : settings);
            Invalidate();
        }

        private void Invalidate()
        {
            generation++; // Only the UI thread changes the editor or settings.
            Interlocked.Exchange(ref pending, null);
            if (!disposed) bind.Set();
        }

        internal static bool IsDelimiter(char c)
        {
            return " \u00a0.,:;!?".IndexOf(c) >= 0;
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

        // The built-in editor receives its own normal WinForms input events.
        // Ignore letters and paste/undo operations. Process only after WM_CHAR.
        private void LocalInput(object sender, KeyPressEventArgs e)
        {
            if (disposed || paused || !IsDelimiter(e.KeyChar) || editor == null || !editor.Focused) return;
            var target = Target.Current();
            if (target == null || target.Focus != preview || target.Pid != pid) return;
            var request = CreateRequest(target, null, e.KeyChar);
            editor.BeginInvoke(new Action(delegate
            {
                if (!disposed && Current(request)) Enqueue(request);
            }));
        }

        private Request CreateRequest(Target target, Subscription source, char delimiter)
        {
            var options = settings;
            return new Request { Generation = generation, Target = target, Settings = options,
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

        private bool Current(Request req)
        {
            return !disposed && !paused && settings == req.Settings && generation == req.Generation &&
                (req.Source == null || req.Source == active) &&
                unchecked((uint)(Environment.TickCount - req.Created)) < 500 && req.Target.IsCurrent();
        }

        private void NativeChange(IntPtr handle)
        {
            var source = active;
            if (source != null && source.NativeHandle == handle) source.Notify(source.Element);
        }

        private void FocusChanged()
        {
            if (disposed || paused) return;
            try { bind.Set(); }
            catch (ObjectDisposedException) { }
        }

        private void Rebind()
        {
            var old = active;
            active = null;
            if (old != null) old.Dispose();
            if (events == null || paused || disposed || settings.AllowedApps.Length == 0) return;

            var target = Target.Current();
            if (target == null || target.Pid == pid || !target.Allowed(settings, pid, preview)) return;
            bool native = NativeField.Handles(target.Focus);
            if (native && !new NativeField(target.Focus).Editable()) return;
            // WPF initializes its text provider when the focused control is
            // queried. Registering against its parent alone can miss all edits.
            AutomationElement field;
            var pattern = AccessibleField.FocusedText(target, out field);
            if (native && pattern == null) return;
            if (!native)
            {
                // Multiple controls can share the focused HWND. TextChanged
                // carries no text. Validate its sender on the worker before
                // requesting even one character from the focused control.
                field = AutomationElement.FromHandle(target.Focus);
                if (field == null || field.Current.ProcessId != target.Pid) return;
            }
            if (disposed || paused || !target.IsCurrent() || !target.Allowed(settings, pid, preview)) return;
            active = new Subscription(this, target, field, native);
        }

        // One subscription for one approved focus window. No desktop-wide
        // text event listener. Do not retain text, even for suppressing undo.
        private sealed class Subscription : IDisposable
        {
            private readonly LiveCorrection owner;
            private readonly Target target;
            internal readonly AutomationElement Element;
            private readonly AutomationEventHandler handler;
            internal readonly IntPtr NativeHandle;
            internal int UndoPosition = -1;
            internal string UndoField;

            public Subscription(LiveCorrection owner, Target target, AutomationElement field, bool native)
            {
                this.owner = owner;
                this.target = target;
                Element = field;
                if (native) { NativeHandle = target.Focus; return; }
                handler = (sender, args) => Notify(sender as AutomationElement);
                Automation.AddAutomationEventHandler(TextPattern.TextChangedEvent, field, TreeScope.Subtree, handler);
            }

            public void Notify(AutomationElement sender)
            {
                if (sender == null || owner.active != this || owner.paused || owner.disposed) return;
                var req = owner.CreateRequest(target, this, '\0');
                req.Sender = sender;
                owner.Enqueue(req);
            }

            public bool AtBoundary(AutomationElement sender)
            {
                if (NativeHandle != IntPtr.Zero && !new NativeField(NativeHandle).Editable()) return false;
                AutomationElement current;
                var pattern = AccessibleField.FocusedText(target, out current);
                if (pattern == null || !Automation.Compare(sender, current)) return false;
                var ranges = pattern.GetSelection();
                if (ranges == null || ranges.Length != 1) return false;
                return AccessibleField.EndsAtBoundary(ranges[0]);
            }

            public void Dispose()
            {
                if (handler != null) Automation.RemoveAutomationEventHandler(TextPattern.TextChangedEvent, Element, handler);
            }
        }

        private void ProcessRequest(Request req, Corrector corrector)
        {
            if (!Current(req) || !req.Target.Allowed(req.Settings, pid, preview)) return;
            if (req.Source != null && !req.Source.AtBoundary(req.Sender))
            {
                req.Source.UndoPosition = -1;
                return;
            }
            IField field;
            if (NativeField.Handles(req.Target.Focus)) field = new NativeField(req.Target.Focus);
            else if (req.Source != null) field = new AccessibleField(req.Target, req.Sender);
            else return;
            var original = field.Read();
            if (original == null || original.Text.Length == 0) return;
            char last = original.Text[original.Text.Length - 1];
            if (!EndsWord(original.Text) || (req.Source == null && last != req.Delimiter)) return;
            if (req.Source != null && req.Source.UndoPosition == original.Position &&
                req.Source.UndoField == original.Identity) return;
            bool converted;
            string fixedText = corrector.Apply(original.Text, req.Settings, false, original.AtStart, out converted);
            var edit = Edit.Difference(original.Text, fixedText);
            if (edit == null || !Current(req)) return;
            // Give Shift a chance to be released after a punctuation mark.
            if (".,:;!?".IndexOf(last) >= 0 && stop.WaitOne(80)) return;
            for (int attempt = 0; attempt < 2; attempt++)
            {
                uint time = Native.LastInput();
                if (!Current(req) || !original.IsSame(field.Read()) || !Current(req) || !Native.KeysReleased()) return;
                if (Native.LastInput() != time) continue;
                if (!field.Replace(original, edit)) return;
                if (req.Source != null)
                {
                    req.Source.UndoPosition = original.Position;
                    req.Source.UndoField = original.Identity;
                }
                if (!InputLanguageSwitch.ShouldSwitch(req.Settings, converted, req.InitialLayout)) return;
                // A provider can take a moment to reflect the replacement.
                for (int read = 0; read < 4 && Current(req); read++)
                {
                    if (original.Confirms(field.Read(), edit))
                    {
                        if (Current(req)) InputLanguageSwitch.Request(req.Target, req.InitialLayout);
                        return;
                    }
                    if (field is NativeField) return;
                    Thread.Sleep(8);
                }
                return;
            }
        }

        private void Loop()
        {
            using (stop)
            using (bind)
            using (changed)
            using (var dictionary = new WindowsSpelling())
            {
                DictionaryAvailable = dictionary.Available;
                DictionaryChecked = true;
                var corrector = new Corrector(dictionary);
                var handles = new WaitHandle[] { stop, bind, changed };
                while (true)
                {
                    int action = WaitHandle.WaitAny(handles);
                    if (action == 0) break;
                    try
                    {
                        if (action == 1) Rebind();
                        else
                        {
                            // Coalesce duplicate notifications and let the editor
                            // update its caret before checking the last character.
                            if (stop.WaitOne(18)) break;
                            var req = Interlocked.Exchange(ref pending, null);
                            if (req != null) ProcessRequest(req, corrector);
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
            if (editor != null) editor.KeyPress -= LocalInput;
            stop.Set();
        }
    }
}
