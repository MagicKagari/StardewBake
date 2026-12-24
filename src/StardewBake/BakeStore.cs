using System.Text;
using Microsoft.Win32.SafeHandles;
using Microsoft.Xna.Framework;

namespace StardewBake;

// Decoded source PNG pixels kept between launches. Never holds Content Patcher results, settings or saves.
// One append-only pack plus an index that is replaced as a whole. Anything doubtful is decoded again.
internal sealed class BakeStore : IDisposable
{
    internal const int MaxPixels = 16 * 1024 * 1024;
    private const int Format = 1;
    private const long MaxPack = 4L << 30, MinFreeDisk = 2L << 30, MinWaste = 64L << 20;
    private const string IndexName = "index.bin", PackName = "pixels.bin", TempName = "index.tmp";

    internal sealed record Entry(long Length, long Written, uint Owner, int Width, int Height,
        long Offset, int Size, uint Checksum);

    private readonly string folder, mods, environment;
    private readonly Dictionary<string, Entry> entries = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, uint> owners = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> excluded = new(StringComparer.OrdinalIgnoreCase);
    private SafeFileHandle pack;
    private long end;
    private bool dirty;
    private byte[] buffer = Array.Empty<byte>();
    internal int Count => entries.Count;
    internal long Bytes => end;
    internal int Damaged;

    // mods must end with a separator. environment changes whenever decoding could change.
    private BakeStore(string folder, string mods, string environment)
    {
        this.folder = folder;
        this.mods = mods;
        this.environment = environment;
    }

    internal static BakeStore Open(string folder, string mods, string environment, bool rebuild)
    {
        if (!PixelCodec.Supported)
            throw new PlatformNotSupportedException("SSE 4.2 is required.");
        Directory.CreateDirectory(folder);
        var store = new BakeStore(folder, mods, environment);
        try
        {
            // Exclusive writer. A second game process continues without the store.
            store.pack = File.OpenHandle(Path.Combine(folder, PackName), FileMode.OpenOrCreate,
                FileAccess.ReadWrite, FileShare.Read);
            if (rebuild || !store.LoadIndex())
                store.Clear();
            return store;
        }
        catch
        {
            store.pack?.Dispose();
            throw;
        }
    }

    private void Clear()
    {
        entries.Clear();
        File.Delete(Path.Combine(folder, IndexName));
        Truncate(0);
        end = 0;
        dirty = false;
    }

    private void Truncate(long length)
    {
        // The handle stays open for the store. This stream only borrows it.
        using var borrowed = new SafeFileHandle(pack.DangerousGetHandle(), false);
        using var stream = new FileStream(borrowed, FileAccess.ReadWrite, 0);
        stream.SetLength(length);
    }

    private bool LoadIndex()
    {
        string path = Path.Combine(folder, IndexName);
        if (!File.Exists(path))
            return false;
        try
        {
            byte[] data = File.ReadAllBytes(path);
            if (data.Length < 8 || PixelCodec.Checksum(data.AsSpan(0, data.Length - 4)) != BitConverter.ToUInt32(data, data.Length - 4))
                return false;
            using var r = new BinaryReader(new MemoryStream(data, 0, data.Length - 4), Encoding.UTF8);
            if (r.ReadInt32() != Format || r.ReadString() != environment)
                return false;
            end = r.ReadInt64();
            int count = r.ReadInt32();
            if (end < 0 || end > RandomAccess.GetLength(pack))
                return false;
            long live = 0;
            for (int i = 0; i < count; i++)
            {
                string key = r.ReadString();
                var e = new Entry(r.ReadInt64(), r.ReadInt64(), r.ReadUInt32(), r.ReadInt32(), r.ReadInt32(),
                    r.ReadInt64(), r.ReadInt32(), r.ReadUInt32());
                if (e.Width <= 0 || e.Height <= 0 || (long)e.Width * e.Height > MaxPixels || e.Size <= 0
                    || e.Offset < 0 || e.Offset + e.Size > end || !entries.TryAdd(key, e))
                    return false;
                live += e.Size;
            }
            // Replaced images leave gaps. Start over once a third of a large pack is unused.
            return end - live <= Math.Max(MinWaste, end / 3);
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or FormatException)
        {
            return false;
        }
    }

    // A mod update changes its manifest, so all of its images are baked again even if archive dates repeat.
    private uint Owner(string file)
    {
        string directory = Path.GetDirectoryName(file);
        if (owners.TryGetValue(directory, out uint value))
            return value;
        string manifest = Path.Combine(directory, "manifest.json");
        if (File.Exists(manifest))
            value = PixelCodec.Checksum(File.ReadAllBytes(manifest));
        else if (directory.Length > mods.Length)
            value = Owner(directory);
        return owners[directory] = value;
    }

    internal bool Skips(string file) => excluded.Contains(file);
    internal void Skip(string file) => excluded.Add(file);

    internal bool TryRead(string file, out int width, out int height, out Color[] pixels)
    {
        width = height = 0;
        pixels = null;
        string key = file[mods.Length..];
        if (!entries.TryGetValue(key, out var e))
            return false;
        var source = new FileInfo(file);
        if (!source.Exists || source.Length != e.Length || source.LastWriteTimeUtc.Ticks != e.Written || Owner(file) != e.Owner)
            return false;
        if (buffer.Length < e.Size)
            buffer = GC.AllocateUninitializedArray<byte>(Math.Max(e.Size, 1 << 20));
        var data = buffer.AsSpan(0, e.Size);
        try
        {
            if (RandomAccess.Read(pack, data, e.Offset) != e.Size || PixelCodec.Checksum(data) != e.Checksum)
                throw new InvalidDataException("Damaged entry.");
            pixels = PixelCodec.Unpack(data, e.Width * e.Height);
        }
        catch (InvalidDataException)
        {
            entries.Remove(key);
            dirty = true;
            Damaged++;
            return false;
        }
        width = e.Width;
        height = e.Height;
        return true;
    }

    // source describes the file while it was locked against writers, before the original decoder read it.
    internal bool Add(string file, FileInfo source, int width, int height, ReadOnlySpan<Color> pixels)
    {
        if (pixels.Length > MaxPixels || end > MaxPack
            || new DriveInfo(Path.GetPathRoot(folder)).AvailableFreeSpace < MinFreeDisk)
        {
            Skip(file);
            return false;
        }
        byte[] data = PixelCodec.Pack(pixels);
        RandomAccess.Write(pack, data, end);
        entries[file[mods.Length..]] = new Entry(source.Length, source.LastWriteTimeUtc.Ticks, Owner(file),
            width, height, end, data.Length, PixelCodec.Checksum(data));
        end += data.Length;
        dirty = true;
        return true;
    }

    // Called between loading phases. A crash before this leaves the previous index valid.
    internal void Flush()
    {
        if (!dirty)
            return;
        foreach (string key in entries.Keys.Where(k => !File.Exists(mods + k)).ToArray())
            entries.Remove(key);
        using var memory = new MemoryStream();
        using (var w = new BinaryWriter(memory, Encoding.UTF8, true))
        {
            w.Write(Format);
            w.Write(environment);
            w.Write(end);
            w.Write(entries.Count);
            foreach (var (key, e) in entries)
            {
                w.Write(key);
                w.Write(e.Length);
                w.Write(e.Written);
                w.Write(e.Owner);
                w.Write(e.Width);
                w.Write(e.Height);
                w.Write(e.Offset);
                w.Write(e.Size);
                w.Write(e.Checksum);
            }
            w.Flush();
            w.Write(PixelCodec.Checksum(memory.GetBuffer().AsSpan(0, (int)memory.Length)));
        }
        string temp = Path.Combine(folder, TempName);
        using (var file = new FileStream(temp, FileMode.Create, FileAccess.Write))
            file.Write(memory.GetBuffer(), 0, (int)memory.Length);
        File.Move(temp, Path.Combine(folder, IndexName), true);
        dirty = false;
    }

    public void Dispose() => pack?.Dispose();
}
