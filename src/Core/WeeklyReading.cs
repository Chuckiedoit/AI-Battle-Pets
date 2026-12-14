using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using System.Threading.Tasks;
using Json = System.Collections.Generic.Dictionary<string,object>;

namespace BattlePets
{
    internal sealed class WeeklyReading
    {
        internal int Used;
        internal DateTime FileTime;
        internal bool NoReset;
        internal long Reset;
        internal bool Valid
        {
            get
            {
                long seconds = Reset - DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                if (FileTime != default(DateTime) && !WeeklyFiles.Fresh(FileTime)) return false;
                if (NoReset) return FileTime != default(DateTime) && Used >= 0 && Used <= 100;
                return Used >= 0 && Used <= 100 && seconds > 0 && seconds <= 604800;
            }
        }

        internal static WeeklyReading Parse(Json result)
        {
            var groups = result.Child("rateLimitsByLimitId");
            var bucket = groups == null ? result.Child("rateLimits") : groups.Child("codex");
            if (bucket == null || (bucket.Str("limitId") ?? (groups == null ? "" : "codex")) != "codex") return null;
            WeeklyReading found = null;
            foreach (string name in new[] { "primary", "secondary" })
            {
                var window = bucket.Child(name);
                if (window.CountOf("windowDurationMins") != 10080) continue;
                var used = window.CountOf("usedPercent");
                object time = window.Field("resetsAt");
                if (found != null || !used.HasValue || !(time is int || time is long)) return null;
                found = new WeeklyReading { Used = (int)used, Reset = Convert.ToInt64(time) };
                if (!found.Valid) return null;
            }
            return found;
        }
    }

    // Never search PATH, run a shell or read Codex credentials. Only an explicit
    // refresh can launch the signed Windows client from its installed location.
    internal static class CodexUsage
    {
        [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
        struct FileInfoTrust
        {
            public int Size;
            public string Path;
            public IntPtr Handle, Subject;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct TrustData
        {
            public int Size;
            public IntPtr Policy, Client;
            public uint UI, Revocation, Choice;
            public IntPtr File;
            public uint Action;
            public IntPtr State, Url;
            public uint Flags, Context;
            public IntPtr SignatureSettings;
        }
        [DllImport("wintrust.dll", ExactSpelling=true)]
        static extern int WinVerifyTrust(IntPtr window, ref Guid action, ref TrustData data);

        internal static bool Trusted(string path)
        {
            var fi = new FileInfoTrust { Size = Marshal.SizeOf(typeof(FileInfoTrust)), Path = path };
            IntPtr ptr = Marshal.AllocHGlobal(fi.Size);
            Marshal.StructureToPtr(fi, ptr, false);
            try
            {
                var request = new TrustData { Size = Marshal.SizeOf(typeof(TrustData)), UI = 2,
                    Choice = 1, File = ptr, Flags = 0x1000 };
                Guid policy = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
                if (WinVerifyTrust(new IntPtr(-1), ref policy, ref request) != 0) return false;
                using (var cert = X509Certificate.CreateFromSignedFile(path))
                using (var signer = new X509Certificate2(cert))
                    return signer.GetNameInfo(X509NameType.SimpleName, false) == "OpenAI OpCo, LLC";
            }
            finally
            {
                Marshal.DestroyStructure(ptr, typeof(FileInfoTrust));
                Marshal.FreeHGlobal(ptr);
            }
        }

        static Json Read(Process process, int id)
        {
            var parser = ProviderJson.Serializer();
            for (int i = 0; i < 40; i++)
            {
                var line = process.StandardOutput.ReadLine();
                if (line == null || line.Length > 1048576) break;
                var message = parser.DeserializeObject(line) as Json;
                if (message.CountOf("id") == id && message.Field("method") == null)
                    return message.Child("result");
            }
            return null;
        }

        internal static Task<WeeklyReading> Fetch(CancellationToken token)
        {
            return Task.Run(delegate {
                var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    @"OpenAI\Codex\bin");
                if (!Directory.Exists(root)) return null;
                var file = Directory.GetDirectories(root).Select(dir => Path.Combine(dir, "codex.exe"))
                    .Where(File.Exists).OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
                if (file == null) return null;
                using (var locked = File.Open(file, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    if (!Trusted(file)) return null;
                    token.ThrowIfCancellationRequested();
                    var start = new ProcessStartInfo(file, "app-server --listen stdio:// -c analytics.enabled=false") {
                        UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = root,
                        RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true
                    };
                    start.EnvironmentVariables.Remove("OPENAI_API_KEY");
                    start.EnvironmentVariables.Remove("CODEX_API_KEY");
                    using (var process = Process.Start(start))
                    using (var deadline = CancellationTokenSource.CreateLinkedTokenSource(token))
                    using (deadline.Token.Register(delegate { try { process.Kill(); } catch { } }))
                    {
                        deadline.CancelAfter(20000);
                        try
                        {
                            process.BeginErrorReadLine();
                            process.StandardInput.WriteLine(@"{""id"":1,""method"":""initialize"",""params"":{""clientInfo"":{""name"":""ai_battle_pets"",""title"":""AI Battle Pets"",""version"":""0.3.0""}}}");
                            if (Read(process, 1) == null) return null;
                            process.StandardInput.WriteLine(@"{""method"":""initialized""}");
                            process.StandardInput.WriteLine(@"{""id"":2,""method"":""account/rateLimits/read""}");
                            return WeeklyReading.Parse(Read(process, 2));
                        }
                        finally
                        {
                            process.StandardInput.Close();
                            if (!process.WaitForExit(1000)) deadline.Cancel();
                        }
                    }
                }
            }, token);
        }
    }
}
