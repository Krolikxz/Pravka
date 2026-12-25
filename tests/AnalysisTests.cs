using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Pravka
{
    internal static partial class Tests
    {
        private static IEnumerable<Control> Descendants(Control parent)
        {
            foreach (Control child in parent.Controls)
            {
                yield return child;
                foreach (var nested in Descendants(child)) yield return nested;
            }
        }

        // Exercise the real asynchronous action and its modal dialog in
        // a temporary editor, without tray integration or stored settings.
        private static int AnalysisDialog()
        {
            using (var logo = Icon.ExtractAssociatedIcon(Application.ExecutablePath))
            using (var window = new MainWindow(new Settings { SwitchToRussian = false }, logo, false, true,
                delegate { }, delegate { }))
            using (var timer = new Timer { Interval = 180 })
            {
                const string example = "Мы стали сильнее. Деталь из стали.";
                const string phrase = "Новая программа работают.";
                const string complex = "Книга которую ты дал лежит на столе.";
                string longInput = LongSentence.Replace(",", "") + ".";
                var editor = window.Editor;
                var action = Descendants(window).OfType<Button>().Single(b => b.Text == "Взять пример");
                var syntax = Descendants(window).OfType<Button>().Single(b => b.Text == "Разбор фразы");
                var check = Descendants(window).OfType<Button>().Single(b => b.Text == "Исправить");
                int step = 0, ticks = 0;
                window.Shown += delegate { editor.Text = example; editor.Focus(); timer.Start(); };
                timer.Tick += delegate
                {
                    var dialog = Application.OpenForms.OfType<WordAnalysis>().FirstOrDefault();
                    var sentence = Application.OpenForms.OfType<SentenceAnalysis>().FirstOrDefault();
                    if (++ticks > 65)
                    {
                        timer.Stop();
                        if (dialog != null) dialog.Close();
                        if (sentence != null) sentence.Close();
                        Console.WriteLine("Timeout at step " + step);
                        window.Close();
                        return;
                    }
                    if (dialog != null && dialog.Visible && (step == 1 || step == 3))
                    {
                        var labels = Descendants(dialog).OfType<Label>().Where(l => l.Text.Contains("По контексту")).ToList();
                        Equal(1, labels.Count, "one preferred reading");
                        Equal(true, labels.Any(l => l.Text.StartsWith(step == 1 ? "стать " : "сталь ")), "context in dialog");
                        step++;
                        dialog.Close();
                    }
                    else if (dialog == null && window.ContainsFocus && (step == 0 || step == 2))
                    {
                        Equal("Разбор слова", action.Text, "analysis available");
                        editor.Select(step == 0 ? example.IndexOf("стали") : example.LastIndexOf("стали"), 5);
                        step++;
                        action.PerformClick();
                    }
                    else if (step == 4 && dialog == null)
                    {
                        Equal(example, editor.Text, "analysis preserved editor contents");
                        Equal("стали", editor.SelectedText, "analysis preserved selection");
                        editor.Text = phrase;
                        editor.SelectAll();
                        Equal(true, syntax.Visible && syntax.Enabled, "sentence action available");
                        step++;
                        syntax.PerformClick();
                    }
                    else if (step == 5 && sentence != null && sentence.Visible)
                    {
                        var labels = Descendants(sentence).OfType<Label>().Select(l => l.Text).ToArray();
                        Equal(true, labels.Contains("Новая программа работает."), "proposed correction");
                        Equal(true, labels.Any(l => l.Contains("Подлежащее")), "subject in dialog");
                        Equal(true, labels.Any(l => l.Contains("Сказуемое")), "predicate in dialog");
                        step++;
                        sentence.Close();
                    }
                    else if (step == 6 && sentence == null)
                    {
                        Equal(phrase, editor.Text, "sentence analysis is read-only");
                        Equal(phrase, editor.SelectedText, "sentence analysis preserves selection");
                        editor.Text = complex;
                        editor.SelectAll();
                        step++;
                        syntax.PerformClick();
                    }
                    else if (step == 7 && sentence != null && sentence.Visible)
                    {
                        var labels = Descendants(sentence).OfType<Label>().Select(l => l.Text).ToArray();
                        Equal(true, labels.Contains("Книга, которую ты дал, лежит на столе."), "both commas in dialog");
                        Equal(true, labels.Any(l => l.Contains("которую ты дал") && l.Contains("Придаточная часть")),
                            "relative clause in dialog");
                        step++;
                        sentence.Close();
                    }
                    else if (step == 8 && sentence == null)
                    {
                        Equal(complex, editor.Text, "punctuation preview is read-only");
                        Equal(complex, editor.SelectedText, "punctuation preview preserves selection");
                        editor.Text = longInput;
                        editor.SelectAll();
                        step++;
                        syntax.PerformClick();
                    }
                    else if (step == 9 && sentence != null && sentence.Visible)
                    {
                        var labels = Descendants(sentence).OfType<Label>().Select(l => l.Text).ToArray();
                        Equal(true, labels.Contains(longInput), "full text available in long report");
                        Equal(true, labels.Contains(LongSentence + "."), "all commas in long report");
                        Equal(5, labels.Count(l => l.Contains("·") && l.Contains("Придаточная часть")),
                            "all subordinate parts in dialog");
                        step++;
                        sentence.Close();
                    }
                    else if (step == 10 && sentence == null)
                    {
                        Equal(longInput, editor.SelectedText, "long sentence stays selected");
                        editor.Text = phrase + " ученики учиться. партия закончилась патом. " + complex + " " + longInput;
                        step++;
                        check.PerformClick();
                    }
                    else if (step == 11 && check.Enabled)
                    {
                        Equal("Новая программа работает. Ученики учатся. Партия закончилась патом. " +
                            "Книга, которую ты дал, лежит на столе. " + LongSentence + ".",
                            editor.Text, "manual correction after analysis");
                        editor.Clear();
                        Equal("Взять пример", action.Text, "sample available again");
                        Equal(false, syntax.Visible, "hide sentence action for empty text");
                        timer.Stop();
                        step++;
                        window.Close();
                    }
                };
                Application.Run(window);
                Console.WriteLine("Analysis dialog checks: {0}, failures: {1}", total, failures);
                return step == 12 && failures == 0 ? 0 : 1;
            }
        }

        private static void WordAnalysisChecks()
        {
            using (var term = new WordAnalysis("Аппрув", new MorphReading[0]))
                Equal(true, Descendants(term).OfType<Label>().Any(l => l.Text.Contains("подсказки Windows")),
                    "known jargon without invented morphology");
            const string text = "Они стали лучше.";
            Equal("стали", WordAnalysis.WordAt(text, 4, 5), "analysis selected word");
            Equal("стали", WordAnalysis.WordAt(text, 4, 6), "analysis selection with a space");
            Equal("стали", WordAnalysis.WordAt(text, 4, 0), "analysis word starts at caret");
            Equal("стали", WordAnalysis.WordAt(text, 6, 0), "analysis word at caret");
            Equal("стали", WordAnalysis.WordAt(text, 9, 0), "analysis caret after word");
            Equal("лучше", WordAnalysis.WordAt(text, text.Length, 0), "analysis after punctuation");
            Equal("Ёлки", WordAnalysis.WordAt("«Ёлки»\u00a0", 7, 0), "analysis keeps case and yo");
            Equal("кто-то", WordAnalysis.WordAt("кто-то", 3, 0), "analysis hyphen");
            Equal(null, WordAnalysis.WordAt(text, 4, 4), "analysis rejects partial word");
            Equal(null, WordAnalysis.WordAt(text, 0, 9), "analysis rejects several words");
            Equal(null, WordAnalysis.WordAt("имя_2", 1, 0), "analysis ignores identifier");
            Equal(null, WordAnalysis.WordAt("Aнализ", 3, 0), "analysis ignores mixed script");
            Equal(null, WordAnalysis.WordAt("тут\r\n", 5, 0), "analysis stays on caret line");
            Equal(null, WordAnalysis.WordAt("", 0, 0), "analysis empty");
            string previous, earlier;
            Equal("стали", WordAnalysis.WordAt("Лист из прочной\u00a0стали.", 15, 7, out previous, out earlier),
                "analysis selected word including surrounding separators");
            Equal("прочной", previous, "analysis previous word across nbsp");
            Equal("из", earlier, "analysis limits context to two words");
            Equal("стали", WordAnalysis.WordAt("Из стали. Они стали", 16, 0, out previous, out earlier),
                "analysis repeated word at caret");
            Equal("Они", previous, "analysis context belongs to selected occurrence");
            Equal(null, earlier, "analysis earlier word across sentence boundary");
            foreach (string gap in new[] { ", ", "\r\n", "\t", "  ", " ABC ", " — ", " 12 ", " «" })
            {
                string example = "Вот они" + gap + "стали";
                WordAnalysis.WordAt(example, example.Length, 0, out previous, out earlier);
                Equal(null, previous, "analysis rejects previous word across " + gap);
                Equal(null, earlier, "analysis rejects earlier word across " + gap);
            }
            Equal("женский род, единственное число, дательный падеж",
                WordAnalysis.Describe("NOUN,femn sing,datv"), "analysis noun features");
            Equal("совершенный вид, множественное число, прошедшее время",
                WordAnalysis.Describe("VERB,perf plur,past"), "analysis verb features");
        }
    }
}
