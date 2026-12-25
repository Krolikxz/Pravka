using System;

namespace Pravka
{
    internal static class InputLanguageSwitch
    {
        private const uint WmInputLangChangeRequest = 0x0050;
        private const int English = 0x09, Russian = 0x19;

        private static int Language(IntPtr layout)
        {
            // PRIMARYLANGID of the low word of the HKL, including regional English variants.
            return (int)(layout.ToInt64() & 0x3ff);
        }

        internal static IntPtr Active(IntPtr focus)
        {
            uint pid;
            uint thread = Native.GetWindowThreadProcessId(focus, out pid);
            return thread == 0 ? IntPtr.Zero : Native.GetKeyboardLayout(thread);
        }

        internal static IntPtr[] Installed()
        {
            int count = Native.GetKeyboardLayoutList(0, null);
            if (count <= 0) return new IntPtr[0];
            var layouts = new IntPtr[count];
            int copied = Native.GetKeyboardLayoutList(layouts.Length, layouts);
            if (copied != count) Array.Resize(ref layouts, Math.Max(0, copied));
            return layouts;
        }

        internal static IntPtr RussianLayout(IntPtr[] installed)
        {
            IntPtr fallback = IntPtr.Zero;
            foreach (IntPtr layout in installed)
            {
                if (Language(layout) != Russian) continue;
                if ((layout.ToInt64() & 0xffffffffL) == 0x04190419) return layout;
                if (fallback == IntPtr.Zero) fallback = layout;
            }
            return fallback;
        }

        internal static bool ShouldSwitch(Settings options, bool converted, IntPtr initial)
        {
            return converted && options.Layout && options.SwitchToRussian && Language(initial) == English;
        }

        internal static bool Request(Target target, IntPtr initial)
        {
            if (Language(initial) != English) return false;
            IntPtr russian = RussianLayout(Installed());
            if (russian == IntPtr.Zero || !target.IsCurrent() || Active(target.Focus) != initial) return false;
            // Ask the same focused window for a specific installed layout.
            // No cycling through other languages and no new system layouts.
            return Native.PostMessage(target.Focus, WmInputLangChangeRequest, IntPtr.Zero, russian);
        }
    }
}
