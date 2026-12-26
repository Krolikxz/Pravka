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
            using (var icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath))
            using (var window = new MainWindow(options, icon, false, false, delegate { }, delegate { }))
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
                var replace = typeof(MainWindow).GetMethod("ReplaceText", BindingFlags.Instance | BindingFlags.NonPublic);
                Equal(false, replace.Invoke(window, new object[] { "Устаревший текст.", corrected }), "stale result");
                Equal(text, editor.Text, "no stale changes");
                Equal("Превет", editor.SelectedText, "no stale selection changes");
                Equal(true, replace.Invoke(window, new object[] { text, corrected }), "one-shot editor replacement");
                Equal(corrected, editor.Text, "editor result");
                Equal(true, editor.CanUndo, "undo possible");
                editor.Undo();
                Equal(text, editor.Text, "single undo restores original");
                editor.Clear();
                Equal(false, review.Enabled || check.Enabled, "cleared buttons");
            }
        }
    }
}
