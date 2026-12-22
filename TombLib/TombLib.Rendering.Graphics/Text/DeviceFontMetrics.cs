using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;

namespace TombLib.Rendering.Graphics.Text;

/// <summary>
/// Reads the device metrics tables of a TrueType font: VDMX, which gives the hinted
/// ascent and descent for each pixel size, hdmx, which gives the hinted advance
/// widths, and the legacy kern table. GDI lays text out with these tables, so reading
/// them reproduces its line spacing, glyph advances and pair kerning without a native
/// text stack. Fonts without the tables fall back to scaled outline metrics.
/// </summary>
internal sealed class DeviceFontMetrics
{
    private readonly record struct VerticalEntry(int PixelsPerEm, int Ascent, int Descent);

    private readonly VerticalEntry[] _vertical;
    private readonly Dictionary<int, int> _advanceRecords = [];
    private readonly Dictionary<uint, short> _kerning;
    private readonly byte[]? _hdmx;
    private readonly int _hdmxRecordSize;

    private DeviceFontMetrics(VerticalEntry[] vertical, byte[]? hdmx, int hdmxRecordSize, Dictionary<uint, short> kerning)
    {
        _vertical = vertical;
        _kerning = kerning;
        _hdmx = hdmx;
        _hdmxRecordSize = hdmxRecordSize;

        if (hdmx is null)
            return;

        int count = BinaryPrimitives.ReadInt16BigEndian(hdmx.AsSpan(2));

        for (int i = 0; i < count; i++)
        {
            int offset = 8 + i * hdmxRecordSize;

            if (offset + 2 > hdmx.Length)
                break;

            _advanceRecords.TryAdd(hdmx[offset], offset + 2);
        }
    }

    /// <summary>Metrics of a font without device tables.</summary>
    public static DeviceFontMetrics Empty { get; } = new([], null, 0, []);

    /// <summary>Loads the tables of a .ttf or .otf file; a collection or an unreadable file gives <see cref="Empty"/>.</summary>
    public static DeviceFontMetrics Load(string? path)
    {
        if (string.IsNullOrEmpty(path))
            return Empty;

        try
        {
            using var stream = File.OpenRead(path);
            var header = new byte[12];

            if (stream.Read(header) != header.Length || BinaryPrimitives.ReadUInt32BigEndian(header) == 0x74746366) // 'ttcf'
                return Empty;

            int tableCount = BinaryPrimitives.ReadUInt16BigEndian(header.AsSpan(4));
            var directory = new byte[tableCount * 16];

            if (stream.Read(directory) != directory.Length)
                return Empty;

            byte[]? vdmx = ReadTable(stream, directory, 0x56444D58); // 'VDMX'
            byte[]? hdmx = ReadTable(stream, directory, 0x68646D78); // 'hdmx'
            int hdmxRecordSize = hdmx is { Length: >= 8 } ? BinaryPrimitives.ReadInt32BigEndian(hdmx.AsSpan(4)) : 0;

            if (hdmxRecordSize <= 2)
                hdmx = null;

            byte[]? kern = ReadTable(stream, directory, 0x6B65726E); // 'kern'

            return new DeviceFontMetrics(ParseVdmx(vdmx), hdmx, hdmxRecordSize, ParseKerning(kern));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return Empty;
        }
    }

    /// <summary>
    /// Chooses the largest pixel size whose hinted ascent and descent fit in the cell
    /// height, the way GDI resolves a positive font height.
    /// </summary>
    public bool TryGetVertical(int cellHeight, out int pixelsPerEm, out int ascent, out int descent)
    {
        pixelsPerEm = ascent = descent = 0;

        for (int i = 0; i < _vertical.Length; i++)
        {
            var entry = _vertical[i];

            if (entry.Ascent + entry.Descent > cellHeight)
                break;

            (pixelsPerEm, ascent, descent) = (entry.PixelsPerEm, entry.Ascent, entry.Descent);
        }

        // A cell taller than the table covers is resolved by scaling, as GDI does.
        if (pixelsPerEm == 0 || _vertical[^1].Ascent + _vertical[^1].Descent < cellHeight)
            return false;

        return true;
    }

    /// <summary>Gets the hinted advance of a glyph at a pixel size, when the font stores one.</summary>
    public bool TryGetAdvance(int pixelsPerEm, int glyphId, out int advance)
    {
        advance = 0;

        if (_hdmx is null || !_advanceRecords.TryGetValue(pixelsPerEm, out int offset) || glyphId + 2 >= _hdmxRecordSize)
            return false;

        advance = _hdmx[offset + glyphId];
        return true;
    }

    /// <summary>Gets the kerning of a glyph pair in font units, when the font has a kern table.</summary>
    public bool TryGetKerning(int left, int right, out int value)
    {
        bool found = _kerning.TryGetValue((uint)left << 16 | (uint)right, out short kerning);
        value = kerning;
        return found;
    }

    /// <summary>True when the font has a kern table, which then replaces the layout kerning.</summary>
    public bool HasKerningTable => _kerning.Count > 0;

    private static Dictionary<uint, short> ParseKerning(byte[]? table)
    {
        var pairs = new Dictionary<uint, short>();

        if (table is not { Length: >= 4 } || BinaryPrimitives.ReadUInt16BigEndian(table) != 0)
            return pairs;

        var span = table.AsSpan();
        int count = BinaryPrimitives.ReadUInt16BigEndian(span[2..]);
        int offset = 4;

        for (int i = 0; i < count && offset + 6 <= table.Length; i++)
        {
            int length = BinaryPrimitives.ReadUInt16BigEndian(span[(offset + 2)..]);
            int coverage = BinaryPrimitives.ReadUInt16BigEndian(span[(offset + 4)..]);

            // Format 0, horizontal, not minimum values and not cross-stream.
            if ((coverage & 0xFF07) == 0x0001 && offset + 14 <= table.Length)
            {
                int pairCount = BinaryPrimitives.ReadUInt16BigEndian(span[(offset + 6)..]);

                for (int j = 0; j < pairCount; j++)
                {
                    int pair = offset + 14 + j * 6;

                    if (pair + 6 > table.Length)
                        break;

                    pairs.TryAdd(BinaryPrimitives.ReadUInt32BigEndian(span[pair..]), BinaryPrimitives.ReadInt16BigEndian(span[(pair + 4)..]));
                }

                // The 16-bit length field overflows in large tables; the pair count gives the real size.
                length = 14 + pairCount * 6;
            }

            if (length <= 0)
                break;

            offset += length;
        }

        return pairs;
    }

    private static byte[]? ReadTable(Stream stream, byte[] directory, uint tag)
    {
        for (int i = 0; i < directory.Length; i += 16)
        {
            if (BinaryPrimitives.ReadUInt32BigEndian(directory.AsSpan(i)) != tag)
                continue;

            long offset = BinaryPrimitives.ReadUInt32BigEndian(directory.AsSpan(i + 8));
            int length = (int)Math.Min(BinaryPrimitives.ReadUInt32BigEndian(directory.AsSpan(i + 12)), 1 << 24);

            if (offset + length > stream.Length)
                return null;

            var table = new byte[length];
            stream.Position = offset;
            return stream.Read(table) == length ? table : null;
        }

        return null;
    }

    private static VerticalEntry[] ParseVdmx(byte[]? table)
    {
        if (table is not { Length: >= 6 })
            return [];

        var span = table.AsSpan();
        int ratioCount = BinaryPrimitives.ReadUInt16BigEndian(span[4..]);
        int ratios = 6;
        int offsets = ratios + ratioCount * 4;

        if (offsets + ratioCount * 2 > table.Length)
            return [];

        for (int i = 0; i < ratioCount; i++)
        {
            int x = table[ratios + i * 4 + 1];
            int yStart = table[ratios + i * 4 + 2];
            int yEnd = table[ratios + i * 4 + 3];

            // Square pixels: the record for a 1:1 aspect ratio, or the default record that matches every ratio.
            bool matches = x == 0 && yStart == 0 && yEnd == 0 || x > 0 && yStart <= x && x <= yEnd;

            if (!matches)
                continue;

            int group = BinaryPrimitives.ReadUInt16BigEndian(span[(offsets + i * 2)..]);

            if (group + 4 > table.Length)
                return [];

            int count = BinaryPrimitives.ReadUInt16BigEndian(span[group..]);
            var entries = new List<VerticalEntry>(count);

            for (int j = 0; j < count; j++)
            {
                int entry = group + 4 + j * 6;

                if (entry + 6 > table.Length)
                    break;

                int pixels = BinaryPrimitives.ReadUInt16BigEndian(span[entry..]);
                int yMax = BinaryPrimitives.ReadInt16BigEndian(span[(entry + 2)..]);
                int yMin = BinaryPrimitives.ReadInt16BigEndian(span[(entry + 4)..]);
                entries.Add(new VerticalEntry(pixels, yMax, -yMin));
            }

            return [.. entries];
        }

        return [];
    }
}
