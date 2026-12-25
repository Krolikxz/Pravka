using System;
using System.Diagnostics;
using System.Threading;

namespace Pravka
{
    [Flags]
    internal enum Boundary { None = 0, Space = 1, Mark = 2 }

    internal sealed class LiveCorrection : IDisposable
    {
        private readonly int pid = Process.GetCurrentProcess().Id;
        private readonly bool previewOnly;
        private readonly AutoResetEvent ready = new AutoResetEvent(false);
        private readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 16 };
        private readonly Thread worker;
        private readonly CancellationTokenSource stop = new CancellationTokenSource();
        private volatile int generation;
        private Request pending;
        private Settings settings;
        private bool paused;
        public IntPtr Preview;
        public volatile bool DictionaryAvailable, DictionaryChecked;
        public bool Paused { get { return paused; } }

        private sealed class Request
        {
            public Target Target;
            public Settings Settings;
            public int Generation;
            public IntPtr Preview;
            public Boundary Key;
            public int Created;
            public IntPtr InitialLayout;
        }

        // Space, period/comma and shifted punctuation keys on the Russian layout.
        // Check the actual suffix as virtual keys differ between keyboard layouts.
        private readonly int[] keys = { 0x20, 0xbf, 0x31, 0x34, 0x36, 0x37 };
        private int held;

        public LiveCorrection(Settings initial, bool previewOnly = false)
        {
            this.previewOnly = previewOnly;
            settings = initial;
            worker = new Thread(Loop) { IsBackground = true, Name = "Правка" };
            worker.SetApartmentState(ApartmentState.MTA);
            worker.Start();
            timer.Tick += Tick;
            ReadBoundary();
            timer.Start();
        }

        public void Update(Settings options, bool pause)
        {
            generation++;
            paused = pause;
            settings = options;
            timer.Stop();
            if (!paused)
            {
                ReadBoundary();
                timer.Start();
            }
        }

        private Boundary ReadBoundary()
        {
            var result = Boundary.None;
            int now = 0;
            for (int i = 0; i < keys.Length; i++)
            {
                short state = Native.GetAsyncKeyState(keys[i]);
                int bit = 1 << i;
                if (state < 0) now |= bit;
                if ((held & bit) == 0 && (state < 0 || (state & 1) != 0))
                {
                    if (i == 0) result |= Boundary.Space;
                    else if (i == 1 || Native.Down(0x10)) result |= Boundary.Mark;
                }
            }
            held = now;
            return result;
        }

        private void Tick(object sender, EventArgs e)
        {
            var key = ReadBoundary();
            if (key == Boundary.None || Native.Down(17) || Native.Down(18) ||
                Native.Down(91) || Native.Down(92)) return;
            Target target = Target.Current();
            if (target == null || (target.Pid == pid && target.Focus != Preview) ||
                (previewOnly && target.Focus != Preview)) return;
            var next = new Request { Generation = ++generation, Target = target, Settings = settings.Copy(),
                InitialLayout = settings.Layout && settings.SwitchToRussian
                    ? InputLanguageSwitch.Active(target.Focus) : IntPtr.Zero,
                Key = key, Preview = Preview, Created = Environment.TickCount };
            Interlocked.Exchange(ref pending, next);
            ready.Set();
        }

        internal static bool Matches(string text, Boundary key)
        {
            if (String.IsNullOrEmpty(text)) return false;
            char last = text[text.Length - 1];
            return ((key & Boundary.Space) != 0 && (last == ' ' || last == '\u00a0')) ||
                ((key & Boundary.Mark) != 0 && ".,:;!?".IndexOf(last) >= 0);
        }

        internal static bool AppendedBoundary(Snapshot before, Snapshot after, Boundary key)
        {
            if (after == null || before.Identity != after.Identity || after.Position != before.Position + 1 ||
                !Matches(after.Text, key)) return false;
            string expected = before.Text.Length == Snapshot.Limit ? before.Text.Substring(1) : before.Text;
            return after.Text.Length == expected.Length + 1 && after.Text.StartsWith(expected, StringComparison.Ordinal);
        }

        private Snapshot ReadWord(Request req, IField field)
        {
            var first = field.Read();
            if (first == null || Matches(first.Text, req.Key)) return first;
            // After a layout change a native control can answer EM_GETLINE
            // before it dispatches the pending WM_CHAR for the delimiter.
            if (!(field is NativeField)) return null;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                Thread.Sleep(10);
                if (!Current(req) || !Native.KeysReleased()) return null;
                var next = field.Read();
                if (first.IsSame(next)) continue;
                return AppendedBoundary(first, next, req.Key) ? next : null;
            }
            return null;
        }

        private bool Current(Request req)
        {
            return !stop.IsCancellationRequested && generation == req.Generation &&
                unchecked((uint)(Environment.TickCount - req.Created)) < 420 && req.Target.IsCurrent();
        }

        private void ProcessRequest(Request req, Corrector corrector)
        {
            // Let the foreground app consume the delimiter. Drop stale requests
            // instead of queuing up edits while someone is typing quickly.
            Thread.Sleep(9);
            for (int i = 0; i < 12 && Native.Down(16); i++) Thread.Sleep(10);
            if (!Current(req) || !Native.KeysReleased() || !req.Target.Allowed(req.Settings, pid, req.Preview)) return;
            IField field;
            if (NativeField.Handles(req.Target.Focus)) field = new NativeField(req.Target.Focus);
            else field = new AccessibleField(req.Target);
            var original = ReadWord(req, field);
            if (original == null) return;
            bool converted;
            string fixedText = corrector.Apply(original.Text, req.Settings, false, original.AtStart, out converted);
            var edit = Edit.Difference(original.Text, fixedText);
            if (edit == null || !Current(req)) return;
            // A key-up can arrive during an accessibility query. Revalidate once.
            for (int attempt = 0; attempt < 2; attempt++)
            {
                uint time = Native.LastInput();
                if (!original.IsSame(field.Read()) || !Current(req) || !Native.KeysReleased()) return;
                if (Native.LastInput() != time) continue;
                if (!field.Replace(original, edit) ||
                    !InputLanguageSwitch.ShouldSwitch(req.Settings, converted, req.InitialLayout)) return;
                // SendInput may finish before a UI Automation provider reflects
                // the new text. Never switch on a rejected or superseded edit.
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
            using (ready)
            using (stop)
            using (var dictionary = new WindowsSpelling())
            {
                DictionaryAvailable = dictionary.Available;
                DictionaryChecked = true;
                var corrector = new Corrector(dictionary);
                var handles = new[] { stop.Token.WaitHandle, ready };
                while (WaitHandle.WaitAny(handles) == 1)
                {
                    var req = Interlocked.Exchange(ref pending, null);
                    if (req == null || stop.IsCancellationRequested) continue;
                    try { ProcessRequest(req, corrector); }
                    catch (Exception ex)
                    {
                        // A provider can disappear, time out or deny access between
                        // calls. No message content, titles or keystrokes in logs.
                        Debug.WriteLine(ex.GetType().Name);
                    }
                }
            }
        }

        public void Dispose()
        {
            timer.Dispose();
            generation++;
            stop.Cancel();
        }
    }
}
