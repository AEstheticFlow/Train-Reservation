using System.Text;

namespace RailOpt.Application.Utilities;

/// <summary>
/// Pure-C# ISO/IEC 18004 QR Code SVG generator (Byte mode, ECC Level M, Versions 1-6).
/// Zero external package dependencies.
/// </summary>
public static class QrCodeSvgGenerator
{
    private readonly record struct VersionSpec(
        int Version,
        int Size,
        int TotalCodewords,
        int DataCodewords,
        int NumBlocks,
        int EccPerBlock);

    // ISO/IEC 18004 ECC Level M parameters for Versions 1-6 (all blocks have equal length in V1-V6 Level M).
    private static readonly VersionSpec[] Versions =
    [
        new(1, 21, 26, 16, 1, 10),
        new(2, 25, 44, 28, 1, 16),
        new(3, 29, 70, 44, 1, 26),
        new(4, 33, 100, 64, 2, 18),
        new(5, 37, 134, 86, 2, 24),
        new(6, 41, 172, 108, 4, 16)
    ];

    private static readonly byte[] GfExp = new byte[512];
    private static readonly byte[] GfLog = new byte[256];

    static QrCodeSvgGenerator()
    {
        var x = 1;
        for (var i = 0; i < 255; i++)
        {
            GfExp[i] = (byte)x;
            GfLog[x] = (byte)i;
            x <<= 1;
            if ((x & 0x100) != 0)
                x ^= 0x11D;
        }
        for (var i = 255; i < 512; i++)
            GfExp[i] = GfExp[i - 255];
    }

    public static string GenerateSvg(string payload, int pixelSize = 180)
    {
        if (string.IsNullOrEmpty(payload))
            throw new ArgumentException("QR payload cannot be empty.", nameof(payload));

        var dataBytes = Encoding.UTF8.GetBytes(payload);
        var spec = SelectVersion(dataBytes.Length);
        var codewords = BuildCodewords(dataBytes, spec);

        var size = spec.Size;
        var modules = new bool[size, size];
        var isFunction = new bool[size, size];

        DrawFunctionPatterns(modules, isFunction, spec.Version, size);
        DrawCodewords(modules, isFunction, codewords, size);

        var bestMask = 0;
        var bestPenalty = int.MaxValue;
        for (var mask = 0; mask < 8; mask++)
        {
            ApplyMask(modules, isFunction, size, mask);
            DrawFormatBits(modules, isFunction, size, mask);
            var penalty = ComputePenalty(modules, size);
            if (penalty < bestPenalty)
            {
                bestPenalty = penalty;
                bestMask = mask;
            }
            ApplyMask(modules, isFunction, size, mask);
        }

        ApplyMask(modules, isFunction, size, bestMask);
        DrawFormatBits(modules, isFunction, size, bestMask);

        return RenderSvg(modules, size, pixelSize);
    }

    private static VersionSpec SelectVersion(int byteCount)
    {
        foreach (var v in Versions)
        {
            // Byte mode overhead: 4-bit mode + 8-bit length + 4-bit terminator fits inside DataCodewords * 8
            var maxBytes = (v.DataCodewords * 8 - 12) / 8;
            if (byteCount <= maxBytes)
                return v;
        }
        throw new ArgumentException($"QR payload too long ({byteCount} bytes; max 106 bytes for Version 6-M).", nameof(byteCount));
    }

    private static byte[] BuildCodewords(byte[] payloadBytes, VersionSpec spec)
    {
        var bits = new List<int>(spec.DataCodewords * 8);
        AppendBits(bits, 0b0100, 4); // Byte mode
        AppendBits(bits, payloadBytes.Length, 8);
        foreach (var b in payloadBytes)
            AppendBits(bits, b, 8);

        var capacityBits = spec.DataCodewords * 8;
        var terminator = Math.Min(4, capacityBits - bits.Count);
        AppendBits(bits, 0, terminator);
        while (bits.Count % 8 != 0)
            bits.Add(0);

        var dataCw = new List<byte>(spec.DataCodewords);
        for (var i = 0; i < bits.Count; i += 8)
        {
            byte val = 0;
            for (var j = 0; j < 8; j++)
                val = (byte)((val << 1) | bits[i + j]);
            dataCw.Add(val);
        }

        var padToggle = true;
        while (dataCw.Count < spec.DataCodewords)
        {
            dataCw.Add(padToggle ? (byte)0xEC : (byte)0x11);
            padToggle = !padToggle;
        }

        var blockDataLen = spec.DataCodewords / spec.NumBlocks;
        var dataBlocks = new byte[spec.NumBlocks][];
        var eccBlocks = new byte[spec.NumBlocks][];
        var genPoly = BuildReedSolomonGenerator(spec.EccPerBlock);

        for (var b = 0; b < spec.NumBlocks; b++)
        {
            var block = new byte[blockDataLen];
            dataCw.CopyTo(b * blockDataLen, block, 0, blockDataLen);
            dataBlocks[b] = block;
            eccBlocks[b] = ComputeReedSolomon(block, genPoly, spec.EccPerBlock);
        }

        var result = new List<byte>(spec.TotalCodewords);
        for (var i = 0; i < blockDataLen; i++)
            for (var b = 0; b < spec.NumBlocks; b++)
                result.Add(dataBlocks[b][i]);

        for (var i = 0; i < spec.EccPerBlock; i++)
            for (var b = 0; b < spec.NumBlocks; b++)
                result.Add(eccBlocks[b][i]);

        return result.ToArray();
    }

    private static void AppendBits(List<int> bits, int value, int length)
    {
        for (var i = length - 1; i >= 0; i--)
            bits.Add((value >> i) & 1);
    }

    private static byte[] BuildReedSolomonGenerator(int degree)
    {
        var poly = new byte[degree];
        poly[degree - 1] = 1;
        var root = 1;
        for (var i = 0; i < degree; i++)
        {
            for (var j = 0; j < degree; j++)
            {
                poly[j] = GfMul(poly[j], (byte)root);
                if (j + 1 < degree)
                    poly[j] ^= poly[j + 1];
            }
            root = GfMul((byte)root, 2);
        }
        return poly;
    }

    private static byte[] ComputeReedSolomon(byte[] data, byte[] genPoly, int eccLen)
    {
        var rem = new byte[eccLen];
        foreach (var b in data)
        {
            var factor = (byte)(b ^ rem[0]);
            Array.Copy(rem, 1, rem, 0, eccLen - 1);
            rem[eccLen - 1] = 0;
            for (var i = 0; i < eccLen; i++)
                rem[i] ^= GfMul(genPoly[i], factor);
        }
        return rem;
    }

    private static byte GfMul(byte a, byte b)
    {
        if (a == 0 || b == 0) return 0;
        return GfExp[GfLog[a] + GfLog[b]];
    }

    private static void DrawFunctionPatterns(bool[,] modules, bool[,] isFunction, int version, int size)
    {
        // Timing patterns
        for (var i = 0; i < size; i++)
        {
            SetFunctionModule(modules, isFunction, 6, i, i % 2 == 0);
            SetFunctionModule(modules, isFunction, i, 6, i % 2 == 0);
        }

        // Three finder patterns
        DrawFinderPattern(modules, isFunction, size, 3, 3);
        DrawFinderPattern(modules, isFunction, size, size - 4, 3);
        DrawFinderPattern(modules, isFunction, size, 3, size - 4);

        // Single alignment pattern at (size - 7, size - 7) for Versions 2-6
        if (version >= 2)
        {
            var center = size - 7;
            for (var dy = -2; dy <= 2; dy++)
            {
                for (var dx = -2; dx <= 2; dx++)
                {
                    var dark = Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1;
                    SetFunctionModule(modules, isFunction, center + dx, center + dy, dark);
                }
            }
        }

        // Reserve format bits (drawn after mask)
        DrawFormatBits(modules, isFunction, size, 0);
    }

    private static void DrawFinderPattern(bool[,] modules, bool[,] isFunction, int size, int cx, int cy)
    {
        for (var dy = -4; dy <= 4; dy++)
        {
            for (var dx = -4; dx <= 4; dx++)
            {
                var xx = cx + dx;
                var yy = cy + dy;
                if (xx < 0 || xx >= size || yy < 0 || yy >= size) continue;
                var dist = Math.Max(Math.Abs(dx), Math.Abs(dy));
                SetFunctionModule(modules, isFunction, xx, yy, dist != 2 && dist != 4);
            }
        }
    }

    private static void SetFunctionModule(bool[,] modules, bool[,] isFunction, int x, int y, bool dark)
    {
        modules[y, x] = dark;
        isFunction[y, x] = true;
    }

    private static void DrawFormatBits(bool[,] modules, bool[,] isFunction, int size, int mask)
    {
        // ECC Level M indicator is 00 (0).
        var data = mask & 7;
        var rem = data;
        for (var i = 0; i < 10; i++)
            rem = (rem << 1) ^ (((rem >> 9) & 1) * 0x537);
        var bits = ((data << 10) | rem) ^ 0x5412;

        for (var i = 0; i <= 5; i++)
            SetFunctionModule(modules, isFunction, 8, i, ((bits >> i) & 1) != 0);
        SetFunctionModule(modules, isFunction, 8, 7, ((bits >> 6) & 1) != 0);
        SetFunctionModule(modules, isFunction, 8, 8, ((bits >> 7) & 1) != 0);
        SetFunctionModule(modules, isFunction, 7, 8, ((bits >> 8) & 1) != 0);
        for (var i = 9; i < 15; i++)
            SetFunctionModule(modules, isFunction, 14 - i, 8, ((bits >> i) & 1) != 0);

        for (var i = 0; i < 8; i++)
            SetFunctionModule(modules, isFunction, size - 1 - i, 8, ((bits >> i) & 1) != 0);
        for (var i = 8; i < 15; i++)
            SetFunctionModule(modules, isFunction, 8, size - 15 + i, ((bits >> i) & 1) != 0);
        SetFunctionModule(modules, isFunction, 8, size - 8, true); // Dark module
    }

    private static void DrawCodewords(bool[,] modules, bool[,] isFunction, byte[] data, int size)
    {
        var bitIndex = 0;
        var totalBits = data.Length * 8;
        for (var right = size - 1; right >= 1; right -= 2)
        {
            if (right == 6) right = 5;
            for (var vert = 0; vert < size; vert++)
            {
                for (var j = 0; j < 2; j++)
                {
                    var x = right - j;
                    var upward = ((right + 1) & 2) == 0;
                    var y = upward ? size - 1 - vert : vert;
                    if (!isFunction[y, x] && bitIndex < totalBits)
                    {
                        var byteIdx = bitIndex >> 3;
                        var bitPos = 7 - (bitIndex & 7);
                        modules[y, x] = ((data[byteIdx] >> bitPos) & 1) != 0;
                        bitIndex++;
                    }
                }
            }
        }
    }

    private static void ApplyMask(bool[,] modules, bool[,] isFunction, int size, int mask)
    {
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                if (isFunction[y, x]) continue;
                var invert = mask switch
                {
                    0 => (x + y) % 2 == 0,
                    1 => y % 2 == 0,
                    2 => x % 3 == 0,
                    3 => (x + y) % 3 == 0,
                    4 => (x / 3 + y / 2) % 2 == 0,
                    5 => x * y % 2 + x * y % 3 == 0,
                    6 => (x * y % 2 + x * y % 3) % 2 == 0,
                    7 => ((x + y) % 2 + x * y % 3) % 2 == 0,
                    _ => false
                };
                if (invert) modules[y, x] = !modules[y, x];
            }
        }
    }

    private static int ComputePenalty(bool[,] modules, int size)
    {
        var penalty = 0;
        for (var y = 0; y < size; y++)
        {
            var runColor = false;
            var runLen = 0;
            for (var x = 0; x < size; x++)
            {
                if (modules[y, x] == runColor)
                {
                    runLen++;
                    if (runLen == 5) penalty += 3;
                    else if (runLen > 5) penalty++;
                }
                else
                {
                    runColor = modules[y, x];
                    runLen = 1;
                }
            }
        }
        for (var x = 0; x < size; x++)
        {
            var runColor = false;
            var runLen = 0;
            for (var y = 0; y < size; y++)
            {
                if (modules[y, x] == runColor)
                {
                    runLen++;
                    if (runLen == 5) penalty += 3;
                    else if (runLen > 5) penalty++;
                }
                else
                {
                    runColor = modules[y, x];
                    runLen = 1;
                }
            }
        }
        for (var y = 0; y < size - 1; y++)
        {
            for (var x = 0; x < size - 1; x++)
            {
                var c = modules[y, x];
                if (c == modules[y, x + 1] && c == modules[y + 1, x] && c == modules[y + 1, x + 1])
                    penalty += 3;
            }
        }
        return penalty;
    }

    private static string RenderSvg(bool[,] modules, int size, int pixelSize)
    {
        const int quiet = 4;
        var full = size + quiet * 2;
        var sb = new StringBuilder();
        sb.Append($"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {full} {full}\" width=\"{pixelSize}\" height=\"{pixelSize}\" shape-rendering=\"crispEdges\" role=\"img\" aria-label=\"Ticket QR Code\">");
        sb.Append($"<rect width=\"{full}\" height=\"{full}\" fill=\"#ffffff\"/>");
        sb.Append("<path fill=\"#0f172a\" d=\"");
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                if (modules[y, x])
                {
                    sb.Append($"M{x + quiet},{y + quiet}h1v1h-1z");
                }
            }
        }
        sb.Append("\"/></svg>");
        return sb.ToString();
    }
}
