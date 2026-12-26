using System;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace Pravka
{
    internal static partial class Tests
    {
        // Hidden controls can't receive PerformClick. Raise their normal click
        // event without showing a window, focusing another app or using input.
        private static void ReviewClick(Form form, string name)
        {
            var button = Descendants(form).OfType<Button>().Single(b => b.Text == name);
            Equal(true, button.Enabled, name + " available");
            typeof(Button).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(button, new object[] { EventArgs.Empty });
        }

        // The walkthrough in the guide highlights a suggestion with the
        // arrow keys. This should not accept it or alter the default preview.
        private static void RenderReview()
        {
            const string sample = "Превет, Анна! Я знаю что ты уже в пути. Не забудь одеть пальто и оплатить за проезд.";
            const string result = "Привет, Анна! Я знаю, что ты уже в пути. Не забудь одеть пальто и оплатить за проезд.";
            var model = CorrectionReview.Create(engine, sample, defaults);
            var form = new ReviewDialog(model, 10000);
            Layout(form);
            var list = Descendants(form).OfType<CheckedListBox>().Single();
            Equal(4, list.Items.Count, "guide review example");
            list.SelectedIndex = Array.FindIndex(model.Choices, c => c.Optional && c.Before == "одеть");
            Equal(2, list.SelectedIndex, "guide highlights the first suggestion");
            Equal(2, list.CheckedItems.Count, "only spelling and comma accepted");
            Equal(result, model.Result(), "guide initial review result");
            Render(form, "Review");
        }

        private static void ReviewDialogChecks()
        {
            const string text = "Превет. Мне нужно одеть пальто. Вот превет.";
            var options = defaults.Copy();
            var model = CorrectionReview.Create(engine, text, options);
            using (var form = new ReviewDialog(model, 10000))
            {
                Layout(form);
                var list = Descendants(form).OfType<CheckedListBox>().Single();
                var result = Descendants(form).OfType<TextBox>().Single(t => t.AccessibleName.StartsWith("Текст после"));
                Equal(3, list.Items.Count, "review dialog items");
                Equal(2, list.CheckedItems.Count, "default automatic selection");
                Equal("Привет. Мне нужно одеть пальто. Вот привет.", result.Text, "unconfirmed advice");
                Equal(true, result.ReadOnly && result.HideSelection == false, "read-only visible result selection");
                Equal(DialogResult.Cancel, form.CancelButton.DialogResult, "escape cancels");
                Equal(DialogResult.OK, form.AcceptButton.DialogResult, "apply only on confirmation");
                list.SelectedIndex = 1;
                Equal("одеть", result.SelectedText, "highlight original recommendation");
                list.SetItemChecked(1, true);
                Equal("надеть", result.SelectedText, "highlight accepted recommendation");
                Equal("Привет. Мне нужно надеть пальто. Вот привет.", result.Text, "accept advice");
                list.SelectedIndex = 0;
                ReviewClick(form, "В исключения");
                Equal(1, list.CheckedItems.Count, "stage exclusion for both spellings");
                Equal("Превет. Мне нужно надеть пальто. Вот превет.", result.Text, "exclude both occurrences");
                list.SetItemChecked(0, true);
                Equal(false, list.GetItemChecked(0), "cannot apply an excluded word");
                Equal("", options.Exceptions, "dialog keeps settings unchanged");
                ReviewClick(form, "Убрать из исключений");
                Equal(3, list.CheckedItems.Count, "restore staged choices");
                ReviewClick(form, "Снять все");
                Equal(text, result.Text, "clear all");
                Equal(false, ((Button)form.AcceptButton).Enabled, "empty selection");
                ReviewClick(form, "В исключения");
                Equal(true, ((Button)form.AcceptButton).Enabled, "can save just an exclusion");
                ReviewClick(form, "Убрать из исключений");
                ReviewClick(form, "Как в «Исправить»");
                Equal(2, list.CheckedItems.Count, "reset to automatic");
                Equal(engine.Apply(text, options, true, true), result.Text, "reset matches automatic check");
                ReviewClick(form, "В исключения");
                ReviewClick(form, "Отмена");
                Equal(DialogResult.Cancel, form.DialogResult, "cancel after staging");
            }
            Equal("", options.Exceptions, "no implicit persistence");

            var combined = CorrectionReview.Create(engine, "одень шапку.", options);
            using (var form = new ReviewDialog(combined, 10000))
            {
                Layout(form);
                var list = Descendants(form).OfType<CheckedListBox>().Single();
                Equal(2, list.Items.Count, "capital and advice in the dialog");
                Equal(1, list.CheckedItems.Count, "only capital selected initially");
                list.SetItemChecked(1, true);
                Equal("Надень шапку.", combined.Result(), "advice with capital");
                list.SetItemChecked(0, false);
                Equal("надень шапку.", combined.Result(), "advice alone");
                ReviewClick(form, "Снять все");
                Equal("одень шапку.", combined.Result(), "clear combined choices");
                ReviewClick(form, "Как в «Исправить»");
                Equal("Одень шапку.", combined.Result(), "restore automatic capital");
            }

            const string sentence = "Отчёт подготовленный вчера уже отправлен.";
            var commas = CorrectionReview.Create(engine, sentence, options);
            using (var form = new ReviewDialog(commas, 10000))
            {
                Layout(form);
                var list = Descendants(form).OfType<CheckedListBox>().Single();
                var result = Descendants(form).OfType<TextBox>().Single(t => t.AccessibleName.StartsWith("Текст после"));
                Equal(1, list.Items.Count, "one choice for two commas");
                Equal(true, list.Items[0].ToString().Contains("Запятые вокруг «подготовленный вчера»"),
                    "describe the pair of commas");
                Equal(false, ((Button)form.AcceptButton).Enabled, "no advice initially selected");
                Equal(sentence, result.Text, "no commas without confirmation");
                list.SetItemChecked(0, true);
                Equal(", подготовленный вчера,", result.SelectedText, "highlight both commas");
                Equal("Отчёт, подготовленный вчера, уже отправлен.", result.Text, "paired punctuation preview");
                Equal(true, ((Button)form.AcceptButton).Enabled, "advice accepted explicitly");
                ReviewClick(form, "Как в «Исправить»");
                Equal(sentence, result.Text, "reset removes both commas");
            }

            // The 40-character cut lands between the two UTF-16 units of the emoji.
            const string gerund = "Оценив конкурентоспособность я подготовил отчёт.\r\n";
            string tail = "😀" + new string('я', 39);
            foreach (var pair in new[] { new[] { "Слово", "Слово" }, new[] { tail, tail },
                new[] { "Метка" + tail, "…" + tail } })
            using (var form = new ReviewDialog(CorrectionReview.Create(engine, gerund + pair[0], options), 10000))
            {
                Layout(form);
                var list = Descendants(form).OfType<CheckedListBox>().Single();
                var reason = Descendants(form).OfType<TextBox>().Single(t => t.AccessibleName.StartsWith("Вариант"));
                const string caption = "Запятая после «конкурентоспособность»";
                Equal(true, list.Items[0].ToString().Contains(caption), "complete long word in advice list");
                Equal(true, reason.Text.Contains(caption), "complete long word in explanation");
                list.SelectedIndex = 1;
                string ending = "Точка после «" + pair[1] + "»";
                Equal(ending, list.Items[1], "caption respects line and surrogate boundaries");
                Equal(true, reason.Text.Contains(ending), "same context in punctuation explanation");
            }

            var dependent = CorrectionReview.Create(engine, "коллеги проверьте отчёт.", options);
            using (var form = new ReviewDialog(dependent, 10000))
            {
                Layout(form);
                var list = Descendants(form).OfType<CheckedListBox>().Single();
                list.SelectedIndex = 1;
                list.SetItemChecked(1, true);
                list.SelectedIndex = 0;
                ReviewClick(form, "В исключения");
                Equal("коллеги", dependent.Exceptions, "exclude address");
                Equal(0, list.CheckedItems.Count, "also disable its punctuation");
                list.SelectedIndex = 1;
                ReviewClick(form, "Убрать из исключений");
                Equal("", dependent.Exceptions, "remove the actual blocking word via its comma");
                Equal("Коллеги, проверьте отчёт.", dependent.Result(), "restore the original choices");
            }

            var tooLong = CorrectionReview.Create(engine, "Превет", options);
            using (var form = new ReviewDialog(tooLong, 6))
            {
                Layout(form);
                var list = Descendants(form).OfType<CheckedListBox>().Single();
                Equal(false, ((Button)form.AcceptButton).Enabled, "block truncated result");
                list.SetItemChecked(1, false);
                Equal(true, ((Button)form.AcceptButton).Enabled, "allow shorter subset");
                Equal("Привет", tooLong.Result(), "fits exactly");
            }
            using (var form = new ReviewDialog(CorrectionReview.Create(engine, "Привет.", options), 10000))
            {
                Layout(form);
                Equal(form.AcceptButton, form.CancelButton, "no changes only closes");
                Equal(DialogResult.Cancel, form.AcceptButton.DialogResult, "empty review cannot apply");
            }
            int saves = 0;
            MainWindow.EditorRequest disposed;
            using (var icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath))
            using (var window = new MainWindow(options, icon, false, false, delegate { }, delegate { saves++; }))
            {
                Layout(window);
                var review = Descendants(window).OfType<Button>().Single(b => b.Text == "Проверить");
                var check = Descendants(window).OfType<Button>().Single(b => b.Text == "Исправить");
                Equal(false, review.Enabled || check.Enabled, "nothing to check");
                var editor = window.Editor;
                editor.Text = text;
                Equal(true, review.Enabled && check.Enabled, "both checking modes available");
                window.SetPaused(true);
                Equal(true, review.Enabled && check.Enabled, "manual checks are available on pause");
                editor.Select(0, 6);
                string corrected = engine.Apply(text, options, true, true);
                var request = new MainWindow.EditorRequest(window);
                var changes = CorrectionReview.Create(engine, text, request.Options);
                Equal(true, request.Current, "fresh editor request");
                Equal(false, request.Confirm(changes, DialogResult.Cancel), "dismiss with selection");
                Equal(false, request.Confirm(combined, DialogResult.OK), "result from another document");
                Equal(text, editor.Text, "no stale changes");
                Equal("Превет", editor.SelectedText, "no stale selection changes");
                editor.Select(0, 0);
                Equal(false, request.Confirm(changes, DialogResult.OK), "changed selection length");
                editor.Select(1, 6);
                Equal(false, request.Confirm(changes, DialogResult.OK), "changed selection start");
                editor.Select(0, 6);
                editor.Text = text + "!";
                Equal(false, request.Confirm(changes, DialogResult.OK), "document changed during review");
                editor.Text = text;
                editor.Select(0, 6);
                Equal(false, request.Confirm(changes, DialogResult.OK), "same text but different revision");
                request = new MainWindow.EditorRequest(window);
                foreach (string flag in new[] { "Spelling", "Punctuation", "Syntax", "Layout", "Capitals",
                    "Windows", "DoubleSpace", "SwitchToRussian" })
                {
                    var field = typeof(Settings).GetField(flag);
                    bool old = (bool)field.GetValue(options);
                    field.SetValue(options, !old);
                    Equal(false, request.Confirm(changes, DialogResult.OK), "stale option " + flag);
                    field.SetValue(options, old);
                }
                options.Exceptions = "Альфа";
                Equal(false, request.Confirm(changes, DialogResult.OK), "exception list changed");
                options.Exceptions = "";
                string error;
                PersonalReplacements personal;
                Equal(true, PersonalReplacements.TryParse("ипи = апи", out personal, out error), "replacement setup");
                options.Replacements = personal;
                Equal(false, request.Confirm(changes, DialogResult.OK), "personal dictionary changed");
                options.Replacements = PersonalReplacements.Empty;
                Equal("Превет", editor.SelectedText, "stale options leave original selection");
                Equal(true, request.Confirm(changes, DialogResult.OK), "one-shot editor replacement");
                Equal(corrected, editor.Text, "editor result");
                Equal(true, editor.CanUndo, "undo possible");
                editor.Undo();
                Equal(text, editor.Text, "single undo restores original");
                Equal(0, saves, "ordinary review does not save settings");
                request = new MainWindow.EditorRequest(window);
                changes = CorrectionReview.Create(engine, text, request.Options);
                changes.ToggleException(changes.Choices[0]);
                changes.Choices.Single(c => c.Optional).Selected = true;
                Equal(false, request.Confirm(changes, DialogResult.Cancel), "cancel staged exception");
                Equal(0, saves, "cancel skips settings write");
                Equal("", options.Exceptions, "cancel preserves dictionary");
                Equal(text, editor.Text, "cancel preserves document");
                Equal(true, request.Confirm(changes, DialogResult.OK), "apply advice plus exception");
                Equal("Превет. Мне нужно надеть пальто. Вот превет.", editor.Text, "confirmed advice");
                Equal("превет", options.Exceptions, "confirm adds the selected word only");
                Equal(1, saves, "persist exactly once");
                Equal(false, request.Confirm(changes, DialogResult.OK), "cannot apply stale review twice");
                Equal(1, saves, "no duplicate save");
                editor.Clear();
                Equal(false, review.Enabled || check.Enabled, "cleared buttons");
                disposed = new MainWindow.EditorRequest(window);
            }
            Equal(false, disposed.Current, "window closed during check");
        }
    }
}
