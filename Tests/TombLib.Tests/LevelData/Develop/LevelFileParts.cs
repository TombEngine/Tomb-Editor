using System.Buffers.Binary;
using System.IO;
using System.Numerics;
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

            AddFaces(geometry, room);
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

    // The older version gave the backs of faces with a texture on both sides no normals, tangents and binormals. They are a part of their own,
    // and count as zero in the part of the faces, so that every other value of a face is still compared.
    private static void AddFaces(PartReader geometry, string room)
    {
        const int triangle = 1;
        const int vector = 3 * sizeof(float);

        var faces = new MemoryStream();
        var backs = new MemoryStream();
        int buckets = geometry.Int();
        faces.Write(BitConverter.GetBytes(buckets));

        for (; buckets > 0; buckets--)
        {
            faces.Write(geometry.Bytes(2 * sizeof(int) + 2));

            int polygons = geometry.Int();
            faces.Write(BitConverter.GetBytes(polygons));

            for (; polygons > 0; polygons--)
            {
                int shape = geometry.Int();
                int corners = shape == triangle ? 3 : 4;

                faces.Write(BitConverter.GetBytes(shape));
                faces.Write(geometry.Bytes(2 * sizeof(int)));

                byte[] normal = geometry.Bytes(vector);
                faces.Write(normal);
                faces.Write(geometry.Bytes(corners * (sizeof(int) + 2 * sizeof(float))));

                // A normal, a tangent and a binormal for each corner.
                byte[] directions = geometry.Bytes(corners * 3 * vector);

                if (IsBack(VectorAt(normal, 0), VectorAt(directions, corners * vector), VectorAt(directions, 2 * corners * vector)))
                {
                    backs.Write(directions);
                    Array.Clear(directions);
                }

                faces.Write(directions);
            }
        }

        geometry.Add(room + " faces", CompilerStateText.Summary(faces.ToArray()));

        if (backs.Length > 0)
            geometry.Add(room + " backs", CompilerStateText.Summary(backs.ToArray()));
    }

    // The binormal of a face is square to its normal and its tangent, to the side that the order of the two gives. A back has the binormal of
    // the front, which is on the other side.
    private static bool IsBack(Vector3 faceNormal, Vector3 tangent, Vector3 binormal)
        => Vector3.Dot(Vector3.Cross(faceNormal, tangent), binormal) < 0.0f;

    private static Vector3 VectorAt(byte[] data, int position)
        => new(BitConverter.ToSingle(data, position),
            BitConverter.ToSingle(data, position + sizeof(float)),
            BitConverter.ToSingle(data, position + 2 * sizeof(float)));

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
        private int _position;

        public byte[] Bytes(int count)
        {
            _position += count;
            return data[(_position - count).._position];
        }

        public int Int()
            => BinaryPrimitives.ReadInt32LittleEndian(Bytes(sizeof(int)));

        public string RoundedFloats(int count)
            => TextChecksum.OfLines(Enumerable.Range(0, count).Select(_ => Invariant.I((int)MathF.Round(BinaryPrimitives.ReadSingleLittleEndian(Bytes(sizeof(float))) * FloatSteps))));

        public void Add(string name, string summary)
            => parts.Add((name, summary));

        public void Take(string name, int count)
            => Add(name, CompilerStateText.Summary(Bytes(count)));

        public void TakeRest(string name)
            => Take(name, data.Length - _position);
    }
}
