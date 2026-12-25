// Optional, offline conversion of the pinned pymorphy3-dicts-ru data wheel.
// Only data files are read. See src/Morphology/NOTICE.txt for provenance.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

internal sealed class BuildMorphology
{
    private const string Digest = "718bac64c73c10c16073a199402657283d9b64c04188b694f6d3e9b0d85440f4";
    private readonly uint[] units;
    private readonly byte[] guide;
    private readonly Dictionary<int, int> offsets = new Dictionary<int, int>();
    private readonly MemoryStream graph = new MemoryStream();
    private readonly BinaryWriter writer;
    private readonly char[] payload = new char[12];

    private BuildMorphology(ZipArchive zip)
    {
        writer = new BinaryWriter(graph);
        using (var input = new BinaryReader(Open(zip, "words.dawg")))
        {
            int count = input.ReadInt32();
            units = new uint[count];
            Buffer.BlockCopy(input.ReadBytes(count * 4), 0, units, 0, count * 4);
            if (input.ReadInt32() != count) throw new InvalidDataException("DAWG guide");
            guide = input.ReadBytes(count * 2);
        }
    }

    private static Stream Open(ZipArchive zip, string name)
    {
        return zip.GetEntry("pymorphy3_dicts_ru/data/" + name).Open();
    }

    // The source is a Darts double array. Edges with the same base share
    // the same suffix graph. Its guide lists child/sibling byte labels.
    private int EdgeBase(int node)
    {
        uint unit = units[node];
        int offset = (int)(unit >> 10);
        return node ^ ((unit & 512) == 0 ? offset : offset << 8);
    }

    // After 0x01 a RecordDAWG key encodes two big-endian unsigned shorts.
    private int WriteForms(int node, int depth)
    {
        if ((units[node] & 256) != 0)
        {
            byte[] data = Convert.FromBase64CharArray(payload, 0, depth);
            if (data.Length != 4) throw new InvalidDataException("Record size");
            writer.Write((ushort)(data[0] * 256 + data[1]));
            writer.Write((ushort)(data[2] * 256 + data[3]));
            return 1;
        }
        int result = 0;
        for (int c = guide[node * 2]; c != 0; )
        {
            int child = EdgeBase(node) ^ c;
            payload[depth] = (char)c;
            result += WriteForms(child, depth + 1);
            c = guide[child * 2 + 1];
        }
        return result;
    }

    // A runtime node is [edge count, form count], then (UTF-8 byte, child
    // offset) edges and (paradigm, form) pairs. No base64 or guide at runtime.
    private int ConvertNode(int node)
    {
        int start, edgeBase = EdgeBase(node);
        if (offsets.TryGetValue(edgeBase, out start)) return start;
        start = (int)graph.Position;
        offsets.Add(edgeBase, start);
        int edges = 0, forms = 0, records = -1;
        for (int c = guide[node * 2]; c != 0; )
        {
            int child = edgeBase ^ c;
            if (c == 1) records = child;
            else edges++;
            c = guide[child * 2 + 1];
        }
        graph.Position += 2 + 5 * edges;
        if (records != -1) forms = WriteForms(records, 0);
        long end = graph.Position;
        graph.Position = start;
        writer.Write(checked((byte)edges));
        writer.Write(checked((byte)forms));
        int i = 0;
        for (int c = guide[node * 2]; c != 0; )
        {
            int child = edgeBase ^ c;
            if (c != 1)
            {
                graph.Position = end;
                int target = ConvertNode(child);
                end = graph.Position;
                graph.Position = start + 2 + 5 * i++;
                writer.Write((byte)c);
                writer.Write(target);
            }
            c = guide[child * 2 + 1];
        }
        graph.Position = end;
        return start;
    }

    private int CountRecords(int node, Dictionary<int, int> counts)
    {
        int count;
        if (counts.TryGetValue(node, out count)) return count;
        byte[] bytes = graph.GetBuffer();
        count = bytes[node + 1];
        for (int i = 0; i < bytes[node]; i++)
            count += CountRecords(BitConverter.ToInt32(bytes, node + 3 + 5 * i), counts);
        counts.Add(node, count);
        return count;
    }

    private static void WriteStrings(ZipArchive zip, string name, BinaryWriter output)
    {
        using (var reader = new StreamReader(Open(zip, name)))
        {
            string[] values = new JavaScriptSerializer().Deserialize<string[]>(reader.ReadToEnd());
            output.Write(values.Length);
            foreach (string value in values) output.Write(value);
        }
    }

    public static void Main(string[] args)
    {
        if (args.Length != 2) throw new ArgumentException("BuildMorphology <wheel> <output.gz>");
        using (var file = File.OpenRead(args[0]))
        using (var hash = SHA256.Create())
        {
            string digest = BitConverter.ToString(hash.ComputeHash(file)).Replace("-", "").ToLowerInvariant();
            if (digest != Digest) throw new InvalidDataException("Unexpected dictionary checksum");
            file.Position = 0;
            using (var zip = new ZipArchive(file, ZipArchiveMode.Read))
            {
                var index = new BuildMorphology(zip);
                index.ConvertNode(0);
                int count = index.CountRecords(0, new Dictionary<int, int>());
                Console.WriteLine("Records: {0}, nodes: {1}, graph bytes: {2}", count, index.offsets.Count, index.graph.Length);
                if (count != 5140211) throw new InvalidDataException("Record count differs from meta.json");
                using (var stream = File.Create(args[1]))
                using (var gzip = new GZipStream(stream, CompressionLevel.Optimal))
                using (var output = new BinaryWriter(gzip, Encoding.UTF8))
                {
                    output.Write("Pravka-Morph-1");
                    WriteStrings(zip, "gramtab-opencorpora-int.json", output);
                    WriteStrings(zip, "suffixes.json", output);
                    using (var paradigms = Open(zip, "paradigms.array")) paradigms.CopyTo(gzip);
                    output.Write((int)index.graph.Length);
                    index.graph.WriteTo(gzip);
                }
            }
        }
    }
}
