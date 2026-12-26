using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Pravka
{
    internal sealed class Settings
    {
        public bool Spelling = true, Layout = true, Capitals = true, Punctuation = true, DoubleSpace = true, Windows = true;
        public bool SwitchToRussian = true;
        public bool Syntax = true;
        public bool LearnFromUndo = true;
        public bool AutoUpdates = true;
        public PersonalReplacements Replacements = PersonalReplacements.Empty;
        private string exceptions = "";
        private HashSet<string> protectedWords;
        public string Exceptions
        {
            get { return exceptions; }
            set
            {
                exceptions = value ?? "";
                // Settings.Copy shares this index until a new list is assigned.
                protectedWords = exceptions.Length == 0 ? null : new HashSet<string>(
                    exceptions.Split(new[] { ',', ';', '\r', '\n', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries),
                    StringComparer.OrdinalIgnoreCase);
            }
        }
        public string ExcludedApps = "";
        // Full paths only. A vertical bar is not legal in a Windows file name.
        public string AllowedApps = "";
        public string Scope
        {
            get { return AllowedApps.Length == 0 ? "Только в окне «Правки»" : "В окне и выбранных программах"; }
        }

        internal bool Permits(string path)
        {
            if (String.IsNullOrEmpty(path) || !Path.IsPathRooted(path) || Path.GetPathRoot(path).Length < 3 ||
                !path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return false;
            string name = Path.GetFileNameWithoutExtension(path);
            return !Excluded(name) && !Target.Restricted(name) &&
                AllowedApps.Split('|').Contains(path, StringComparer.OrdinalIgnoreCase);
        }

        public Settings Copy() { return (Settings)MemberwiseClone(); }

        public bool Excluded(string processName)
        {
            if (String.IsNullOrEmpty(ExcludedApps)) return false;
            foreach (string token in ExcludedApps.Split(',', ';', '\r', '\n'))
            {
                string app = token.Trim();
                if (String.Equals(app, processName, StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(app, processName + ".exe", StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        public bool ProtectedWord(string word)
        {
            return protectedWords != null && protectedWords.Contains(word);
        }
    }

    internal static class Preferences
    {
        private static readonly string Folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Pravka");
        private static readonly string FileName = Path.Combine(Folder, "settings.ini");
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        public static Settings Load() { return Load(FileName); }

        internal static Settings Load(string file)
        {
            var settings = new Settings();
            try
            {
                if (!File.Exists(file)) return settings;
                foreach (string line in File.ReadAllLines(file, Encoding.UTF8))
                {
                    int i = line.IndexOf('=');
                    if (i < 0) continue;
                    string value = line.Substring(i + 1);
                    switch (line.Substring(0, i))
                    {
                        case "spelling": settings.Spelling = value != "False"; break;
                        case "syntax": settings.Syntax = value != "False"; break;
                        case "windows": settings.Windows = value != "False"; break;
                        case "layout": settings.Layout = value != "False"; break;
                        case "switchToRussian": settings.SwitchToRussian = value != "False"; break;
                        case "learnFromUndo": settings.LearnFromUndo = value != "False"; break;
                        case "autoUpdates": settings.AutoUpdates = value != "False"; break;
                        case "capitals": settings.Capitals = value != "False"; break;
                        case "punctuation": settings.Punctuation = value != "False"; break;
                        case "doubleSpace": settings.DoubleSpace = value != "False"; break;
                        case "words": settings.Exceptions = value; break;
                        case "replacements":
                            PersonalReplacements replacements;
                            string error;
                            if (PersonalReplacements.TryParse(value.Replace('|', '\n'), out replacements, out error))
                                settings.Replacements = replacements;
                            break;
                        case "apps": settings.ExcludedApps = value; break;
                        case "allowedPaths": settings.AllowedApps = value; break;
                    }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return settings;
        }

        public static void Save(Settings s)
        {
            Directory.CreateDirectory(Folder);
            Save(s, FileName);
        }

        internal static void Save(Settings s, string file)
        {
            File.WriteAllLines(file, new[] {
                "spelling=" + s.Spelling, "windows=" + s.Windows, "layout=" + s.Layout, "capitals=" + s.Capitals,
                "switchToRussian=" + s.SwitchToRussian, "punctuation=" + s.Punctuation, "doubleSpace=" + s.DoubleSpace,
                "autoUpdates=" + s.AutoUpdates, "learnFromUndo=" + s.LearnFromUndo, "syntax=" + s.Syntax,
                "words=" + s.Exceptions, "apps=" + s.ExcludedApps,
                "replacements=" + s.Replacements.Text.Replace(Environment.NewLine, "|"),
                "allowedPaths=" + s.AllowedApps
            }, Encoding.UTF8);
        }

        public static bool AutoStart
        {
            get
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKey))
                    return key != null && key.GetValue("Pravka") != null;
            }
            set
            {
                using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (value) key.SetValue("Pravka", "\"" + Application.ExecutablePath + "\" --quiet");
                    else key.DeleteValue("Pravka", false);
                }
            }
        }
    }
}
