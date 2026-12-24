using Microsoft.Xna.Framework;

namespace StardewBake;

internal sealed class PixelCache
{
    internal const int MaxKeys = 4096;
    internal const int MinBytes = 4096;
    internal const int MaxBytes = 8 * 1024 * 1024;

    internal sealed class Item
    {
        public byte[] Digest;
        public Color[] Pixels;
        public bool Excluded;
        public int Width, Height, Count, Last;
        public int Size => (Pixels?.Length ?? 0) * 4;
    }

    internal readonly Dictionary<string, Item> Seen = new(StringComparer.Ordinal);
    private readonly HashSet<Item> stored = new();
    private readonly int limit;
    internal readonly string Name;
    internal readonly long Started = Environment.TickCount64;
    internal int Bytes, Peak, Requests, Hits, Misses, Changes, Evictions, Skipped, Baked;

    internal PixelCache(string name, int capacityBytes)
    {
        Name = name;
        limit = capacityBytes;
    }

    internal void Forget(Item item)
    {
        if (stored.Remove(item))
            Bytes -= item.Size;
        item.Pixels = null;
    }

    internal void Clear()
    {
        foreach (var v in stored)
            v.Pixels = null;
        stored.Clear();
        Seen.Clear();
        Bytes = 0;
    }

    // Prefer repeated requests. Cap frequency so that recent hot images can displace old ones.
    private static bool Colder(Item a, Item b)
    {
        int x = Math.Min(16, a.Count), y = Math.Min(16, b.Count);
        return x < y || (x == y && a.Last < b.Last);
    }

    internal bool Store(Item item, Color[] pixels)
    {
        if (pixels.Length < MinBytes / 4 || pixels.Length > Math.Min(MaxBytes, limit) / 4)
        {
            item.Excluded = true;
            return false;
        }

        int size = pixels.Length * 4;
        if (Bytes + size > limit)
        {
            int needed = Bytes + size - limit;
            // Reject without evicting anything if this candidate cannot fit.
            foreach (var v in stored)
                if (Colder(v, item) && (needed -= v.Size) <= 0)
                    break;
            if (needed > 0)
                return false;
            while (Bytes + size > limit)
            {
                Item victim = item;
                foreach (var v in stored)
                    if (Colder(v, victim))
                        victim = v;
                Forget(victim);
                Evictions++;
            }
        }
        item.Pixels = (Color[])pixels.Clone();
        stored.Add(item);
        Bytes += size;
        Peak = Math.Max(Peak, Bytes);
        return true;
    }
}
