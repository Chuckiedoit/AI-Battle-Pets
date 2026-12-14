using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace BattlePets
{
    internal interface IVault
    {
        string Read(string target);
        void Write(string target, string secret);
        void Remove(string target);
    }

    // A new target is staged on every replacement. A failed file save cannot
    // invalidate the key still referenced by the last committed configuration.
    internal sealed class Credentials
    {
        readonly IVault store;
        public Credentials(IVault vault) { store = vault; }

        public static string Hash(string value)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(value))).Replace("-", "");
        }

        public static string Target(int side, PetConfig pet)
        {
            return "AI-Battle-Pets/" + side + "/" + pet.CredentialId + "/" +
                Hash(pet.Provider + "\n" + pet.Endpoint);
        }

        public static void Check(string secret)
        {
            if (!String.IsNullOrEmpty(secret) && (secret.Length > 1024 || secret.Any(c => c < 33 || c > 126)))
                throw new UserError(L.T("密钥含空格、换行或无效字符，或超过 1024 字符。", "Keys must be at most 1,024 printable ASCII characters without spaces."));
        }

        public string Get(int side, PetConfig pet)
        {
            return pet.CredentialId == null ? "" : store.Read(Target(side, pet));
        }

        public bool Commit(AppConfig old, AppConfig next, string[] secrets, bool[] clear, Action save)
        {
            var staged = new string[2];
            var retired = new string[2];
            for (int i = 0; i < 2; i++)
            {
                Check(secrets[i]);
                var before = old.Pets[i];
                var after = next.Pets[i];
                after.CredentialId = before.CredentialId;
                if (!after.SameService(before) || clear[i] || !String.IsNullOrEmpty(secrets[i]))
                {
                    if (before.CredentialId != null) retired[i] = Target(i, before);
                    after.CredentialId = null;
                }
            }
            try
            {
                for (int i = 0; i < 2; i++)
                {
                    if (String.IsNullOrEmpty(secrets[i]) || clear[i]) continue;
                    next.Pets[i].CredentialId = Guid.NewGuid().ToString("N");
                    string target = Target(i, next.Pets[i]);
                    store.Write(target, secrets[i]);
                    staged[i] = target;
                }
                save();
            }
            catch
            {
                if (!RemoveAll(staged)) throw new UserError(L.T("写入失败。请在 Windows 凭据管理器检查 AI-Battle-Pets 残留项。", "Save failed. Check Windows Credential Manager for leftover AI-Battle-Pets entries."));
                throw;
            }
            return RemoveAll(retired);
        }

        bool RemoveAll(string[] targets)
        {
            bool ok = true;
            foreach (var target in targets)
                if (target != null) try { store.Remove(target); } catch { ok = false; }
            return ok;
        }
    }

    internal sealed class WindowsVault : IVault
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct Credential
        {
            public uint Flags, Type;
            public string TargetName, Comment;
            public System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
            public uint BlobSize;
            public IntPtr Blob;
            public uint Persist, AttributeCount;
            public IntPtr Attributes;
            public string Alias, UserName;
        }
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool CredWrite(ref Credential value, uint flags);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool CredRead(string name, uint type, uint flags, out IntPtr p);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool CredDelete(string name, uint type, uint flags);
        [DllImport("advapi32.dll")] static extern void CredFree(IntPtr p);

        static UserError Failure()
        {
            return new UserError(L.T("Windows 凭据管理器不可用或拒绝访问。请检查当前登录会话。", "Windows Credential Manager unavailable or access denied."));
        }
        public string Read(string target)
        {
            IntPtr p;
            if (!CredRead(target, 1, 0, out p))
            {
                if (Marshal.GetLastWin32Error() == 1168) return "";
                throw Failure();
            }
            try
            {
                var c = (Credential)Marshal.PtrToStructure(p, typeof(Credential));
                if (c.BlobSize % 2 != 0 || c.BlobSize > 2048) throw Failure();
                return Marshal.PtrToStringUni(c.Blob, (int)c.BlobSize / 2) ?? "";
            }
            finally { CredFree(p); }
        }
        public void Write(string target, string secret)
        {
            Credentials.Check(secret);
            var c = new Credential { TargetName = target, Type = 1, Persist = 2, UserName = "AI Battle Pets",
                BlobSize = (uint)secret.Length * 2, Blob = Marshal.StringToCoTaskMemUni(secret) };
            try { if (!CredWrite(ref c, 0)) throw Failure(); }
            finally { Marshal.ZeroFreeCoTaskMemUnicode(c.Blob); }
        }
        public void Remove(string target)
        {
            if (!CredDelete(target, 1, 0) && Marshal.GetLastWin32Error() != 1168) throw Failure();
        }
    }
}
