using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Pravka
{
    // Owned by the live worker. Keep only keyed fingerprints, never field text
    // or a list of typed words. Each run has a new in-memory key.
    internal sealed class UndoMemory : IDisposable
    {
        private const int Capacity = 32, LearnWindow = 5000;
        // Punctuation keys inside a Latin token can be letters, as in Rjhf,km.
        private static readonly Regex LastWord = new Regex(
            @"(?:[а-яёА-ЯЁ]+|[a-zA-Z][a-zA-Z.,;:'""\[\]{}<>]*[a-zA-Z])(?=[ .,!?…;:\u00a0]+\z)");
        private readonly HMACSHA256 hash = new HMACSHA256();
        private readonly Queue<string> ignored = new Queue<string>();
        private string before, after, replacement;
        private int applied;

        private string Fingerprint(string value)
        {
            return Convert.ToBase64String(hash.ComputeHash(Encoding.UTF8.GetBytes(value)));
        }

        internal string ContextStamp(string text, int start, int count)
        {
            // Providers can report a space as NBSP and normalize it on the
            // next keystroke. This stamp is only for vetoing corrections.
            return Fingerprint("context|" + text.Substring(start, count).Replace('\u00a0', ' '));
        }

        private string Stamp(Snapshot snapshot)
        {
            return Fingerprint(snapshot.Identity + "|" + snapshot.Position + "|" + snapshot.AtStart + "|" +
                snapshot.Text.Replace('\u00a0', ' '));
        }

        private string WordKey(Match a, Match b)
        {
            if (!a.Success || !b.Success || String.Equals(a.Value, b.Value, StringComparison.OrdinalIgnoreCase))
                return null;
            return Fingerprint(a.Value.ToLowerInvariant() + ">" + b.Value.ToLowerInvariant());
        }

        // Only learn an isolated word change. A comma, capital, changed phrase
        // or a second change in the same edit must not disable another rule.
        internal string Pair(string original, string corrected)
        {
            Match a = LastWord.Match(original), b = LastWord.Match(corrected);
            if (!a.Success || !b.Success || a.Index != b.Index ||
                String.CompareOrdinal(original, 0, corrected, 0, a.Index) != 0 ||
                original.Substring(a.Index + a.Length) != corrected.Substring(b.Index + b.Length)) return null;
            return WordKey(a, b);
        }

        internal bool Skips(string pair) { return pair != null && ignored.Contains(pair); }

        // A later double space or comma can produce a different overall edit.
        // Keep its punctuation while respecting the rejected word replacement.
        internal string PreserveWord(string original, string corrected)
        {
            if (ignored.Count == 0 || original == corrected) return corrected;
            Match a = LastWord.Match(original), b = LastWord.Match(corrected);
            return Skips(WordKey(a, b)) ? corrected.Remove(b.Index, b.Length).Insert(b.Index, a.Value) : corrected;
        }

        internal void Confirmed(Snapshot original, Snapshot corrected, string pair, int now)
        {
            before = Stamp(original);
            after = Stamp(corrected);
            replacement = pair;
            applied = now;
        }

        // Ignore duplicate notifications on either side of the edit, even
        // when learning is disabled. A different change ends the undo window.
        internal bool Observe(Snapshot current, int now)
        {
            if (before == null) return false;
            string stamp = current == null ? null : Stamp(current);
            if (stamp == after) return true;
            if (stamp != before)
            {
                ForgetLast();
                return false;
            }
            if (replacement != null && unchecked((uint)(now - applied)) <= LearnWindow && !Skips(replacement))
            {
                if (ignored.Count == Capacity) ignored.Dequeue();
                ignored.Enqueue(replacement);
            }
            replacement = null;
            return true;
        }

        internal void ForgetLast() { before = after = replacement = null; }
        internal void Clear() { ForgetLast(); ignored.Clear(); }
        public void Dispose() { Clear(); hash.Dispose(); }
    }
}
