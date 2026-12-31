#nullable enable

using System;
using System.Buffers.Binary;
using System.Runtime.CompilerServices;

namespace TombLib.Imaging;

/// <summary>The checksum of the chunks of PNG files (CRC-32), eight bytes at a time.</summary>
internal static class PngChecksum
{
    private const uint Polynomial = 0xEDB88320;

    // Table n holds the checksum of each byte with n zero bytes after it.
    private static readonly uint[] s_tables = CreateTables();

    /// <summary>Calculates the checksum of a chunk.</summary>
    /// <param name="typeAndBody">The type and the body of the chunk.</param>
    /// <returns>The checksum.</returns>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public static uint Of(ReadOnlySpan<byte> typeAndBody)
    {
        ReadOnlySpan<uint> tables = s_tables;
        uint checksum = uint.MaxValue;

        while (typeAndBody.Length >= 8)
        {
            uint low = checksum ^ BinaryPrimitives.ReadUInt32LittleEndian(typeAndBody);
            uint high = BinaryPrimitives.ReadUInt32LittleEndian(typeAndBody[4..]);

            checksum = tables[(7 * 256) + (int)(low & 0xFF)]
                ^ tables[(6 * 256) + (int)((low >> 8) & 0xFF)]
                ^ tables[(5 * 256) + (int)((low >> 16) & 0xFF)]
                ^ tables[(4 * 256) + (int)(low >> 24)]
                ^ tables[(3 * 256) + (int)(high & 0xFF)]
                ^ tables[(2 * 256) + (int)((high >> 8) & 0xFF)]
                ^ tables[256 + (int)((high >> 16) & 0xFF)]
                ^ tables[(int)(high >> 24)];

            typeAndBody = typeAndBody[8..];
        }

        foreach (byte value in typeAndBody)
            checksum = tables[(int)((checksum ^ value) & 0xFF)] ^ (checksum >> 8);

        return ~checksum;
    }

    private static uint[] CreateTables()
    {
        uint[] tables = new uint[8 * 256];

        for (uint value = 0; value < 256; value++)
        {
            uint checksum = value;

            for (int bit = 0; bit < 8; bit++)
                checksum = (checksum & 1) != 0 ? Polynomial ^ (checksum >> 1) : checksum >> 1;

            tables[value] = checksum;
        }

        for (int i = 256; i < tables.Length; i++)
            tables[i] = tables[(int)(tables[i - 256] & 0xFF)] ^ (tables[i - 256] >> 8);

        return tables;
    }
}
