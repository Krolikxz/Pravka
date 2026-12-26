using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace Pravka
{
    internal static class Native
    {
        [StructLayout(LayoutKind.Sequential)]
        internal struct GuiInfo
        {
            public int Size, Flags;
            public IntPtr Active, Focus, Capture, MenuOwner, MoveSize, Caret;
            public int Left, Top, Right, Bottom;
        }

        [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
        internal delegate void WinEventProc(IntPtr hook, uint type, IntPtr window,
            int objectId, int childId, uint thread, uint time);
        [DllImport("user32.dll")] internal static extern IntPtr SetWinEventHook(uint first, uint last,
            IntPtr module, WinEventProc callback, uint process, uint thread, uint flags);
        [DllImport("user32.dll")] internal static extern bool UnhookWinEvent(IntPtr hook);
        [DllImport("user32.dll")] internal static extern uint GetWindowThreadProcessId(IntPtr handle, out uint pid);
        [DllImport("user32.dll")] internal static extern IntPtr GetKeyboardLayout(uint threadId);
        [DllImport("user32.dll")] internal static extern int GetKeyboardLayoutList(int count, [Out] IntPtr[] layouts);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        internal static extern bool PostMessage(IntPtr handle, uint message, IntPtr param, IntPtr data);
        [DllImport("user32.dll")] internal static extern bool GetGUIThreadInfo(uint threadId, ref GuiInfo info);
        [DllImport("user32.dll")] internal static extern bool IsWindowEnabled(IntPtr handle);
        [DllImport("user32.dll")] internal static extern bool IsWindowUnicode(IntPtr handle);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        internal static extern int GetWindowLong(IntPtr handle, int index);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        internal static extern int GetClassName(IntPtr handle, StringBuilder name, int count);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        internal static extern IntPtr SendMessageTimeout(IntPtr handle, uint message, IntPtr param, IntPtr data,
            uint flags, uint timeout, out IntPtr result);
        [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] internal static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, int vk);
        [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(IntPtr hwnd, int id);
        [DllImport("user32.dll")] internal static extern bool DestroyIcon(IntPtr icon);

        [StructLayout(LayoutKind.Sequential)]
        private struct Keyboard
        {
            public ushort Key, Code;
            public uint Flags, Time;
            public UIntPtr Extra;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Mouse
        {
            public int X, Y;
            public uint Data, Flags, Time;
            public UIntPtr Extra;
        }

        [StructLayout(LayoutKind.Explicit)]
        private struct EventData
        {
            [FieldOffset(0)] public Keyboard Keyboard;
            [FieldOffset(0)] public Mouse Mouse;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Input
        {
            public uint Type;
            public EventData Data;
        }

        [DllImport("user32.dll")] private static extern uint SendInput(uint count, Input[] events, int size);
        [DllImport("user32.dll")] private static extern bool GetLastInputInfo(ref InputTime time);
        [StructLayout(LayoutKind.Sequential)]
        private struct InputTime { public uint Size, Time; }

        public static uint LastInput()
        {
            var value = new InputTime { Size = 8 };
            if (!GetLastInputInfo(ref value)) throw new InvalidOperationException();
            return value.Time;
        }

        // Only guard an imminent replacement against modifiers and dragging.
        // Never used to detect typing or choose a word boundary.
        private static bool Down(int key) { return GetAsyncKeyState(key) < 0; }
        public static bool KeysReleased()
        {
            return !Down(0x10) && !Down(0x11) && !Down(0x12) && !Down(0x5b) && !Down(0x5c) &&
                !Down(1) && !Down(2);
        }

        private static Input Key(ushort key, ushort unicode, uint flags)
        {
            var input = new Input { Type = 1 };
            input.Data.Keyboard = new Keyboard { Key = key, Code = unicode, Flags = flags };
            return input;
        }

        // Check the foreground field and input again after building either batch.
        private static bool SendBatch(List<Input> events, IntPtr expectedFocus, uint inputTime)
        {
            var batch = events.ToArray();
            var target = Target.Current();
            if (target == null || target.Focus != expectedFocus || !KeysReleased() || LastInput() != inputTime)
                return false;
            return SendInput((uint)batch.Length, batch, Marshal.SizeOf(typeof(Input))) == batch.Length;
        }

        internal static bool TypeReplacement(Edit edit, IntPtr expectedFocus, uint inputTime)
        {
            if (edit.LongPunctuation) return false;
            const uint Up = 2, Extended = 1, Unicode = 4;
            const ushort Shift = 0x10, Left = 0x25;
            var events = new List<Input>();
            events.Add(Key(Shift, 0, 0));
            for (int i = 0; i < edit.OldText.Length; i++)
            {
                events.Add(Key(Left, 0, Extended));
                events.Add(Key(Left, 0, Extended | Up));
            }
            events.Add(Key(Shift, 0, Up));
            foreach (char c in edit.NewText)
            {
                events.Add(Key(0, c, Unicode));
                events.Add(Key(0, c, Unicode | Up));
            }
            return SendBatch(events, expectedFocus, inputTime);
        }

        private static void Arrow(List<Input> events, ushort key, int count)
        {
            const uint Extended = 1, Up = 2;
            for (int i = 0; i < count; i++)
            {
                events.Add(Key(key, 0, Extended));
                events.Add(Key(key, 0, Extended | Up));
            }
        }

        private static void Punctuation(List<Input> events, char c)
        {
            const uint Unicode = 4, Up = 2;
            events.Add(Key(0, c, Unicode));
            events.Add(Key(0, c, Unicode | Up));
        }

        // A single batch prevents normal keystrokes interleaving with cursor
        // movement. Never select any of the user's words or retype a sentence.
        internal static bool TypePunctuation(Edit edit, IntPtr expectedFocus, uint inputTime)
        {
            if (!edit.LongPunctuation) return false;
            const ushort Shift = 0x10, Left = 0x25, Right = 0x27;
            var events = new List<Input>();
            if (edit.Ending != '\0')
            {
                events.Add(Key(Shift, 0, 0));
                Arrow(events, Left, 2);
                events.Add(Key(Shift, 0, 2));
                Punctuation(events, edit.Ending);
                Punctuation(events, ' ');
            }
            Arrow(events, Left, edit.OldText.Length);
            int position = 0;
            foreach (int gap in edit.CommaOffsets)
            {
                Arrow(events, Right, gap - position);
                Punctuation(events, ',');
                position = gap;
            }
            Arrow(events, Right, edit.OldText.Length - position);
            return SendBatch(events, expectedFocus, inputTime);
        }
    }
}
