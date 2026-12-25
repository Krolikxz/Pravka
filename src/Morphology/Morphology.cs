using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace Pravka
{
    // Keep alternative readings separate: e.g. the noun and verb «стали»
    // must not share case, number, tense or agreement features.
    internal sealed class MorphReading
    {
        internal readonly string Form, Lemma, Tag;
        internal readonly ushort Paradigm, Row;
        private readonly string[] features;
        internal string PartOfSpeech { get { return features[0]; } }
        internal bool Has(string grammeme) { return Array.IndexOf(features, grammeme) >= 0; }
        internal HashSet<string> CopyFeatures() { return new HashSet<string>(features, StringComparer.Ordinal); }
        internal bool Standard { get { return !Has("Erro") && !Has("Dist") && !Has("Hypo"); } }
        internal bool Proper
        {
            get { return Has("Name") || Has("Surn") || Has("Patr") || Has("Geox") || Has("Orgn") || Has("Trad"); }
        }

        internal MorphReading(string form, string lemma, string tag, string[] grammemes, ushort paradigm, ushort row)
        {
            Form = form;
            Lemma = lemma;
            Tag = tag;
            features = grammemes;
            Paradigm = paradigm;
            Row = row;
        }
    }

    // One immutable dictionary for the live worker and manual checker.
    // No persistent cache of words supplied by the editor.
    internal sealed class Morphology
    {
        private static readonly MorphReading[] Unknown = new MorphReading[0];
        private static readonly string[] Prefixes = { "", "по", "наи" };
        private static readonly Lazy<Morphology> Shared = new Lazy<Morphology>(Load);
        private readonly string[] tags, suffixes;
        private readonly string[][] features;
        private readonly ushort[][] paradigms;
        private readonly byte[] graph;

        internal static bool Available { get { return Shared.Value != null; } }

        private static Morphology Load()
        {
            try
            {
                using (var resource = typeof(Morphology).Assembly.GetManifestResourceStream("ru.bin.gz"))
                {
                    if (resource == null) return null;
                    using (var gzip = new GZipStream(resource, CompressionMode.Decompress))
                    using (var reader = new BinaryReader(new BufferedStream(gzip, 65536), Encoding.UTF8))
                        return new Morphology(reader);
                }
            }
            catch (InvalidDataException) { return null; }
            catch (IOException) { return null; }
            catch (FormatException) { return null; }
        }

        private static string[] Strings(BinaryReader reader)
        {
            int count = reader.ReadInt32();
            if (count < 1 || count > 65535) throw new InvalidDataException();
            var strings = new string[count];
            for (int i = 0; i < count; i++) strings[i] = reader.ReadString();
            return strings;
        }

        private Morphology(BinaryReader reader)
        {
            if (reader.ReadString() != "Pravka-Morph-1") throw new InvalidDataException();
            tags = Strings(reader);
            features = new string[tags.Length][];
            for (int i = 0; i < tags.Length; i++) features[i] = tags[i].Split(',', ' ');
            suffixes = Strings(reader);
            paradigms = new ushort[reader.ReadUInt16()][];
            for (int i = 0; i < paradigms.Length; i++)
            {
                int size = reader.ReadUInt16();
                if (size == 0 || size % 3 != 0) throw new InvalidDataException();
                var forms = new ushort[size];
                for (int j = 0; j < size; j++) forms[j] = reader.ReadUInt16();
                paradigms[i] = forms;
            }
            int length = reader.ReadInt32();
            if (length < 2 || length > 16 * 1024 * 1024) throw new InvalidDataException();
            graph = reader.ReadBytes(length);
            if (graph.Length != length || reader.BaseStream.ReadByte() != -1) throw new InvalidDataException();
        }

        private int Next(int node, byte label)
        {
            int end = node + 2 + graph[node] * 5;
            for (int i = node + 2; i < end; i += 5)
                if (graph[i] == label) return BitConverter.ToInt32(graph, i + 1);
            return -1;
        }

        private void Collect(int node, string form, List<MorphReading> result)
        {
            int first = node + 2 + graph[node] * 5;
            int end = first + graph[node + 1] * 4;
            for (int i = first; i < end; i += 4)
            {
                // Three equal columns: suffix, tag, prefix. Row zero
                // spells the lemma with the same stem as the observed row.
                ushort id = BitConverter.ToUInt16(graph, i), row = BitConverter.ToUInt16(graph, i + 2);
                ushort[] paradigm = paradigms[id];
                int n = paradigm.Length / 3;
                int tag = paradigm[n + row];
                int prefix = Prefixes[paradigm[n * 2 + row]].Length;
                int stem = form.Length - prefix - suffixes[paradigm[row]].Length;
                string lemma = row == 0 ? form :
                    Prefixes[paradigm[n * 2]] + form.Substring(prefix, stem) + suffixes[paradigm[0]];
                result.Add(new MorphReading(form, lemma, tags[tag], features[tag], id, row));
            }
        }

        private static readonly string[] Cases = { "nomn", "gent", "datv", "accs", "ablt", "loct", "voct", "gen2", "loc2" };
        private static readonly string[] Numbers = { "sing", "plur" };
        private static readonly string[] Genders = { "masc", "femn", "neut" };
        private static readonly string[] Persons = { "1per", "2per", "3per" };
        private static readonly string[] Animacy = { "anim", "inan" };

        // Keep the entire tag, including tense, mood, aspect and degree.
        // Only the requested agreement features may change within this lexeme.
        internal static string Inflect(MorphReading source, params string[] required)
        {
            if (source == null || !source.Standard || source.Has("Arch") || required == null || !Available) return null;
            bool modifier = source.Has("ADJF") || source.Has("PRTF");
            bool variableGender = modifier || source.Has("ADJS") || source.Has("PRTS") || source.Has("VERB");
            var target = source.CopyFeatures();
            foreach (string code in required)
            {
                if (target.Contains(code)) continue;
                if (Array.IndexOf(Cases, code) >= 0) target.ExceptWith(Cases);
                else if (Array.IndexOf(Numbers, code) >= 0) target.ExceptWith(Numbers);
                else if (variableGender && Array.IndexOf(Genders, code) >= 0) target.ExceptWith(Genders);
                else if (source.Has("VERB") && Array.IndexOf(Persons, code) >= 0) target.ExceptWith(Persons);
                else if (modifier && Array.IndexOf(Animacy, code) >= 0) target.ExceptWith(Animacy);
                else return null;
                target.Add(code);
            }
            // Adjectives and past verbs lose gender in the plural. Adjectives
            // mark animacy only in masculine singular and plural accusatives.
            if (variableGender && target.Contains("plur")) target.ExceptWith(Genders);
            if (modifier && (!target.Contains("accs") || !(target.Contains("masc") || target.Contains("plur"))))
                target.ExceptWith(Animacy);
            if (!target.IsSupersetOf(required)) return null;
            return UniqueForm(source, f => f.Length == target.Count && target.IsSupersetOf(f));
        }

        // Generate only an unambiguous third-person form from this lexeme,
        // including stem changes (вернуться → вернётся / вернутся).
        internal static string ThirdPerson(MorphReading verb, bool plural)
        {
            if (verb == null || !verb.Has("INFN") || !verb.Standard || !Available) return null;
            return UniqueForm(verb, f => f[0] == "VERB" && Array.IndexOf(f, "3per") >= 0 &&
                Array.IndexOf(f, "indc") >= 0 && Array.IndexOf(f, plural ? "plur" : "sing") >= 0 &&
                Array.IndexOf(f, "Erro") < 0 && Array.IndexOf(f, "Dist") < 0 &&
                Array.IndexOf(f, "Hypo") < 0 && Array.IndexOf(f, "Arch") < 0);
        }

        private static string UniqueForm(MorphReading source, Predicate<string[]> matches)
        {
            var data = Shared.Value;
            ushort[] p = data.paradigms[source.Paradigm];
            int n = p.Length / 3, start = Prefixes[p[n * 2 + source.Row]].Length;
            string stem = source.Form.Substring(start, source.Form.Length - start - data.suffixes[p[source.Row]].Length);
            string unique = null;
            for (int i = 0; i < n; i++)
            {
                if (!matches(data.features[p[i + n]])) continue;
                string form = Prefixes[p[i + n * 2]] + stem + data.suffixes[p[i]];
                if (unique != null && unique != form) return null;
                unique = form;
            }
            return unique;
        }

        private void Lookup(int node, int pos, string word, List<MorphReading> result)
        {
            for (int i = pos; i < word.Length; i++)
            {
                char c = word[i];
                // The dictionary uses UTF-8. Branch only along existing ё edges
                // and only when е was typed. An explicit ё is never discarded.
                if (c == 'е')
                {
                    int yo = Next(node, 0xd1);
                    if (yo >= 0) yo = Next(yo, 0x91);
                    if (yo >= 0) Lookup(yo, i + 1, word.Remove(i, 1).Insert(i, "ё"), result);
                }
                if (c < 128) node = Next(node, (byte)c);
                else
                {
                    if (c > 0x7ff) return;
                    node = Next(node, (byte)(0xc0 | (c >> 6)));
                    if (node >= 0) node = Next(node, (byte)(0x80 | (c & 63)));
                }
                if (node < 0) return;
            }
            Collect(node, word, result);
        }

        internal static MorphReading[] Analyze(string word)
        {
            if (String.IsNullOrEmpty(word) || word.Length > 64 || !Available) return Unknown;
            var result = new List<MorphReading>();
            Shared.Value.Lookup(0, 0, word.ToLowerInvariant(), result);
            return result.Count == 0 ? Unknown : result.ToArray();
        }
    }
}
