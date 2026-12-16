using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace TestSupport;

/// <summary>A stable 64-bit FNV-1a checksum, the same in every process and on every run.</summary>
public static class TextChecksum
{
    private const ulong OffsetBasis = 14695981039346656037UL;
    private const ulong Prime = 1099511628211UL;

    /// <summary>Gets the checksum of a byte array, as sixteen hexadecimal digits.</summary>
    public static string Of(byte[] data)
    {
        ulong hash = OffsetBasis;

        foreach (byte value in data)
            hash = (hash ^ value) * Prime;

        return Format(hash);
    }

    /// <summary>Gets the checksum of a sequence of text lines (every line ends with a line feed), and the number of lines.</summary>
    public static string OfLines(IEnumerable<string> lines)
    {
        ulong hash = OffsetBasis;
        int count = 0;

        foreach (string line in lines)
        {
            foreach (byte value in Encoding.UTF8.GetBytes(line))
                hash = (hash ^ value) * Prime;

            hash = (hash ^ (byte)'\n') * Prime;
            count++;
        }

        return "n=" + count.ToString(CultureInfo.InvariantCulture) + " fnv=" + Format(hash);
    }

    private static string Format(ulong hash)
        => hash.ToString("x16", CultureInfo.InvariantCulture);
}
