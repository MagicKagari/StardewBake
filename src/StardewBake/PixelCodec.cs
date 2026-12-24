using System.Runtime.InteropServices;
using System.Runtime.Intrinsics.X86;
using Microsoft.Xna.Framework;

namespace StardewBake;

// Lossless whole-pixel runs and copies. Sprite sheets are mostly repeats, so decoding is close to a memory copy.
// Command = length << 1 | isMatch. A match is followed by its distance in pixels, a literal by its pixels.
internal static class PixelCodec
{
    internal static bool Supported => Sse42.X64.IsSupported && BitConverter.IsLittleEndian;

    internal static uint Checksum(ReadOnlySpan<byte> data)
    {
        ulong c = uint.MaxValue;
        var words = MemoryMarshal.Cast<byte, ulong>(data);
        foreach (ulong v in words)
            c = Sse42.X64.Crc32(c, v);
        for (int i = words.Length * 8; i < data.Length; i++)
            c = Sse42.Crc32((uint)c, data[i]);
        return (uint)c;
    }

    internal static byte[] Pack(ReadOnlySpan<Color> pixels)
    {
        var src = MemoryMarshal.Cast<Color, uint>(pixels);
        var output = new List<uint>(src.Length / 4 + 16);
        var table = new int[1 << 16];
        Array.Fill(table, -1);
        int i = 0, literal = 0;
        while (i < src.Length)
        {
            int best = 0, distance = 0;
            if (i + 2 < src.Length)
            {
                uint h = (src[i] * 2654435761u ^ src[i + 1] * 2246822519u ^ src[i + 2] * 3266489917u) >> 16;
                int p = table[h];
                table[h] = i;
                if (p >= 0)
                {
                    best = Match(src, p, i);
                    distance = i - p;
                }
            }
            if (i > 0 && Match(src, i - 1, i) is var run && run >= best)
            {
                best = run;
                distance = 1;
            }
            if (best < 3)
            {
                i++;
                continue;
            }
            Literal(output, src[literal..i]);
            output.Add((uint)best << 1 | 1);
            output.Add((uint)distance);
            i += best;
            literal = i;
        }
        Literal(output, src[literal..i]);
        return MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(output)).ToArray();
    }

    private static void Literal(List<uint> output, ReadOnlySpan<uint> pixels)
    {
        if (pixels.Length == 0)
            return;
        output.Add((uint)pixels.Length << 1);
        foreach (uint v in pixels)
            output.Add(v);
    }

    private static int Match(ReadOnlySpan<uint> s, int from, int at)
    {
        int n = 0;
        while (at + n < s.Length && s[from + n] == s[at + n])
            n++;
        return n;
    }

    // Damaged input must throw, never return partial pixels or read outside its buffers.
    internal static Color[] Unpack(ReadOnlySpan<byte> data, int count)
    {
        if (data.Length % 4 != 0)
            throw new InvalidDataException("Bad payload size.");
        var result = GC.AllocateUninitializedArray<Color>(count);
        var dst = MemoryMarshal.Cast<Color, uint>(result.AsSpan());
        var src = MemoryMarshal.Cast<byte, uint>(data);
        int at = 0, i = 0;
        while (i < src.Length)
        {
            uint command = src[i++];
            uint length = command >> 1;
            if (length == 0 || length > (uint)(count - at))
                throw new InvalidDataException("Bad run length.");
            int n = (int)length;
            if ((command & 1) == 0)
            {
                if (n > src.Length - i)
                    throw new InvalidDataException("Truncated pixels.");
                src.Slice(i, n).CopyTo(dst.Slice(at, n));
                i += n;
            }
            else
            {
                uint d = i < src.Length ? src[i++] : 0;
                if (d == 0 || d > (uint)at)
                    throw new InvalidDataException("Bad distance.");
                int from = at - (int)d;
                if (d == 1)
                    dst.Slice(at, n).Fill(dst[from]);
                else if (d >= length)
                    dst.Slice(from, n).CopyTo(dst.Slice(at, n));
                else
                    for (int k = 0; k < n; k++)
                        dst[at + k] = dst[from + k];
            }
            at += n;
        }
        if (at != count)
            throw new InvalidDataException("Incomplete pixels.");
        return result;
    }
}
