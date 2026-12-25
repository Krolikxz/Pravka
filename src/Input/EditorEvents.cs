using System;
using System.Diagnostics;

namespace Pravka
{
    // Windows accessibility notifications. All registrations and removals run
    // on the tray thread, which has a message loop. No keyboard events.
    internal sealed class EditorEvents : IDisposable
    {
        private const uint Foreground = 3, Focus = 0x8005, ValueChanged = 0x800e;
        private const uint OutOfContext = 0;
        private readonly Native.WinEventProc callback;
        private readonly Action focus;
        private readonly Action<IntPtr> edited;
        private readonly int ownPid = Process.GetCurrentProcess().Id;
        private Settings options;
        private IntPtr foreground, focused, changed;

        internal EditorEvents(Action focus, Action<IntPtr> edited)
        {
            this.focus = focus;
            this.edited = edited;
            callback = OnEvent;
        }

        public void Update(Settings settings)
        {
            Dispose();
            if (settings == null || String.IsNullOrEmpty(settings.AllowedApps)) return;
            options = settings;
            // Only a switch of the foreground window is observed system-wide.
            foreground = Native.SetWinEventHook(Foreground, Foreground, IntPtr.Zero, callback, 0, 0, OutOfContext);
            if (foreground != IntPtr.Zero) SelectWindow();
        }

        private void SelectWindow()
        {
            Remove(ref changed);
            Remove(ref focused);
            try
            {
                uint pid;
                var window = Native.GetForegroundWindow();
                uint thread = Native.GetWindowThreadProcessId(window, out pid);
                if (thread == 0 || pid == 0 || pid == ownPid || !Target.AppAllowed(options, pid)) return;
                focused = Native.SetWinEventHook(Focus, Focus, IntPtr.Zero, callback, pid, 0, OutOfContext);
                // Classic EDIT controls raise a value notification instead of
                // UIA TextChanged. This callback only receives a window handle.
                changed = Native.SetWinEventHook(ValueChanged, ValueChanged, IntPtr.Zero, callback, pid, thread, OutOfContext);
            }
            catch (Exception ex) { Debug.WriteLine(ex.GetType().Name); }
            finally { focus(); }
        }

        private void OnEvent(IntPtr hook, uint type, IntPtr window, int objectId, int childId, uint thread, uint time)
        {
            if (hook == IntPtr.Zero || options == null) return;
            if (hook == foreground && type == Foreground) SelectWindow();
            else if (hook == focused && type == Focus) focus();
            else if (hook == changed && type == ValueChanged && window != IntPtr.Zero) edited(window);
        }

        private static void Remove(ref IntPtr hook)
        {
            if (hook != IntPtr.Zero) Native.UnhookWinEvent(hook);
            hook = IntPtr.Zero;
        }

        public void Dispose()
        {
            options = null;
            Remove(ref changed);
            Remove(ref focused);
            Remove(ref foreground);
        }
    }
}
