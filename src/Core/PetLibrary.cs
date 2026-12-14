using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Media;
using System.Text;
using System.Text.RegularExpressions;

namespace BattlePets
{
    internal sealed class Pack
    {
        public string id { get; set; }
        public string name { get; set; }
        public string author { get; set; }
        public string license { get; set; }
        public string[] idle { get; set; }
        public string[] attack { get; set; }
        public string[] hurt { get; set; }
        public string[] down { get; set; }
        public int fps { get; set; }
        public string sound { get; set; }
    }

    internal sealed class PetArt : IDisposable
    {
        readonly Dictionary<string, Image[]> clips = new Dictionary<string, Image[]>();
        readonly List<Image> frames = new List<Image>();
        readonly int fps;
        readonly MemoryStream audio;
        readonly SoundPlayer player;

        internal PetArt(Pack pack, Func<string, byte[]> read)
        {
            fps = pack.fps;
            try
            {
                foreach (string action in new[] { "idle", "attack", "hurt", "down" })
                {
                    var files = action == "idle" ? pack.idle : action == "attack" ? pack.attack :
                                action == "hurt" ? pack.hurt : pack.down;
                    if (files == null && action != "idle") { clips[action] = clips["idle"]; continue; }
                    if (files == null || files.Length < 1 || files.Length > 12)
                        throw new UserError(L.T("每个动作应包含 1 至 12 帧。", "Each action needs 1–12 frames."));
                    var images = new List<Image>();
                    foreach (var file in files)
                    {
                        PetLibrary.FileName(file, ".png");
                        var image = MediaCheck.Png(read(file));
                        frames.Add(image);
                        if (image.Size != frames[0].Size) throw new UserError(L.T("同一角色的图片尺寸需一致。", "All images must be the same size."));
                        images.Add(image);
                    }
                    clips[action] = images.ToArray();
                }
                if (pack.sound != null)
                {
                    PetLibrary.FileName(pack.sound, ".wav");
                    byte[] bytes = read(pack.sound);
                    MediaCheck.Wave(bytes);
                    audio = new MemoryStream(bytes, false);
                    player = new SoundPlayer(audio);
                    player.Load();
                }
            }
            catch { Dispose(); throw; }
        }

        public Image Frame(string action, double seconds)
        {
            Image[] sequence;
            if (!clips.TryGetValue(action, out sequence)) sequence = clips["idle"];
            int cursor = (int)(Math.Max(0, seconds) * fps);
            int index = action == "idle" ? cursor % sequence.Length : Math.Min(cursor, sequence.Length - 1);
            return sequence[index];
        }

        public void Play()
        {
            if (player == null) return;
            try { player.Play(); } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { }
        }

        public void Dispose()
        {
            if (player != null) player.Dispose();
            if (audio != null) audio.Dispose();
            foreach (var image in frames) image.Dispose();
        }
    }

    internal sealed class PetLibrary
    {
        readonly string bundled, personal;
        public PetLibrary(string installed, string imported)
        {
            bundled = installed;
            personal = imported;
            Directory.CreateDirectory(personal);
        }

        static bool Reserved(string name)
        {
            return Regex.IsMatch(name, @"\A(?:con|nul|aux|prn|com[0-9]|lpt[0-9])\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }
        public static bool IsId(string id)
        {
            return id != null && Regex.IsMatch(id, @"\A[a-z][a-z0-9_-]{0,39}\z") && !Reserved(id);
        }
        internal static void FileName(string name, string suffix)
        {
            if (name == null || !Regex.IsMatch(name, @"\A[A-Za-z0-9_-]{1,48}" + Regex.Escape(suffix) + @"\z")
                || Reserved(Path.GetFileNameWithoutExtension(name)))
                throw new UserError(L.T("素材使用简单文件名，仅支持同目录 PNG 和 WAV。", "Use simple PNG and WAV filenames in one folder."));
        }
        public string[] Ids
        {
            get
            {
                return new[] { bundled, personal }.SelectMany(path => Directory.GetDirectories(path))
                    .Select(p => Path.GetFileName(p)).Where(IsId).Distinct().OrderBy(s => s).ToArray();
            }
        }

        static void LocalDirectory(string path)
        {
            if (!Regex.IsMatch(path, @"\A[A-Za-z]:\\") || new DriveInfo(path.Substring(0, 1)).DriveType == DriveType.Network)
                throw new UserError(L.T("请先将素材包解压到本机目录。", "Extract the pack to a local folder."));
            // Check ancestors first so a nested junction cannot lead a later check off disk.
            var chain = new Stack<DirectoryInfo>();
            for (var info = new DirectoryInfo(path); info != null; info = info.Parent) chain.Push(info);
            foreach (var info in chain)
                if ((info.Attributes & FileAttributes.ReparsePoint) != 0)
                    throw new UserError(L.T("不接受链接目录。", "Linked folders are blocked."));
        }

        static Pack Manifest(string folder)
        {
            LocalDirectory(folder);
            var pack = LocalFile.Read<Pack>(Path.Combine(folder, "pet.json"));
            CheckMetadata(pack);
            return pack;
        }

        static void CheckMetadata(Pack pack)
        {
            if (pack == null || !IsId(pack.id) || String.IsNullOrWhiteSpace(pack.name) || pack.name.Length > 40
                || String.IsNullOrWhiteSpace(pack.author) || String.IsNullOrWhiteSpace(pack.license)
                || pack.author.Length > 200 || pack.license.Length > 250 || pack.fps < 1 || pack.fps > 24)
                throw new UserError(L.T("请检查 pet.json 的 ID、名称、作者、授权声明和帧率。", "Check pack ID, name, author, license and FPS."));
        }

        static byte[] Bytes(string folder, string file)
        {
            return LocalFile.Limited(Path.Combine(folder, file), file.EndsWith(".wav") ? 200000 : 131072);
        }

        public PetArt Load(string id)
        {
            if (!IsId(id)) throw new UserError(L.T("角色素材 ID 无效。", "Invalid pack ID."));
            string folder = Path.Combine(bundled, id);
            if (!Directory.Exists(folder)) folder = Path.Combine(personal, id);
            var pack = Manifest(folder);
            if (id != pack.id) throw new UserError(L.T("素材目录与 ID 不一致。", "Pack ID and folder do not match."));
            return new PetArt(pack, file => Bytes(folder, file));
        }

        public string Import(string path)
        {
            path = Path.GetFullPath(path);
            string folder = Path.GetDirectoryName(path);
            if (!String.Equals(Path.GetFileName(path), "pet.json", StringComparison.OrdinalIgnoreCase))
                throw new UserError(L.T("请选择角色包内的 pet.json。", "Select pet.json in the pack folder."));
            var pack = Manifest(folder);
            return Install(pack, file => Bytes(folder, file));
        }

        // The picker can accept Unicode input names. Only generated ASCII names reach the pack.
        internal static byte[] PickedMedia(string path, string suffix)
        {
            if (String.IsNullOrWhiteSpace(path) || !Regex.IsMatch(path, @"\A[A-Za-z]:\\")
                || path.IndexOf(':', 2) >= 0 || (suffix != ".png" && suffix != ".wav")
                || !String.Equals(Path.GetExtension(path), suffix, StringComparison.OrdinalIgnoreCase)
                || Reserved(Path.GetFileName(path).Split('.')[0].TrimEnd()))
                throw new UserError(L.T("请从本机目录选择 PNG 图片或 WAV 音效。", "Choose local PNG or WAV files."));
            path = Path.GetFullPath(path);
            LocalDirectory(Path.GetDirectoryName(path));
            return LocalFile.Limited(path, suffix == ".wav" ? 200000 : 131072);
        }

        internal static string[] OrderedFrames(string[] paths)
        {
            if (paths == null || paths.Length < 1 || paths.Length > 12)
                throw new UserError(L.T("每个动作请选择 1 至 12 张 PNG 图片。", "Select 1–12 PNGs per action."));
            return paths.OrderBy(p => Path.GetFileName(p), StringComparer.OrdinalIgnoreCase).ToArray();
        }

        static string[] Sequence(Dictionary<string, string> sources, string action, string[] paths)
        {
            if (paths == null && action != "idle") return null;
            var ordered = OrderedFrames(paths);
            var files = new string[ordered.Length];
            for (int i = 0; i < ordered.Length; i++)
            {
                files[i] = action + (i + 1).ToString("D2", System.Globalization.CultureInfo.InvariantCulture) + ".png";
                sources.Add(files[i], ordered[i]);
            }
            return files;
        }

        public string Create(string id, string name, string author, string license, int fps,
            string[][] frames, string sound)
        {
            if (frames == null || frames.Length != 4 || frames[0] == null)
                throw new UserError(L.T("请至少选择一张待机图片。", "Select at least one idle image."));
            var sources = new Dictionary<string, string>();
            var pack = new Pack {
                id = id, name = name, author = author, license = license, fps = fps,
                idle = Sequence(sources, "idle", frames[0]), attack = Sequence(sources, "attack", frames[1]),
                hurt = Sequence(sources, "hurt", frames[2]), down = Sequence(sources, "down", frames[3])
            };
            CheckMetadata(pack);
            if (sound != null)
            {
                pack.sound = "hit.wav";
                sources.Add(pack.sound, sound);
            }
            return Install(pack, file => PickedMedia(sources[file], Path.GetExtension(file)));
        }

        string Install(Pack pack, Func<string, byte[]> read)
        {
            if (Ids.Contains(pack.id)) throw new UserError(L.T("此 ID 已存在，请换用其他素材包 ID。", "Pack ID already exists."));
            LocalDirectory(personal);
            var files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            using (new PetArt(pack, delegate(string name) {
                if (!files.ContainsKey(name)) files[name] = read(name);
                return files[name];
            })) { }
            // Copy the exact validated buffers. Ignore extra files and unknown metadata.
            string temp = Path.Combine(personal, ".pending-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temp);
            try
            {
                foreach (var entry in files) File.WriteAllBytes(Path.Combine(temp, entry.Key), entry.Value);
                LocalFile.Save(Path.Combine(temp, "pet.json"), pack);
                Directory.Move(temp, Path.Combine(personal, pack.id));
            }
            finally
            {
                if (Directory.Exists(temp))
                {
                    foreach (var file in Directory.GetFiles(temp)) File.Delete(file);
                    Directory.Delete(temp);
                }
            }
            return pack.id;
        }
    }

    internal static class MediaCheck
    {
        static uint Big(byte[] data, int pos)
        {
            return (uint)(data[pos] << 24 | data[pos+1] << 16 | data[pos+2] << 8 | data[pos+3]);
        }

        // Strip ancillary chunks before GDI+ sees them. Only small, non-interlaced RGBA images.
        public static Bitmap Png(byte[] b)
        {
            if (b.Length < 57 || Big(b,0) != 0x89504e47 || Big(b,4) != 0x0d0a1a0a
                || Big(b,8) != 13 || Big(b,12) != 0x49484452 || Big(b,16) < 1 || Big(b,16) > 128
                || Big(b,16) != Big(b,20) || b[24] != 8 || b[25] != 6 || b[26]+b[27]+b[28] != 0)
                throw new UserError(L.T("仅允许 1–128 像素的正方形 8 位 RGBA 非交错 PNG。", "Use square 1–128 px non-interlaced RGBA PNGs, 8 bits per channel."));
            using (var clean = new MemoryStream())
            {
                clean.Write(b, 0, 33);
                int pos = 33;
                bool data = false, end = false;
                while (pos <= b.Length - 12)
                {
                    uint size = Big(b, pos);
                    if (size > b.Length - pos - 12) break;
                    string kind = Encoding.ASCII.GetString(b, pos + 4, 4);
                    int count = 12 + (int)size;
                    if (kind == "IDAT") data = true;
                    else if (kind == "IEND" && size == 0) end = true;
                    else if (kind != "gAMA" && kind != "pHYs" && kind != "sRGB" && kind != "cHRM")
                        throw new UserError(L.T("请导出无附加元数据的静态 PNG。", "Export static PNGs without metadata."));
                    if (kind == "IDAT" || end) clean.Write(b, pos, count);
                    pos += count;
                    if (end) break;
                }
                if (!end || !data || pos != b.Length) throw new UserError(L.T("PNG 数据不完整。", "Incomplete PNG."));
                clean.Position = 0;
                using (var image = Image.FromStream(clean, false, true)) return new Bitmap(image);
            }
        }

        public static void Wave(byte[] b)
        {
            if (b.Length < 46 || Encoding.ASCII.GetString(b, 0, 4) != "RIFF"
                || Encoding.ASCII.GetString(b, 8, 8) != "WAVEfmt " || Encoding.ASCII.GetString(b, 36, 4) != "data"
                || BitConverter.ToInt32(b,4) != b.Length - 8 || BitConverter.ToInt32(b,16) != 16
                || BitConverter.ToInt16(b,20) != 1 || BitConverter.ToInt16(b,22) != 1
                || BitConverter.ToInt16(b,32) != 2 || BitConverter.ToInt16(b,34) != 16
                || BitConverter.ToInt32(b,40) != b.Length - 44 || b.Length % 2 != 0)
                throw new UserError(L.T("音效需为标准 44 字节头、16 位单声道 PCM WAV。", "Use a mono 16-bit PCM WAV with a standard 44-byte header."));
            int rate = BitConverter.ToInt32(b,24);
            if (rate < 8000 || rate > 48000 || BitConverter.ToInt32(b,28) != rate*2 || b.Length-44 > rate*4)
                throw new UserError(L.T("音效最长 2 秒，采样率为 8–48 kHz。", "Use 8–48 kHz audio up to 2 seconds."));
        }
    }
}
