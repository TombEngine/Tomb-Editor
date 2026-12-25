#nullable enable

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace TombLib.Wad.ModelFiles;

/// <summary>
/// Smooths the rotation curves of a binary FBX file. The format has three angles for a rotation, and Assimp writes those of each key on their own, so that they jump by a full turn between two
/// keys that are close to each other: a program that reads the file spins the bone around between them, and the importer of Assimp puts keys of its own there.
/// </summary>
internal static class FbxRotationCurves
{
    // The importer of Assimp cuts a step of half a turn or more into several keys, so a real half turn stays a little below.
    private const float LargestStep = 179.995f;

    private const int HeaderLength = 27;
    private const int VersionOffset = 23;
    private const uint FirstVersionOfWideRecords = 7500;

    /// <summary>Replaces the angles of the rotation curves by equal ones that change as little as possible from key to key.</summary>
    /// <param name="file">The bytes of the file, which change in place and keep their length.</param>
    /// <returns>The number of the rotation tracks that were found.</returns>
    public static int Smooth(Span<byte> file)
    {
        var values = new Dictionary<long, Range>();
        var rotationNodes = new HashSet<long>();
        var connections = new List<(long Curve, long Node, string Axis)>();

        bool isWide = BinaryPrimitives.ReadUInt32LittleEndian(file[VersionOffset..]) >= FirstVersionOfWideRecords;
        Collect(file, HeaderLength, file.Length, isWide, null, values, rotationNodes, connections);

        int tracks = 0;

        foreach (var node in connections.Where(connection => rotationNodes.Contains(connection.Node)).GroupBy(static connection => connection.Node))
        {
            var axes = node.ToDictionary(static connection => connection.Axis, static connection => connection.Curve);

            if (axes.TryGetValue("d|X", out long x) && axes.TryGetValue("d|Y", out long y) && axes.TryGetValue("d|Z", out long z)
                && values.TryGetValue(x, out var xValues) && values.TryGetValue(y, out var yValues) && values.TryGetValue(z, out var zValues))
            {
                Smooth(file[xValues], file[yValues], file[zValues]);
                tracks++;
            }
        }

        return tracks;
    }

    private static void Smooth(Span<byte> x, Span<byte> y, Span<byte> z)
    {
        const int size = sizeof(float);

        if (x.Length != y.Length || x.Length != z.Length || x.Length < size)
            return;

        float previousX = BinaryPrimitives.ReadSingleLittleEndian(x);
        float previousY = BinaryPrimitives.ReadSingleLittleEndian(y);
        float previousZ = BinaryPrimitives.ReadSingleLittleEndian(z);

        for (int i = size; i < x.Length; i += size)
        {
            float keyX = BinaryPrimitives.ReadSingleLittleEndian(x[i..]);
            float keyY = BinaryPrimitives.ReadSingleLittleEndian(y[i..]);
            float keyZ = BinaryPrimitives.ReadSingleLittleEndian(z[i..]);

            // Two sets of angles make every rotation, and each angle may have full turns more or less.
            var near = (X: Approach(keyX, previousX), Y: Approach(keyY, previousY), Z: Approach(keyZ, previousZ));
            var other = (X: Approach(keyX + 180.0f, previousX), Y: Approach(180.0f - keyY, previousY), Z: Approach(keyZ + 180.0f, previousZ));

            float nearChange = Math.Abs(near.X - previousX) + Math.Abs(near.Y - previousY) + Math.Abs(near.Z - previousZ);
            float otherChange = Math.Abs(other.X - previousX) + Math.Abs(other.Y - previousY) + Math.Abs(other.Z - previousZ);

            (previousX, previousY, previousZ) = otherChange < nearChange ? other : near;

            BinaryPrimitives.WriteSingleLittleEndian(x[i..], previousX);
            BinaryPrimitives.WriteSingleLittleEndian(y[i..], previousY);
            BinaryPrimitives.WriteSingleLittleEndian(z[i..], previousZ);
        }
    }

    private static float Approach(float angle, float previous)
    {
        float step = MathF.IEEERemainder(angle - previous, 360.0f);

        return previous + Math.Clamp(step, -LargestStep, LargestStep);
    }

    // Reads the records of one level: end offset, number and length of the properties, name, the properties and the records inside.
    private static void Collect(
        ReadOnlySpan<byte> file, int start, int end, bool isWide, long? curve, Dictionary<long, Range> values, HashSet<long> rotationNodes, List<(long Curve, long Node, string Axis)> connections)
    {
        int wordLength = isWide ? sizeof(ulong) : sizeof(uint);
        int headLength = wordLength * 3 + 1;

        for (int offset = start; offset + headLength <= end;)
        {
            int recordEnd = ReadWord(file, offset, isWide);

            // An empty record ends the level.
            if (recordEnd <= offset || recordEnd > end)
                return;

            int propertyLength = ReadWord(file, offset + wordLength * 2, isWide);
            int nameLength = file[offset + headLength - 1];
            string name = Encoding.ASCII.GetString(file.Slice(offset + headLength, nameLength));
            int properties = offset + headLength + nameLength;
            long? inside = null;

            switch (name)
            {
                case "AnimationCurve":
                    inside = ReadNumber(file, ref properties);
                    break;

                case "AnimationCurveNode":
                    long node = ReadNumber(file, ref properties);

                    // The name goes on with the class after a zero.
                    if (ReadText(file, ref properties).StartsWith("R\0", StringComparison.Ordinal))
                        rotationNodes.Add(node);

                    break;

                case "KeyValueFloat" when curve is { } id && file[properties] == 'f':
                    int count = BinaryPrimitives.ReadInt32LittleEndian(file[(properties + 1)..]);
                    bool isPlain = BinaryPrimitives.ReadInt32LittleEndian(file[(properties + 5)..]) == 0;

                    if (isPlain)
                        values[id] = new Range(properties + 13, properties + 13 + count * sizeof(float));

                    break;

                case "C" when ReadText(file, ref properties) == "OP":
                    long source = ReadNumber(file, ref properties);
                    long target = ReadNumber(file, ref properties);
                    connections.Add((source, target, ReadText(file, ref properties)));
                    break;
            }

            int nested = offset + headLength + nameLength + propertyLength;

            if (name is "Objects" or "Connections" or "AnimationCurve")
                Collect(file, nested, recordEnd, isWide, inside, values, rotationNodes, connections);

            offset = recordEnd;
        }
    }

    private static int ReadWord(ReadOnlySpan<byte> file, int offset, bool isWide)
        => isWide ? checked((int)BinaryPrimitives.ReadUInt64LittleEndian(file[offset..])) : checked((int)BinaryPrimitives.ReadUInt32LittleEndian(file[offset..]));

    private static long ReadNumber(ReadOnlySpan<byte> file, ref int offset)
    {
        long number = BinaryPrimitives.ReadInt64LittleEndian(file[(offset + 1)..]);
        offset += 1 + sizeof(long);

        return number;
    }

    private static string ReadText(ReadOnlySpan<byte> file, ref int offset)
    {
        int length = BinaryPrimitives.ReadInt32LittleEndian(file[(offset + 1)..]);
        string text = Encoding.ASCII.GetString(file.Slice(offset + 1 + sizeof(int), length));
        offset += 1 + sizeof(int) + length;

        return text;
    }
}
