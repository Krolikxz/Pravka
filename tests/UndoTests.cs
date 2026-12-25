using System;
using System.Windows.Forms;

namespace Pravka
{
    internal static partial class Tests
    {
        private static void UndoLearning()
        {
            using (var box = new TextBox { Multiline = true, Text = "Он стл " })
            using (var memory = new UndoMemory())
            {
                box.Select(box.TextLength, 0);
                var field = new NativeField(box.Handle);
                var before = field.Read();
                var edit = Edit.Difference(before.Text, "Он стал ");
                Equal(true, field.Replace(before, edit), "preview auto edit");
                var accepted = field.Read();
                string pair = memory.Pair(before.Text, accepted.Text);
                memory.Confirmed(before, accepted, pair, 500);
                bool undo = false;
                box.KeyPress += (sender, e) => { if (e.KeyChar == '\u001a') undo = true; };
                IntPtr ignored;
                Native.SendMessageTimeout(box.Handle, 0x102, new IntPtr(0x1a), IntPtr.Zero, 2, 200, out ignored);
                Equal(true, undo, "preview receives Ctrl+Z");
                Equal(before.Text, box.Text, "native undo restores original text");
                Equal(true, memory.Observe(field.ReadPreviewUndo(), 600), "preview undo detected");
                Equal(true, memory.Skips(pair), "preview learns from native undo");
                Equal(false, memory.Skips(memory.Pair("Сел на стл ", "Сел на стул ")), "another rule still applies");
            }
            using (var memory = new UndoMemory())
            {
                var before = new Snapshot("Он стл ", true, 7, "native");
                var after = new Snapshot("Он стал ", true, 8, "native");
                string pair = memory.Pair(before.Text, after.Text);
                Equal(true, pair != null, "word edit has a key");
                Equal(true, memory.Pair("Rjhf,km ", "Корабль ") != null, "punctuation key inside a layout word");
                Equal(null, memory.Pair("привет ", "Привет "), "case alone");
                Equal(null, memory.Pair("Привет как ", "Привет, как "), "comma alone");
                Equal(null, memory.Pair("На самомделе ", "На самом деле "), "phrase edit");
                Equal(null, memory.Pair("превет  ", "Привет. "), "multiple corrections");
                Equal(false, memory.Observe(before, 12), "no confirmation");
                memory.Confirmed(before, after, pair, 20);
                Equal(true, memory.Observe(after, 30), "ignore own notification");
                Equal(false, memory.Skips(pair), "confirmation alone does not teach");
                Equal(false, memory.Observe(new Snapshot("Он сел ", true, 7, "native"), 40), "same length");
                Equal(false, memory.Observe(before, 50), "other change breaks sequence");
                memory.Confirmed(before, after, pair, 60);
                Equal(false, memory.Observe(new Snapshot(before.Text, true, 7, "other"), 70), "other field");
                memory.Confirmed(before, after, pair, 80);
                Equal(false, memory.Observe(new Snapshot(before.Text, true, 42, "native"), 90), "other position");
                memory.Confirmed(before, after, pair, 100);
                Equal(false, memory.Observe(null, 110), "unsupported field or selection");
                Equal(false, memory.Skips(pair), "never learn ambiguous edits");
                memory.Confirmed(before, after, pair, 120);
                Equal(true, memory.Observe(before, 5121), "respect slow undo");
                Equal(false, memory.Skips(pair), "slow undo only applies once");
                memory.Confirmed(before, after, null, 5200);
                Equal(true, memory.Observe(before, 5300), "undo while learning disabled");
                Equal(false, memory.Skips(pair), "learning disabled");
                memory.Confirmed(before, after, pair, 5400);
                Equal(true, memory.Observe(new Snapshot("Он стл\u00a0", true, 7, "native"), 5500), "undo");
                Equal(true, memory.Observe(before, 5600), "repeated undo event");
                memory.ForgetLast();
                Equal(true, memory.Skips(memory.Pair("ОН СТЛ!", "ОН СТАЛ!")), "same word pair");
                Equal("Он стл ", memory.PreserveWord("Он стл ", "Он стал "), "respect cancelled pair");
                Equal("Он стл. ", memory.PreserveWord("Он стл  ", engine.Apply("Он стл  ", defaults, false, true)),
                    "still add a period on double space");
                Equal("Он стал ", memory.PreserveWord("Он стаал ", "Он стал "), "allow another source");
                Equal("Сел на стул ", memory.PreserveWord("Сел на стл ", "Сел на стул "), "allow another target");
                Equal(false, memory.Skips(memory.Pair("Сел на стл ", "Сел на стул ")), "different result");
                Equal(false, memory.Skips(memory.Pair("Он стаал ", "Он стал ")), "different source");
                Full("он стл", "Он стал.");
                memory.Clear();
                Equal(false, memory.Skips(pair), "forget cancelled replacements");

                string prefix = new string('я', Snapshot.Limit - 7);
                var one = new Snapshot(prefix + "превет ", false, Snapshot.Limit, "uia");
                var two = new Snapshot(prefix + "привет ", false, Snapshot.Limit, "uia");
                memory.Confirmed(one, two, memory.Pair(one.Text, two.Text), 5900);
                Equal(false, memory.Observe(new Snapshot(prefix + "спсибо ", false, Snapshot.Limit, "uia"), 6000),
                    "UIA truncated window at same position");
                for (int i = 0; i < 33; i++)
                {
                    string input = "слово" + (i == 32 ? 'ё' : (char)('а' + i)) + " ";
                    var source = new Snapshot(input, true, input.Length, "native");
                    var target = new Snapshot("слово ", true, 6, "native");
                    memory.Confirmed(source, target, memory.Pair(input, target.Text), i * 100);
                    memory.Observe(source, i * 100 + 80);
                }
                Equal(false, memory.Skips(memory.Pair("словоа ", "слово ")), "evict oldest");
                Equal(true, memory.Skips(memory.Pair("словоя ", "слово ")), "keep recent");
            }
        }
    }
}
