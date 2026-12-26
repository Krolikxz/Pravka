using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace Pravka
{
    internal sealed class WordAnalysis : Form
    {
        private static readonly Regex Russian = new Regex(
            @"(?<![\p{L}\p{M}\d_-])[а-яёА-ЯЁ]+(?:-[а-яёА-ЯЁ]+)*(?![\p{L}\p{M}\d_-])");
        private const string Separators = " \t\u00a0.,!?…:;«»„“”\"()";

        // A selection must contain one complete word. At a caret just after
        // punctuation or a space use the preceding word on the same line.
        internal static string WordAt(string text, int start, int length)
        {
            string previous, earlier;
            return WordAt(text, start, length, out previous, out earlier);
        }

        internal static string WordAt(string text, int start, int length, out string previous, out string earlier)
        {
            previous = earlier = null;
            if (String.IsNullOrEmpty(text) || start < 0 || start > text.Length ||
                length < 0 || length > text.Length - start) return null;
            int end = start + length;
            if (length != 0)
            {
                while (start < end && Separators.IndexOf(text[start]) >= 0) start++;
                while (end > start && Separators.IndexOf(text[end - 1]) >= 0) end--;
            }
            else if (start == text.Length || Separators.IndexOf(text[start]) >= 0)
            {
                while (start > 0 && Separators.IndexOf(text[start - 1]) >= 0) start--;
            }
            Match left = null, beforeLeft = null;
            foreach (Match match in Russian.Matches(text))
            {
                if (match.Index > start) break;
                int right = match.Index + match.Length;
                if (length == 0 ? right >= start : match.Index == start && right == end)
                {
                    if (Adjacent(text, left, match))
                    {
                        previous = left.Value;
                        if (Adjacent(text, beforeLeft, left)) earlier = beforeLeft.Value;
                    }
                    return match.Value;
                }
                beforeLeft = left;
                left = match;
            }
            return null;
        }

        private static bool Adjacent(string text, Match left, Match right)
        {
            return left != null && left.Index + left.Length + 1 == right.Index &&
                (text[right.Index - 1] == ' ' || text[right.Index - 1] == '\u00a0');
        }

        private static readonly Dictionary<string, string> Parts = new Dictionary<string, string>
        {
            { "NOUN", "существительное" }, { "ADJF", "прилагательное" }, { "ADJS", "краткое прилагательное" },
            { "COMP", "сравнительная степень" }, { "VERB", "глагол" }, { "INFN", "глагол, инфинитив" },
            { "PRTF", "причастие" }, { "PRTS", "краткое причастие" }, { "GRND", "деепричастие" },
            { "NUMR", "числительное" }, { "ADVB", "наречие" }, { "NPRO", "местоимение" },
            { "PRED", "предикатив" }, { "PREP", "предлог" }, { "CONJ", "союз" },
            { "PRCL", "частица" }, { "INTJ", "междометие" }
        };

        private static readonly Dictionary<string, string> Features = new Dictionary<string, string>
        {
            { "anim", "одушевлённое" }, { "inan", "неодушевлённое" },
            { "masc", "мужской род" }, { "femn", "женский род" }, { "neut", "средний род" },
            { "ms-f", "общий род" }, { "sing", "единственное число" }, { "plur", "множественное число" },
            { "nomn", "именительный падеж" }, { "gent", "родительный падеж" },
            { "datv", "дательный падеж" }, { "accs", "винительный падеж" },
            { "ablt", "творительный падеж" }, { "loct", "предложный падеж" },
            { "voct", "звательная форма" }, { "gen2", "второй родительный падеж" },
            { "loc2", "местный падеж" }, { "Sgtm", "только единственное число" },
            { "Pltm", "только множественное число" }, { "Ms-f", "общий род" },
            { "perf", "совершенный вид" }, { "impf", "несовершенный вид" },
            { "tran", "переходный" }, { "intr", "непереходный" },
            { "1per", "1-е лицо" }, { "2per", "2-е лицо" }, { "3per", "3-е лицо" },
            { "pres", "настоящее время" }, { "past", "прошедшее время" }, { "futr", "будущее время" },
            { "indc", "изъявительное наклонение" }, { "impr", "повелительное наклонение" },
            { "actv", "действительный залог" }, { "pssv", "страдательный залог" },
            { "Impe", "безличный" }, { "Abbr", "сокращение" }, { "Fixd", "несклоняемое" },
            { "Name", "имя" }, { "Surn", "фамилия" }, { "Patr", "отчество" },
            { "Geox", "географическое название" }, { "Orgn", "организация" },
            { "Qual", "качественное" }, { "Poss", "притяжательное" }, { "Supr", "превосходная степень" },
            { "Ques", "вопросительное" }, { "Dmns", "указательное" }, { "Prnt", "вводное слово" },
            { "Arch", "устаревшее" }, { "Infr", "разговорное" }, { "Slng", "жаргонное" },
            { "Erro", "ошибочная форма" }, { "Dist", "искажённая форма" },
            { "Hypo", "гипотетическая форма" }, { "Litr", "литературный вариант" },
            { "GNdr", "род не выражен" }, { "Inmx", "одушевлённость зависит от значения" },
            { "Subx", "может быть существительным" }, { "Prdx", "может быть сказуемым" },
            { "Adjx", "может быть прилагательным" }, { "Apro", "местоименное" },
            { "Anum", "порядковое" }, { "Anph", "отсылает к ранее названному" },
            { "Af-p", "после предлога" }, { "Vpre", "вариант предлога" },
            { "Impx", "возможно безличное употребление" }, { "Fimp", "особая форма деепричастия" },
            { "incl", "включая говорящего" }, { "excl", "без говорящего" },
            { "Coun", "счётная форма" }, { "Coll", "собирательное" },
            { "Cmp2", "с приставкой по-" }, { "V-ey", "форма на -ею" }, { "V-oy", "форма на -ою" },
            { "V-ej", "форма на -ей" }, { "V-be", "форма на -ье" }, { "V-en", "форма на -енен" },
            { "V-ie", "вариант с -и-" }, { "V-bi", "форма на -ьи" }, { "V-sh", "форма на -ши" }
        };

        internal static string Describe(string tag)
        {
            var result = new List<string>();
            foreach (string code in tag.Split(',', ' '))
            {
                string feature;
                if (Features.TryGetValue(code, out feature)) result.Add(feature);
            }
            return String.Join(", ", result);
        }

        internal WordAnalysis(string word, MorphReading[] readings, MorphReading preferred = null)
        {
            SuspendLayout();
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = "Разбор слова";
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.Paper;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = ShowInTaskbar = ShowIcon = false;
            int count = readings == null ? 0 : readings.Length;
            int height = count == 0 ? 92 : 20 + 100 * Math.Min(count, 3);
            ClientSize = new Size(492, 143 + height);
            Theme.Label(this, word == null ? "Выберите слово" : "«" + word + "»",
                19, 8, 452, 36, 16, Theme.Ink, true).AutoEllipsis = true;
            string caption = count == 0 ? "Морфологический разбор" : "Начальная форма и признаки";
            if (count > 1) caption += "   ·   Варианты разбора (" + count + ")";
            Theme.Label(this, caption, 20, 41, 452, 24, 10, Theme.Muted);
            var card = new Card(this, 20, 77, 452, height);
            var list = new FlowLayoutPanel { Bounds = new Rectangle(12, 9, 428, height - 18),
                AutoScroll = true, WrapContents = false, FlowDirection = FlowDirection.TopDown, BackColor = Color.White };
            card.Controls.Add(list);
            if (count == 0)
            {
                string message = word == null ? "Выделите одно русское слово или поставьте курсор внутри него." :
                    readings == null ? "Морфологический словарь недоступен." :
                    DomainLexicon.Accepts(word.ToLowerInvariant()) ?
                    "«Правка» знает это слово и пропускает подсказки Windows. В OpenCorpora нет разбора этой формы." :
                    "В словаре нет этой формы. Проверьте написание или выберите другое слово.";
                Line(list, message, true);
            }
            else
            {
                int first = count > 1 && preferred != null ? Array.IndexOf(readings, preferred) : -1;
                if (first >= 0) AddReading(list, word, readings[first], true);
                for (int i = 0; i < count; i++)
                    if (i != first) AddReading(list, word, readings[i], false);
            }
            var source = new SoftButton(this, "OpenCorpora · CC BY-SA 3.0", 18, height + 89, 211, 38,
                Theme.Paper, Theme.Muted);
            source.Click += delegate
            {
                using (var stream = typeof(WordAnalysis).Assembly.GetManifestResourceStream("Morphology.NOTICE.txt"))
                using (var reader = new StreamReader(stream))
                    MessageBox.Show(this, reader.ReadToEnd(), "Словарь и лицензия", MessageBoxButtons.OK, MessageBoxIcon.Information);
            };
            var close = new SoftButton(this, "Закрыть", 348, height + 89, 124, 38, Theme.Blue, Color.White);
            close.DialogResult = DialogResult.Cancel;
            AcceptButton = CancelButton = close;
            ResumeLayout(false);
        }

        private static void AddReading(FlowLayoutPanel list, string word, MorphReading reading, bool preferred)
        {
            string part;
            if (!Parts.TryGetValue(reading.PartOfSpeech, out part)) part = reading.PartOfSpeech;
            string lemma = reading.Lemma;
            if (!String.Equals(word, reading.Form, StringComparison.OrdinalIgnoreCase))
                lemma = reading.Form + " → " + lemma;
            string title = lemma + "   ·   " + part;
            if (preferred) title += "   ·   По контексту";
            Line(list, title, true, preferred);
            string details = Describe(reading.Tag);
            if (details.Length > 0) Line(list, details, false);
        }

        private static void Line(FlowLayoutPanel list, string text, bool heading, bool preferred = false)
        {
            list.Controls.Add(new Label { Text = text, AutoSize = true, UseMnemonic = false,
                MaximumSize = new Size(394, 0), Margin = new Padding(6, heading ? 6 : 1, 0, heading ? 2 : 9),
                Font = Theme.Font(heading ? 11 : 10, heading),
                ForeColor = preferred ? Theme.Blue : heading ? Theme.Ink : Theme.Muted });
        }
    }
}
