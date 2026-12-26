using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Reflection.Emit;
using System.Windows.Forms;

namespace Pravka
{
    internal static partial class Tests
    {
        private static void InvalidUpdate(Action action, string test)
        {
            bool refused = false;
            try { action(); }
            catch (InvalidDataException) { refused = true; }
            Equal(true, refused, test);
        }

        private static byte[] Package(string name, bool extra)
        {
            using (var stream = new MemoryStream())
            {
                using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
                {
                    using (var output = zip.CreateEntry(name).Open()) output.WriteByte(42);
                    if (extra) zip.CreateEntry("another.exe");
                }
                return stream.ToArray();
            }
        }

        private static void Updates()
        {
            const string page = Release.Releases + "/tag/";
            var patch = Release.ParseLocation(page + "v1.6.1");
            Equal(new Version(1, 6, 1, 0), patch.Version, "third component is the build");
            Equal("Pravka-1.6.1.zip", patch.Archive, "patch archive");
            Equal(true, Release.ParseLocation(page + "v1.6").Version < patch.Version &&
                patch.Version < Release.ParseLocation(page + "v1.7").Version, "build between feature releases");
            var next = Release.ParseLocation(page + "v1.10");
            Equal(true, next.Version > new Version(1, 9, 0, 0), "numeric version");
            Equal(true, Release.ParseLocation(page + "v1.9.4").Version < next.Version, "patch version");
            Equal(Program.Installed, Release.ParseLocation(page + "v" + Program.Version).Version, "current release");
            Equal(true, new Settings().AutoUpdates, "automatic by default");
            Equal(false, new Settings { AutoUpdates = false }.Copy().AutoUpdates, "disable automatic check");
            foreach (var tag in new[] { "v1", "v2.0-beta", "v1.5/other", "v1.5?url=http", "v2.1.0.5",
                "v0.01", "v65535.0", "v2.2\n" })
                InvalidUpdate(() => Release.ParseLocation(page + tag), "refuse " + tag);
            InvalidUpdate(() => Release.ParseLocation("https://github.com/other/Pravka/releases/tag/v2.0"), "wrong repository");
            InvalidUpdate(() => Release.ParseLocation(null), "missing location");
            Equal(true, Release.AssetHost(new Uri("https://release-assets.githubusercontent.com/download")),
                "GitHub release CDN");
            foreach (var url in new[] { "http://github.com/", "https://github.com.evil.invalid/",
                "https://other.invalid@github.com/", "https://github.com:8080/", "file:///C:/Pravka.exe" })
                Equal(false, Release.AssetHost(new Uri(url)), "refuse asset " + url);
            byte[] zip = Package("Pravka.exe", false);
            var line = Release.Hash(zip) + "  " + next.Archive;
            Equal((byte)42, next.VerifyPackage("\ufeff" + line + "\r\n", zip)[0], "release with checksum");
            InvalidUpdate(() => next.VerifyPackage("", zip), "missing hash");
            InvalidUpdate(() => next.VerifyPackage(line + "\n" + line, zip), "duplicate hash");
            InvalidUpdate(() => next.VerifyPackage(line + ".other", zip), "wrong asset name");
            zip[0] ^= 1;
            InvalidUpdate(() => next.VerifyPackage(line, zip), "archive modified");
            foreach (var invalid in new[] { Package("../Pravka.exe", false), Package("Pravka.exe", true),
                Package("other.exe", false), new byte[] { 1, 2 } })
                InvalidUpdate(() => next.VerifyPackage(Release.Hash(invalid) + "  " + next.Archive, invalid),
                    "archive shape");
            InvalidUpdate(() => Release.ReadLimited(new MemoryStream(new byte[101]), 100), "download limit");
            Equal(100, Release.ReadLimited(new MemoryStream(new byte[100]), 100).Length, "download at limit");

            // Leave room for the installer's GUID suffix on long checkout paths.
            string root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "update-" + Path.GetRandomFileName());
            if (Directory.Exists(root)) throw new IOException("Update test folder already exists.");
            Directory.CreateDirectory(root);
            try
            {
                string target = Path.Combine(root, "Pravka.exe");
                File.Copy(Application.ExecutablePath, target);
                string original = Release.Hash(File.ReadAllBytes(target));
                var fixture = Release.ParseLocation(page + "v99.1");
                var name = new AssemblyName("Pravka") { Version = fixture.Version };
                var assembly = AppDomain.CurrentDomain.DefineDynamicAssembly(name, AssemblyBuilderAccess.Save, root);
                assembly.DefineDynamicModule("Test", "fixture.dll");
                assembly.Save("fixture.dll");
                byte[] program = File.ReadAllBytes(Path.Combine(root, "fixture.dll"));
                InvalidUpdate(() => UpdateInstaller.Install(target, fixture.Version, next, program, _ => true),
                    "no downgrade");
                InvalidUpdate(() => UpdateInstaller.Install(target, fixture.Version, fixture, program, _ => true),
                    "no reinstall");
                InvalidUpdate(() => UpdateInstaller.Install(target, Program.Installed, fixture,
                    File.ReadAllBytes(target), _ => true), "metadata mismatch");
                Equal(original, Release.Hash(File.ReadAllBytes(target)), "invalid version intact");
                bool attempted = false;
                try
                {
                    UpdateInstaller.Install(target, Program.Installed, fixture, program, path =>
                    {
                        attempted = true;
                        Equal(Release.Hash(program), Release.Hash(File.ReadAllBytes(path)), "replacement staged");
                        return false;
                    });
                }
                catch (IOException) { }
                Equal(true, attempted, "startup attempted");
                Equal(original, Release.Hash(File.ReadAllBytes(target)), "failed start rolls back");
                UpdateInstaller.Install(target, Program.Installed, fixture, program, _ => true);
                Equal(Release.Hash(program), Release.Hash(File.ReadAllBytes(target)), "successful install");
                Equal(original, Release.Hash(File.ReadAllBytes(target + ".v" + Program.Version + ".bak")), "backup retained");
                Equal(0, Directory.GetFiles(root, "*.tmp").Length, "no staging files left");
            }
            finally
            {
                foreach (string file in Directory.GetFiles(root)) File.Delete(file);
                Directory.Delete(root);
            }
        }

        // Opt-in public network smoke test. Never runs the downloaded file.
        private static int CheckGitHub()
        {
            var latest = Release.Latest();
            Console.WriteLine("Latest: " + latest.Page);
            var program = latest.Fetch();
            string temp = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                File.WriteAllBytes(temp, program);
                UpdateInstaller.VerifyProgram(temp, latest);
                Console.WriteLine("Verified " + latest.Archive + " and Pravka.exe: " + Release.Hash(program));
            }
            finally { File.Delete(temp); }
            return 0;
        }
    }
}
