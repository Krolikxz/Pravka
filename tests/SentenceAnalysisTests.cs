using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Pravka
{
    internal static partial class Tests
    {
        private static void SentenceAnalysisChecks()
        {
            const string text = "Они читают. Мы пишем?!\r\nПора домой…";
            int second = text.IndexOf("Мы");
            Equal("Они читают.", SentenceAnalysis.SentenceAt(text, 0, 0), "sentence at start");
            Equal("Они читают.", SentenceAnalysis.SentenceAt(text, second - 1, 0), "sentence after period");
            Equal("Мы пишем?!", SentenceAnalysis.SentenceAt(text, second, 0), "at next sentence");
            Equal("Мы пишем?!", SentenceAnalysis.SentenceAt(text, text.IndexOf('!'), 0), "combined punctuation");
            Equal("Пора домой…", SentenceAnalysis.SentenceAt(text, text.Length, 0), "sentence at end");
            Equal("Мы пишем?!", SentenceAnalysis.SentenceAt(text, second, "Мы пишем".Length), "selected without punctuation");
            Equal("Мы пишем?!", SentenceAnalysis.SentenceAt(text, second - 1, " Мы пишем?!\r\n".Length),
                "selected with whitespace");
            Equal("Они пишут", SentenceAnalysis.SentenceAt("  Они пишут  ", 13, 0), "unpunctuated sentence");
            Equal("Новая\u00a0книга.", SentenceAnalysis.SentenceAt("Новая\u00a0книга.  ", 14, 0), "sentence after spaces");
            Equal("«Он здесь!»", SentenceAnalysis.SentenceAt("«Он здесь!» Она там.", 5, 0), "closing quote");
            Equal("Снег", SentenceAnalysis.SentenceAt("Ветер\nСнег\nДождь", 7, 0), "line boundary");
            Equal(null, SentenceAnalysis.SentenceAt(text, 0, "Они чита".Length), "partial word");
            Equal(null, SentenceAnalysis.SentenceAt(text, 0, "Они".Length), "incomplete sentence");
            Equal(null, SentenceAnalysis.SentenceAt(text, second + 3, "пишем".Length), "missing subject");
            Equal(null, SentenceAnalysis.SentenceAt(text, 0, text.Length), "multiple sentences");
            Equal(null, SentenceAnalysis.SentenceAt("Нет.\r\n", 6, 0), "empty line");
            Equal(null, SentenceAnalysis.SentenceAt("  ", 0, 2), "whitespace");
            Equal(null, SentenceAnalysis.SentenceAt("сайт.рф", 6, 0), "protected domain");
            const string code = "```\r\nОни работает.\r\n```";
            Equal(null, SentenceAnalysis.SentenceAt(code, code.IndexOf("Они"), 0), "protected fenced code");
            Equal(null, SentenceAnalysis.SentenceAt(null, 0, 0), "no editor text");
            Equal(null, SentenceAnalysis.SentenceAt(text, -1, 0), "invalid start");
            Equal(null, SentenceAnalysis.SentenceAt(text, 1, int.MaxValue), "invalid selection length");

            const string original = "Я помню как мы вошли в дом который стоял на берегу реки " +
                "и как хозяин показал нам комнату из окна которой было видно старую пристань " +
                "где каждое утро собирались рыбаки чтобы вместе выйти на воду до восхода солнца.";
            var report = new SentenceReport { Text = original, Suggestion = original.Replace("помню как", "помню, как")
                .Replace("дом который", "дом, который").Replace("реки и", "реки, и").Replace("комнату из", "комнату, из")
                .Replace("пристань где", "пристань, где").Replace("рыбаки чтобы", "рыбаки, чтобы"),
                Note = "В предложении несколько придаточных частей." };
            foreach (var part in report.Suggestion.Split(','))
                report.Links.Add(new SyntaxLink("Часть предложения", part.Trim(), "Связь между частями."));
            Equal(original, SentenceAnalysis.SentenceAt(original, original.Length, 0), "long sentence at caret");
            using (var dialog = new SentenceAnalysis(report))
            {
                Layout(dialog);
                var panel = Descendants(dialog).OfType<FlowLayoutPanel>().Single();
                var labels = Descendants(dialog).OfType<Label>().ToArray();
                var source = labels.Single(l => l.Text == original);
                Equal(true, panel.AutoScroll && !panel.WrapContents, "long report scrolls vertically");
                Equal(true, source.Parent == panel && source.AutoSize && !source.AutoEllipsis, "full original in report");
                Equal(true, labels.Single(l => l.Text == report.Suggestion).Parent == panel, "long suggestion in report");
                Equal(true, labels.Single(l => l.Text == report.Note).Parent == panel, "long report explanation");
                Equal(report.Links.Count, panel.Controls.OfType<Label>().Count(l => l.Text.Contains("·")),
                    "all sentence parts present");
            }
            using (var dialog = new SentenceAnalysis(new SentenceReport { Text = original, Note = "Фраза не разобрана." }))
                Equal(true, Descendants(dialog).OfType<FlowLayoutPanel>().Single().Controls.OfType<Label>()
                    .Any(l => l.Text == original), "long original remains readable without a suggestion");
            using (var dialog = new SentenceAnalysis(new SentenceReport { Text = "Мы пришли." }))
                Equal(true, dialog.Controls.OfType<Label>().Any(l => l.Text == "Мы пришли."), "short source in header");

            var settings = new Settings { Spelling = true, Syntax = true };
            using (var logo = Icon.ExtractAssociatedIcon(Application.ExecutablePath))
            using (var window = new MainWindow(settings, logo, false, true, delegate { }, delegate { }))
            {
                var options = Descendants(window).OfType<Option>();
                var spelling = options.Single(o => o.Text == "Исправлять опечатки");
                var syntax = options.Single(o => o.Text == "Проверять согласование и падежи");
                Equal(true, syntax.Enabled && syntax.Checked, "syntax available");
                spelling.Checked = false;
                Equal(false, syntax.Enabled, "spelling off disables syntax toggle");
                Equal(true, settings.Syntax, "disabled toggle retains preference");
                spelling.Checked = true;
                Equal(true, syntax.Enabled && syntax.Checked, "syntax available again");
                syntax.Checked = false;
                Equal(false, settings.Syntax, "independent syntax opt-out");
                Equal(true, settings.Spelling, "syntax opt-out preserves spelling");
            }
        }
    }
}
