using System;
using System.Drawing;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace Pravka
{
    internal sealed class SentenceAnalysis : Form
    {
        private static readonly Regex Sentences = new Regex(
            @"(?<body>[^.!?…\r\n]+)(?:[.!?…]+[»”""\)\]]*)?");

        // Never turn a selected fragment into an independent sentence.
        // Allow omission of the final punctuation, but retain it for analysis.
        internal static string SentenceAt(string text, int start, int length)
        {
            if (String.IsNullOrEmpty(text) || start < 0 || start > text.Length ||
                length < 0 || length > text.Length - start) return null;
            int end = start + length;
            if (length != 0)
            {
                while (start < end && Char.IsWhiteSpace(text[start])) start++;
                while (end > start && Char.IsWhiteSpace(text[end - 1])) end--;
                if (start == end) return null;
            }
            else if (start == text.Length || Char.IsWhiteSpace(text[start]))
            {
                while (start > 0 && " \t\u00a0".IndexOf(text[start - 1]) >= 0) start--;
            }

            foreach (Match match in Sentences.Matches(text))
            {
                if (match.Index > start) break;
                int left = match.Index, right = left + match.Length;
                if (right < start) continue;
                int bodyEnd = left + match.Groups["body"].Length;
                while (left < bodyEnd && Char.IsWhiteSpace(text[left])) left++;
                while (bodyEnd > left && Char.IsWhiteSpace(text[bodyEnd - 1])) bodyEnd--;
                if (left == bodyEnd) continue;
                if (length != 0)
                {
                    if (left != start || (end != right && end != bodyEnd)) continue;
                }
                else if (start == right && right < text.Length && !Char.IsWhiteSpace(text[right])) continue;

                // A period inside a URL or code span must not expose part of
                // a protected token as a standalone Russian sentence.
                var protection = new TextProtection(text);
                if (protection.At(left) || protection.At(bodyEnd - 1)) return null;
                return text.Substring(left, right - left).TrimEnd();
            }
            return null;
        }

        internal SentenceAnalysis(SentenceReport report)
        {
            SuspendLayout();
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = "Разбор фразы";
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.Paper;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = ShowInTaskbar = ShowIcon = false;
            bool empty = report == null || String.IsNullOrWhiteSpace(report.Text);
            bool suggestion = !empty && !String.IsNullOrEmpty(report.Suggestion);
            int count = empty || report.Links == null ? 0 : report.Links.Count;
            bool scrollSource = !empty && !FitsHeader(report.Text);
            int height = scrollSource ? 385 : count == 0 ? 112 : Math.Min(385, 82 + 62 * count + (suggestion ? 52 : 0));
            ClientSize = new Size(516, height + 163);
            Theme.Label(this, "Синтаксический разбор", 19, 8, 476, 35, 15, Theme.Ink, true);
            if (!scrollSource)
                Theme.Label(this, empty ? "Выберите предложение" : report.Text, 20, 43, 476, 43, 11, Theme.Muted);

            // Reclaim the two-line header for the scrollable report when the
            // original sentence would otherwise be truncated.
            int extra = scrollSource ? 43 : 0;
            var card = new Card(this, 20, 96 - extra, 476, height + extra);
            var list = new FlowLayoutPanel { Bounds = new Rectangle(12, 9, 452, height + extra - 18),
                AutoScroll = true, WrapContents = false, FlowDirection = FlowDirection.TopDown, BackColor = Color.White };
            list.SuspendLayout();
            card.Controls.Add(list);
            if (empty)
            {
                Line(list, "Поставьте курсор в предложение или выделите его целиком. Выберите текст без ссылок и кода.",
                    Theme.Ink, false, 6);
            }
            else
            {
                if (scrollSource)
                {
                    Line(list, "Исходное предложение", Theme.Muted, false, 3);
                    Line(list, report.Text, Theme.Ink, false, 1);
                }
                if (suggestion)
                {
                    Line(list, "Вариант исправления", Theme.Muted, false, scrollSource ? 12 : 3);
                    Line(list, report.Suggestion, Theme.Blue, true, 1);
                }
                Line(list, report.Note, Theme.Muted, false, 5);
                if (count > 0)
                    foreach (var link in report.Links)
                    {
                        Line(list, link.Word + "   ·   " + link.Role, Theme.Ink, true, 12);
                        Line(list, link.Detail, Theme.Muted, false, 1);
                    }
            }
            list.ResumeLayout();
            Theme.Label(this, "Разбор не изменяет текст", 20, height + 109, 300, 35, 9.5f, Theme.Muted);
            var close = new SoftButton(this, "Закрыть", 372, height + 108, 124, 38, Theme.Blue, Color.White);
            close.DialogResult = DialogResult.Cancel;
            AcceptButton = CancelButton = close;
            ResumeLayout(false);
        }

        private static bool FitsHeader(string text)
        {
            using (var font = Theme.Font(11, false))
            {
                var size = TextRenderer.MeasureText(text, font, new Size(476, int.MaxValue),
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                return size.Width <= 476 && size.Height <= 43;
            }
        }

        private static void Line(FlowLayoutPanel list, string text, Color color, bool bold, int gap)
        {
            if (String.IsNullOrWhiteSpace(text)) return;
            list.Controls.Add(new Label { Text = text, AutoSize = true, UseMnemonic = false,
                MaximumSize = new Size(418, 0), Margin = new Padding(6, gap, 0, 0),
                Font = Theme.Font(bold ? 11 : 10, bold), ForeColor = color });
        }
    }
}
