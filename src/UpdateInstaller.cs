using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;

namespace Pravka
{
    internal static class UpdateInstaller
    {
        private const string EventPrefix = @"Local\Pravka.Update.";

        internal static void VerifyProgram(string file, Release release)
        {
            AssemblyName name = AssemblyName.GetAssemblyName(file);
            if (name.Name != "Pravka" || name.Version != release.Version)
                throw new InvalidDataException();
        }

        // Stage in the same directory so Windows can replace the file in one
        // operation. A failed download never touches the installed program.
        internal static void Install(string path, Version installed, Release release, byte[] program,
            Func<string, bool> start)
        {
            if (release.Version <= installed || program.Length == 0 || program.Length > Release.ProgramLimit)
                throw new InvalidDataException();
            string id = Guid.NewGuid().ToString("N");
            string next = path + "." + id + ".tmp";
            string backup = path + ".v" + installed.ToString(installed.Build > 0 ? 3 : 2) + ".bak";
            if (File.Exists(backup)) backup = path + "." + id + ".bak";
            var output = new FileStream(next, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            try
            {
                using (output)
                {
                    output.Write(program, 0, program.Length);
                    output.Flush(true);
                }
                VerifyProgram(next, release);
                if (AssemblyName.GetAssemblyName(path).Version != installed)
                    throw new IOException("Installed version changed.");
                File.Replace(next, path, backup);
                try
                {
                    using (var source = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                    {
                        if (Release.Hash(Release.ReadLimited(source, Release.ProgramLimit)) != Release.Hash(program))
                            throw new InvalidDataException();
                        if (!start(path)) throw new IOException("Startup failed.");
                    }
                }
                catch
                {
                    File.Replace(backup, path, null);
                    throw;
                }
            }
            finally
            {
                if (File.Exists(next)) File.Delete(next);
            }
        }

        // Both processes must agree to hand over the tray. A slow child exits
        // if its parent has already timed out and restored the old executable.
        internal static bool Start(string path, bool paused)
        {
            string key = Guid.NewGuid().ToString("N");
            using (var ready = new EventWaitHandle(false, EventResetMode.ManualReset, EventPrefix + key))
            using (var accept = new EventWaitHandle(false, EventResetMode.ManualReset, EventPrefix + key + ".ok"))
            using (var child = Process.Start(new ProcessStartInfo(path, "--updated " + key + (paused ? " --paused" : ""))
                { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(path) }))
            {
                var timer = Stopwatch.StartNew();
                while (timer.ElapsedMilliseconds < 15000)
                {
                    if (child == null || child.HasExited) return false;
                    if (ready.WaitOne(100)) return accept.Set();
                }
                return false;
            }
        }

        internal static void Restart(string key, EventWaitHandle signal, bool paused)
        {
            Guid unused;
            if (!Guid.TryParseExact(key, "N", out unused)) return;
            try
            {
                using (var ready = EventWaitHandle.OpenExisting(EventPrefix + key))
                using (var accept = EventWaitHandle.OpenExisting(EventPrefix + key + ".ok"))
                using (var app = new Tray(signal, false, paused))
                {
                    // Create the main form before reporting successful startup.
                    app.Open();
                    ready.Set();
                    if (!accept.WaitOne(20000)) return;
                    System.Windows.Forms.Application.Run(app);
                }
            }
            catch (WaitHandleCannotBeOpenedException) { } // The parent already rolled back.
        }
    }
}
