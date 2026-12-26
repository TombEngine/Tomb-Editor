using System.Buffers.Binary;
using System.IO;
using System.Text;
using K4os.Compression.LZ4;
using TestSupport;
using TombLib.LevelData;
using TombLib.Tests.Infrastructure;
using TombLib.Utils;

namespace TombLib.Tests.LevelData.Develop;

/// <summary>Cuts the level file of any engine into parts with a checksum each. A picture that the platform draws counts by its size.</summary>
internal static class LevelFileParts
{
    // Colors and directions of lights come from sines and powers, whose last bits depend on the C runtime.
    private const float FloatSteps = 1024.0f;

    private static readonly string[] s_drawnParts = ["8-bit textures", "palette", "light map", "font and sky textures"];

    /// <summary>Gets the parts of a level file by their names, in the order of the file.</summary>
    /// <param name="engine">The engine that the file is for.</param>
    /// <param name="file">The bytes of the file.</param>
    /// <param name="roomNames">The names of the rooms, in the order of the file.</param>
    /// <param name="readPixels"><see langword="true"/> to read the pictures of a TombEngine level, which takes most of the time; <see langword="false"/> to count them only.</param>
    public static IReadOnlyList<(string Name, string Summary)> Of(TRVersion.Game engine, byte[] file, IReadOnlyList<string> roomNames, bool readPixels)
    {
        if (engine == TRVersion.Game.TombEngine)
            return OfTombEngine(file, roomNames, readPixels);

        return ClassicLevelFile.PartsOf(engine, file, roomNames)
            .Select(static part => (part.Name, s_drawnParts.Contains(part.Name) ? "bytes=" + Invariant.I(part.Bytes.Length) : CompilerStateText.Summary(part.Bytes)))
            .ToList();
    }

    // The header is left out: it holds the version of the compiler and a number of the machine.
    private static List<(string Name, string Summary)> OfTombEngine(byte[] file, IReadOnlyList<string> roomNames, bool readPixels)
    {
        const int headerSize = 16;
        var parts = new List<(string Name, string Summary)>();
        using var reader = new BinaryReader(new MemoryStream(file));
        reader.ReadBytes(headerSize);

        ReadMedia(new PartReader(Unpack(reader), parts), readPixels);
        ReadGeometry(new PartReader(Unpack(reader), parts), roomNames);
        ReadDynamicData(Unpack(reader), parts);
        return parts;
    }

    private static void ReadMedia(PartReader media, bool readPixels)
    {
        foreach (string atlas in new[] { "rooms", "moveables", "statics", "animated" })
        {
            var pictures = new List<string>();

            for (int left = media.Int(); left > 0; left--)
            {
                pictures.Add(Picture(media, readPixels));

                // The normal, the roughness and the emissive map, each behind a flag.
                for (int map = 0; map < 3; map++)
                {
                    if (media.Bytes(1)[0] != 0)
                        pictures.Add(Pixels(media.Bytes(media.Int()), readPixels));
                }
            }

            media.Add("textures of " + atlas, TextChecksum.OfLines(pictures));
        }

        var sprites = new List<string>();

        for (int left = media.Int(); left > 0; left--)
            sprites.Add(Picture(media, readPixels));

        media.Add("sprite pages", TextChecksum.OfLines(sprites));

        int width = media.Int();
        int height = media.Int();
        media.Bytes(media.Int());
        media.Add("sky", $"{width}x{height}");
        media.TakeRest("sounds");
    }

    private static void ReadGeometry(PartReader geometry, IReadOnlyList<string> roomNames)
    {
        const int sectorSize = 100;
        const int endOfLight = 5 * sizeof(float) + 2;
        int rooms = geometry.Int();

        if (rooms != roomNames.Count)
            throw new InvalidDataException($"The file has {rooms} rooms and not {roomNames.Count}.");

        for (int i = 0; i < rooms; i++)
        {
            string room = $"room {i} ({roomNames[i]})";
            geometry.Take(room + " place", 4 * sizeof(int));

            int vertices = geometry.Int();
            geometry.Take(room + " vertices", vertices * 3 * sizeof(float));
            geometry.Add(room + " colors", geometry.RoundedFloats(vertices * 3));
            geometry.Take(room + " effects", vertices * 3 * sizeof(float));

            int start = geometry.Position;

            for (int buckets = geometry.Int(); buckets > 0; buckets--)
                SkipBucket(geometry);

            geometry.AddSince(room + " faces", start);
            geometry.Take(room + " portals", geometry.Int() * (sizeof(ushort) + 15 * sizeof(int)));
            geometry.Take(room + " sectors", geometry.Int() * geometry.Int() * sectorSize);

            var lights = new List<string>();

            for (int left = geometry.Int(); left > 0; left--)
                lights.Add(CompilerStateText.Summary(geometry.Bytes(3 * sizeof(int))) + " " + geometry.RoundedFloats(6) + " " + CompilerStateText.Summary(geometry.Bytes(endOfLight)));

            geometry.Add(room + " lights", TextChecksum.OfLines(lights));
        }

        geometry.Take("floor data", geometry.Int() * sizeof(ushort));
        geometry.TakeRest("objects, pathfinding and materials");
    }

    private static void SkipBucket(PartReader geometry)
    {
        const int triangle = 1;
        geometry.Bytes(2 * sizeof(int) + 2);

        for (int polygons = geometry.Int(); polygons > 0; polygons--)
        {
            int corners = geometry.Int() == triangle ? 3 : 4;
            geometry.Bytes(2 * sizeof(int) + 3 * sizeof(float));

            // An index, a texture coordinate, a normal, a tangent and a binormal for each corner.
            geometry.Bytes(corners * (sizeof(int) + 11 * sizeof(float)));
        }
    }

    // The last value of the dynamic data is the script with the properties of the objects, whose lines end as the platform ends them.
    private static void ReadDynamicData(byte[] data, List<(string Name, string Summary)> parts)
    {
        string text = Encoding.Latin1.GetString(data);
        int script = text.IndexOf("-- Auto-generated", StringComparison.Ordinal);
        int end = script < 0 ? data.Length : script - 1;

        // The length in front of the script takes seven bits in each byte, and all of its bytes but the last one have the highest bit set.
        while (script >= 0 && data[end - 1] > sbyte.MaxValue)
            end--;

        parts.Add(("objects of the rooms and items", CompilerStateText.Summary(data[..end])));
        parts.Add(("script", script < 0 ? "none" : TextChecksum.OfLines(text[script..].Split('\n').Select(static line => line.TrimEnd('\r')))));
    }

    private static string Picture(PartReader media, bool readPixels)
    {
        string size = $"{media.Int()}x{media.Int()} ";
        return size + Pixels(media.Bytes(media.Int()), readPixels);
    }

    private static string Pixels(byte[] file, bool readPixels)
    {
        if (!readPixels)
            return "picture";

        ImageC image = ImageC.DecodeTexture(new MemoryStream(file));
        return TextChecksum.Of(image.ToByteArray());
    }

    private static byte[] Unpack(BinaryReader reader)
    {
        reader.ReadBytes(2 * sizeof(long));
        var result = new MemoryStream();

        for (uint left = reader.ReadUInt32(); left > 0; left--)
        {
            byte[] chunk = new byte[reader.ReadInt32()];
            byte[] packed = reader.ReadBytes(reader.ReadInt32());

            if (LZ4Codec.Decode(packed, chunk) != chunk.Length)
                throw new InvalidDataException("A packed part of the level file does not have the size that its header gives.");

            result.Write(chunk);
        }

        return result.ToArray();
    }

    private sealed class PartReader(byte[] data, List<(string Name, string Summary)> parts)
    {
        public int Position { get; private set; }

        public byte[] Bytes(int count)
        {
            Position += count;
            return data[(Position - count)..Position];
        }

        public int Int()
            => BinaryPrimitives.ReadInt32LittleEndian(Bytes(sizeof(int)));

        public string RoundedFloats(int count)
            => TextChecksum.OfLines(Enumerable.Range(0, count).Select(_ => Invariant.I((int)MathF.Round(BinaryPrimitives.ReadSingleLittleEndian(Bytes(sizeof(float))) * FloatSteps))));

        public void Add(string name, string summary)
            => parts.Add((name, summary));

        public void Take(string name, int count)
            => Add(name, CompilerStateText.Summary(Bytes(count)));

        public void AddSince(string name, int start)
            => Add(name, CompilerStateText.Summary(data[start..Position]));

        public void TakeRest(string name)
            => Take(name, data.Length - Position);
    }
}
