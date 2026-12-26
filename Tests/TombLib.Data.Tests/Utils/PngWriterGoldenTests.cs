using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using TestSupport;
using TombLib.Utils;

namespace TombLib.Data.Tests.Utils;

/// <summary>
/// The PNG files that <see cref="ImageC.SavePngToStreamFast"/> writes for pictures made in code, compared with goldens, and decoded again with a decoder that is
/// the same on every platform. Compiled TombEngine levels embed these files, so their pixels must never change: every file decodes back to the
/// picture it was written from. One golden, the same on every platform, holds the chunks, the filtered scanlines before compression and the
/// decoded pixels; another encoder may write other bytes, but it has to give the same decoded pixels.
/// </summary>
/// <remarks>
/// The compressed bytes come from the zlib of the .NET runtime, which compresses differently from machine to machine, on one platform too, so no golden
/// holds them: they are compared with what the runtime makes of the same scanlines on the machine of the test.
/// </remarks>
[TestClass]
public class PngWriterGoldenTests
{
    private static readonly string s_goldenFolder = Path.Combine(Golden.RepositoryRoot, "Tests", "TombLib.Data.Tests", "Utils", "Goldens", "ImageCodecs");

    [TestMethod]
    public void TheFilesOfFixedPicturesHaveTheChunksAndScanlinesOfTheGoldenAndDecodeToThePictures()
    {
        var text = new StringBuilder();

        foreach ((string name, ImageC picture, byte[] file) in Files())
        {
            ImageC decoded = ImageC.DecodeTexture(new MemoryStream(file, writable: false));

            CollectionAssert.AreEqual(picture.ToByteArray(), decoded.ToByteArray(), $"{name}: the file decodes back to the picture.");

            text.Append(name).AppendLine(":");
            AppendChunks(text, file);
            text.Append("  decoded: ").AppendLine(ImageDump.Header(decoded));
        }

        Golden.Verify(s_goldenFolder, "PngWriter", text.ToString());
    }

    [TestMethod]
    public void TheCompressedDataIsTheScanlinesAtTheFastestLevel_AsTheRuntimeCompressesThemHere()
    {
        foreach ((string name, _, byte[] file) in Files())
        {
            byte[] written = CompressedData(file);

            using var expected = new MemoryStream();

            using (var deflater = new ZLibStream(expected, CompressionLevel.Fastest, leaveOpen: true))
                deflater.Write(Inflate(written));

            CollectionAssert.AreEqual(expected.ToArray(), written, name);
        }
    }

    private static IEnumerable<(string Name, ImageC Picture, byte[] File)> Files()
    {
        foreach ((string name, ImageC picture) in Pictures())
        {
            using var stream = new MemoryStream();

            picture.SavePngToStreamFast(stream);

            yield return (name, picture, stream.ToArray());
        }
    }

    // Sizes that take every path of the channel swap: one pixel, rows that end in a part of a vector, and rows of many vectors. Colors under a
    // transparent alpha are kept, as the alpha of a texture is its own channel.
    private static IEnumerable<(string Name, ImageC Picture)> Pictures()
    {
        yield return ("one pixel", Picture(1, 1, (x, y) => new ColorC(200, 100, 50, 255)));
        yield return ("pattern 37x23", Picture(37, 23, (x, y) => new ColorC((byte)(x * 7), (byte)(y * 11), (byte)((x + y) * 5), (byte)(255 - ((x * y) % 4) * 85))));
        yield return ("gradient 64x64", Picture(64, 64, (x, y) => new ColorC((byte)(x * 4), (byte)(y * 4), (byte)(255 - x * 2), 255)));
        yield return ("transparent 16x16", Picture(16, 16, (x, y) => new ColorC((byte)(x * 16), (byte)(y * 16), 128, 0)));

        uint seed = 12345;

        yield return ("noise 300x3", Picture(300, 3, (x, y) =>
        {
            seed = seed * 1664525 + 1013904223;
            return new ColorC((byte)(seed >> 24), (byte)(seed >> 16), (byte)(seed >> 8), (byte)seed);
        }));
    }

    private static ImageC Picture(int width, int height, Func<int, int, ColorC> color)
    {
        ImageC picture = ImageC.CreateNew(width, height);

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
                picture.SetPixel(x, y, color(x, y));
        }

        return picture;
    }

    // The chunks, without the length and the CRC of the IDAT chunks, which hold the compressed data, and the filtered scanlines before compression.
    private static void AppendChunks(StringBuilder text, byte[] file)
    {
        text.Append("  signature: ").AppendLine(Convert.ToHexString(file, 0, 8));

        foreach ((string type, int offset, int length, uint crc) in Chunks(file))
        {
            if (type == "IDAT")
            {
                text.Append("  ").AppendLine(type);
                continue;
            }

            text.Append("  ").Append(type).Append(" length=").Append(length).Append(" crc=").AppendLine(crc.ToString("x8"));

            if (type == "IHDR")
                text.Append("    header: ").AppendLine(Convert.ToHexString(file, offset, length));
        }

        int end = Chunks(file).Select(static chunk => chunk.Offset + chunk.Length + 4).LastOrDefault(8);

        if (end != file.Length)
            text.Append("  trailing bytes: ").Append(file.Length - end).AppendLine();

        byte[] scanlines = Inflate(CompressedData(file));

        text.Append("  scanlines: bytes=").Append(scanlines.Length).Append(" fnv=").AppendLine(TextChecksum.Of(scanlines));
    }

    // The data of the IDAT chunks, joined: one zlib stream.
    private static byte[] CompressedData(byte[] file)
        => [.. Chunks(file).Where(static chunk => chunk.Type == "IDAT").SelectMany(chunk => file.Skip(chunk.Offset).Take(chunk.Length))];

    private static byte[] Inflate(byte[] compressed)
    {
        using var inflater = new ZLibStream(new MemoryStream(compressed, writable: false), CompressionMode.Decompress);
        using var data = new MemoryStream();

        inflater.CopyTo(data);

        return data.ToArray();
    }

    // The chunks after the signature: the type, where the data starts, its length and the CRC.
    private static IEnumerable<(string Type, int Offset, int Length, uint Crc)> Chunks(byte[] file)
    {
        int position = 8;

        while (position + 12 <= file.Length)
        {
            int length = BinaryPrimitives.ReadInt32BigEndian(file.AsSpan(position));
            string type = Encoding.ASCII.GetString(file, position + 4, 4);
            uint crc = BinaryPrimitives.ReadUInt32BigEndian(file.AsSpan(position + 8 + length));

            yield return (type, position + 8, length, crc);

            position += 12 + length;
        }
    }
}
