using System;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

namespace Pravka
{
    // The first slots of the Windows spellcheck.h COM interfaces, in vtable order.
    // One instance per worker/apartment. Nothing is added to the Windows dictionary.
    internal sealed class WindowsSpelling : IDisposable
    {
        [ComImport, Guid("8E018A9D-2415-4677-BF08-794EA61F94BB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface ISpellCheckerFactory
        {
            IEnumString GetSupportedLanguages();
            [return: MarshalAs(UnmanagedType.Bool)]
            bool IsSupported([MarshalAs(UnmanagedType.LPWStr)] string language);
            ISpellChecker CreateSpellChecker([MarshalAs(UnmanagedType.LPWStr)] string language);
        }

        [ComImport, Guid("B6FD0B71-E2BC-4653-8D05-F197E412770B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface ISpellChecker
        {
            [return: MarshalAs(UnmanagedType.LPWStr)] string GetLanguageTag();
            IEnumSpellingError Check([MarshalAs(UnmanagedType.LPWStr)] string text);
            IEnumString Suggest([MarshalAs(UnmanagedType.LPWStr)] string word);
        }

        [ComImport, Guid("803E3BD4-2828-4410-8290-418D1D73C762"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IEnumSpellingError
        {
            [PreserveSig] int Next(out ISpellingError error);
        }

        [ComImport, Guid("B7C82D61-FBE8-4B47-9B27-6C0D2E0DE0A3"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface ISpellingError
        {
            uint GetStartIndex();
            uint GetLength();
        }

        private ISpellChecker checker, english;
        public bool Available { get { return checker != null; } }

        public WindowsSpelling()
        {
            ISpellCheckerFactory factory = null;
            try
            {
                var clsid = new Guid("7AB36653-1796-484B-BDFA-E74F1DB7C1DC");
                factory = (ISpellCheckerFactory)Activator.CreateInstance(Type.GetTypeFromCLSID(clsid));
                if (factory.IsSupported("ru-RU"))
                    checker = factory.CreateSpellChecker("ru-RU");
                if (factory.IsSupported("en-US"))
                    english = factory.CreateSpellChecker("en-US");
            }
            catch (COMException) { }
            catch (InvalidCastException) { }
            finally { Release(factory); }
        }

        // Unknown/failed dictionary lookups are never evidence for a conversion.
        private static bool Recognizes(ISpellChecker language, string word)
        {
            if (language == null) return false;
            IEnumSpellingError errors = null;
            ISpellingError error = null;
            try
            {
                errors = language.Check(word);
                return errors != null && errors.Next(out error) == 1;
            }
            catch (COMException) { return false; }
            finally { Release(error); Release(errors); }
        }

        public bool IsRussian(string word) { return Recognizes(checker, word); }
        public bool IsEnglish(string word) { return Recognizes(english, word); }

        // Keep the original case when checking names. Compare candidates without
        // case so the initial capital doesn't count as a second edit.
        public string Suggest(string word)
        {
            if (!Available || word.Length < 5 || word.Length > 32) return word;
            IEnumSpellingError errors = null;
            ISpellingError error = null;
            IEnumString options = null;
            try
            {
                errors = checker.Check(word);
                if (errors == null || errors.Next(out error) != 0 || error == null ||
                    error.GetStartIndex() != 0 || error.GetLength() != word.Length)
                    return word;

                options = checker.Suggest(word);
                string lower = word.ToLowerInvariant();
                string best = null;
                string[] item = new string[1];
                for (int i = 0; options != null && i < 16; i++)
                {
                    if (options.Next(1, item, IntPtr.Zero) != 0) break;
                    if (String.IsNullOrEmpty(item[0])) continue;
                    string candidate = item[0].ToLowerInvariant();
                    if (!IsLowerRussian(candidate) || !OneEdit(lower, candidate)) continue;
                    if (item[0] != candidate && (!Char.IsUpper(word[0]) ||
                        item[0] != Char.ToUpperInvariant(candidate[0]) + candidate.Substring(1))) continue;
                    if (best != null && best != candidate) return word;
                    best = candidate;
                }
                if (best == null) return word;
                return Char.IsUpper(word[0]) ? Char.ToUpperInvariant(best[0]) + best.Substring(1) : best;
            }
            catch (COMException) { return word; }
            finally { Release(options); Release(error); Release(errors); }
        }

        private static bool IsLowerRussian(string word)
        {
            foreach (char c in word)
                if ((c < 'а' || c > 'я') && c != 'ё') return false;
            return true;
        }

        internal static bool OneEdit(string a, string b)
        {
            if (a == b || Math.Abs(a.Length - b.Length) > 1) return false;
            int i = 0, len = Math.Min(a.Length, b.Length);
            while (i < len && a[i] == b[i]) i++;
            if (a.Length != b.Length)
                return a.Length > b.Length ? a.Remove(i, 1) == b : b.Remove(i, 1) == a;
            if (a.Substring(i + 1) == b.Substring(i + 1)) return true;
            return i + 1 < len && a[i] == b[i + 1] && a[i + 1] == b[i] &&
                a.Substring(i + 2) == b.Substring(i + 2);
        }

        private static void Release(object obj)
        {
            if (obj != null) Marshal.ReleaseComObject(obj);
        }

        public void Dispose()
        {
            Release(english);
            english = null;
            Release(checker);
            checker = null;
        }
    }
}
