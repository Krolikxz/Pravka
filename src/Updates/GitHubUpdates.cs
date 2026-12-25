using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Pravka
{
    // Public stable releases only. Never send editor text, settings or credentials.
    internal sealed class Release
    {
        internal const string Releases = "https://github.com/Krolikxz/Pravka/releases";
        internal const int ArchiveLimit = 8 * 1024 * 1024;
        internal const int ProgramLimit = 16 * 1024 * 1024;
        internal readonly string Number;
        internal readonly Version Version;
        internal string Archive { get { return "Pravka-" + Number + ".zip"; } }
        internal string Page { get { return Releases + "/tag/v" + Number; } }

        private Release(string number, Version version)
        {
            Number = number;
            Version = version;
        }

        internal static Release ParseLocation(string location)
        {
            const string prefix = Releases + "/tag/v";
            if (location == null || !location.StartsWith(prefix, StringComparison.Ordinal))
                throw new InvalidDataException();
            string number = location.Substring(prefix.Length);
            Version v;
            if (!Regex.IsMatch(number, @"\A[0-9]{1,5}\.[0-9]{1,5}(?:\.[0-9]{1,5})?\z") ||
                !Version.TryParse(number, out v) || number != v.ToString() ||
                v.Major > 65534 || v.Minor > 65534 || v.Build > 65534) throw new InvalidDataException();
            return new Release(number, new Version(v.Major, v.Minor, Math.Max(v.Build, 0), 0));
        }

        internal static bool AssetHost(Uri uri)
        {
            return uri != null && uri.IsAbsoluteUri && uri.Scheme == Uri.UriSchemeHttps &&
                uri.IsDefaultPort && uri.UserInfo.Length == 0 &&
                (uri.Host == "release-assets.githubusercontent.com" ||
                 uri.Host == "objects.githubusercontent.com" || uri.Host == "github.com");
        }

        private static HttpWebResponse Request(Uri address, string method)
        {
            if (!AssetHost(address)) throw new InvalidDataException();
            var request = (HttpWebRequest)WebRequest.Create(address);
            request.UserAgent = "Pravka-Updater";
            request.AllowAutoRedirect = false;
            request.Method = method;
            request.Timeout = 15000;
            request.ReadWriteTimeout = 15000;
            request.CachePolicy = new System.Net.Cache.RequestCachePolicy(
                System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
            try { return (HttpWebResponse)request.GetResponse(); }
            catch (WebException e)
            {
                if (e.Response != null) e.Response.Dispose();
                throw;
            }
        }

        internal static Release Latest()
        {
            using (var response = Request(new Uri(Releases + "/latest"), "HEAD"))
            {
                if ((int)response.StatusCode != 302 && (int)response.StatusCode != 301)
                    throw new InvalidDataException();
                return ParseLocation(response.Headers["Location"]);
            }
        }

        private byte[] Download(string file, int maximum)
        {
            var uri = new Uri(Releases + "/download/v" + Number + "/" + file);
            for (int attempt = 0; attempt < 4; attempt++)
            {
                using (var response = Request(uri, "GET"))
                {
                    if (response.StatusCode == HttpStatusCode.OK)
                    {
                        if (response.ContentLength > maximum) throw new InvalidDataException();
                        using (Stream input = response.GetResponseStream())
                            return ReadLimited(input, maximum);
                    }
                    int status = (int)response.StatusCode;
                    if ((status != 301 && status != 302 && status != 303 && status != 307 && status != 308) ||
                        !Uri.TryCreate(response.Headers["Location"], UriKind.Absolute, out uri))
                        throw new InvalidDataException();
                }
            }
            throw new InvalidDataException();
        }

        internal static byte[] ReadLimited(Stream input, int maximum)
        {
            var elapsed = Stopwatch.StartNew();
            using (var output = new MemoryStream())
            {
                var buffer = new byte[16384];
                int read;
                while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                {
                    if (elapsed.ElapsedMilliseconds > 60000) throw new WebException("Timeout");
                    if (output.Length + read > maximum) throw new InvalidDataException();
                    output.Write(buffer, 0, read);
                }
                if (output.Length == 0) throw new InvalidDataException();
                return output.ToArray();
            }
        }

        internal static string Hash(byte[] bytes)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }

        internal byte[] Fetch()
        {
            var sums = Encoding.UTF8.GetString(Download("SHA256SUMS.txt", 16384));
            return VerifyPackage(sums, Download(Archive, ArchiveLimit));
        }

        internal byte[] VerifyPackage(string sums, byte[] zip)
        {
            if (zip.Length > ArchiveLimit) throw new InvalidDataException();
            string expected = null;
            foreach (string line in sums.TrimStart('\ufeff').Split('\n'))
            {
                var match = Regex.Match(line.TrimEnd('\r'), @"\A([a-fA-F0-9]{64})[ \t]+\*?(.+)\z");
                if (!match.Success || match.Groups[2].Value != Archive) continue;
                if (expected != null) throw new InvalidDataException();
                expected = match.Groups[1].Value;
            }
            if (!String.Equals(expected, Hash(zip), StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException();

            // Never use a path supplied by the ZIP when writing to disk.
            using (var archive = new ZipArchive(new MemoryStream(zip, false), ZipArchiveMode.Read))
            {
                if (archive.Entries.Count != 1) throw new InvalidDataException();
                var entry = archive.Entries[0];
                if (entry.FullName != "Pravka.exe" || entry.Length <= 0 || entry.Length > ProgramLimit)
                    throw new InvalidDataException();
                using (var stream = entry.Open())
                {
                    byte[] program = ReadLimited(stream, ProgramLimit);
                    if (program.Length != entry.Length) throw new InvalidDataException();
                    return program;
                }
            }
        }
    }
}
