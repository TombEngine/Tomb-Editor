using Nickelony.Toolkit.Imaging;
using System.Buffers.Binary;
using System.IO.Compression;
using TombLib.Imaging;
using TombLib.Utils;

namespace TombLib.Data.Tests.Imaging;

/// <summary>What <see cref="PlainPngReader"/> reads, against what <see cref="ImageDecoders"/> read from the same files.</summary>
[TestClass]
public class PlainPngReaderTests
{
    private const int HeaderChunkPosition = 8;

    [TestMethod]
    [DataRow(2)]
    [DataRow(3)]
    [DataRow(6)]
    public void EveryFilterAndWidthGivesThePixelsOfTheDecoders(int colorType)
    {
        var random = new Random(colorType);

        for (int run = 0; run < 400; run++)
        {
            byte[] file = CreateFile(random, colorType, width: random.Next(1, 90), height: random.Next(1, 40));

            Assert.IsTrue(IsReadLikeTheDecoders(file), $"Run {run} was left to the decoders.");
        }
    }

    // More than one batch of rows, and rows that are longer than a batch.
    [TestMethod]
    [DataRow(256, 1200)]
    [DataRow(8192, 9)]
    [DataRow(1, 8192)]
    public void LargePicturesGiveThePixelsOfTheDecoders(int width, int height)
    {
        var random = new Random(width);

        foreach (int colorType in (int[])[2, 3, 6])
            Assert.IsTrue(IsReadLikeTheDecoders(CreateFile(random, colorType, width, height)), $"Color type {colorType} was left to the decoders.");
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(4)]
    public void GrayPicturesAreLeftToTheDecoders(int colorType)
    {
        byte[] file = CreateFile(new Random(1), colorType, width: 20, height: 20);

        Assert.IsFalse(IsReadLikeTheDecoders(file));
    }

    // Depth, compression, filter and interlace method.
    [TestMethod]
    [DataRow(8, 16)]
    [DataRow(10, 1)]
    [DataRow(11, 1)]
    [DataRow(12, 1)]
    public void OtherKindsOfFilesAreLeftToTheDecoders(int headerByte, int value)
    {
        byte[] file = CreateFile(new Random(1), colorType: 2, width: 20, height: 20);

        file[HeaderChunkPosition + 8 + headerByte] = (byte)value;
        RepairChecksums(file);

        Assert.IsFalse(IsReadLikeTheDecoders(file));
    }

    [TestMethod]
    public void ATransparentColorOfAnRgbPictureIsLeftToTheDecoders()
    {
        byte[] file = CreateFile(new Random(1), colorType: 2, width: 20, height: 20, extraChunk: ("tRNS", new byte[6]));

        Assert.IsFalse(IsReadLikeTheDecoders(file));
    }

    // Damage that the checksums tell, and damage in files whose checksums are right, which reaches the data behind them.
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ADamagedFileIsNeverReadInAnotherWayThanByTheDecoders(bool hasRightChecksums)
    {
        var random = new Random(5);
        int readFiles = 0;

        for (int run = 0; run < 3000; run++)
        {
            int colorType = random.Next(3) switch { 0 => 2, 1 => 3, _ => 6 };
            byte[] file = CreateFile(random, colorType, width: random.Next(1, 20), height: random.Next(1, 12));

            if (random.Next(5) == 0)
                file = file[..random.Next(file.Length)];
            else
                file[random.Next(file.Length)] ^= (byte)(1 << random.Next(8));

            if (hasRightChecksums)
                RepairChecksums(file);

            if (IsReadLikeTheDecoders(file))
                readFiles++;
        }

        // Damage in a text or in unpacked colors leaves a readable file when the checksums are right.
        Assert.AreEqual(hasRightChecksums, readFiles > 300, $"{readFiles} files were read.");
    }

    [TestMethod]
    public void ATextureHasThePixelsOfThisReader()
    {
        byte[] file = CreateFile(new Random(9), colorType: 6, width: 30, height: 20);

        Assert.IsTrue(PlainPngReader.TryRead(file, out int width, out int height, out byte[]? pixels));

        foreach (ImageC image in (ImageC[])[ImageC.FromStream(new MemoryStream(file)), ImageC.DecodeTexture(new MemoryStream(file))])
        {
            Assert.AreEqual((width, height), (image.Width, image.Height));
            CollectionAssert.AreEqual(pixels, image.ToByteArray());
        }
    }

    // Whether the reader takes the file. When it does, the decoders must take it too and give the same pixels.
    private static bool IsReadLikeTheDecoders(byte[] file)
    {
        if (!PlainPngReader.TryRead(file, out int width, out int height, out byte[]? pixels))
        {
            Assert.IsNull(pixels);
            return false;
        }

        ImageDecodeResult decoded = ImageDecoders.Decode(file);

        Assert.IsTrue(decoded.Succeeded, $"The decoders say: {decoded.Message}");
        Assert.AreEqual((decoded.Image!.Width, decoded.Image.Height), (width, height));

        byte[] expected = new byte[pixels.Length];
        PixelOperations.SwapRedBlue(decoded.Image.Pixels.Span, expected);

        Assert.IsTrue(pixels.AsSpan().SequenceEqual(expected), $"The pixels of a picture of {width} x {height} differ.");
        return true;
    }

    // A picture of noise or of a few smooth values, with a random filter in each row and the packed data in one or more chunks.
    private static byte[] CreateFile(Random random, int colorType, int width, int height, (string Type, byte[] Body)? extraChunk = null)
    {
        int bytesPerPixel = colorType switch { 2 => 3, 4 => 2, 6 => 4, _ => 1 };
        int colors = random.Next(1, 257);
        int highest = colorType == 3 ? colors : random.Next(2) == 0 ? 256 : 4;
        byte[] rows = new byte[height * (1 + width * bytesPerPixel)];

        for (int i = 0; i < rows.Length; i++)
            rows[i] = (byte)(i % (1 + width * bytesPerPixel) == 0 ? random.Next(5) : random.Next(highest));

        // The filters of a palette picture would lead to colors that the palette lacks, so it needs all of them.
        if (colorType == 3)
            colors = 256;

        byte[] header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
        header[8] = 8;
        header[9] = (byte)colorType;

        using var file = new MemoryStream();
        file.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        WriteChunk(file, "IHDR", header);

        if (random.Next(2) == 0)
            WriteChunk(file, "tEXt", "Title\0A picture"u8);

        if (colorType == 3)
        {
            byte[] palette = new byte[colors * 3];
            random.NextBytes(palette);
            WriteChunk(file, "PLTE", palette);

            if (random.Next(2) == 0)
            {
                byte[] alpha = new byte[random.Next(1, colors + 1)];
                random.NextBytes(alpha);
                WriteChunk(file, "tRNS", alpha);
            }
        }

        if (extraChunk is { } extra)
            WriteChunk(file, extra.Type, extra.Body);

        byte[] packed = Pack(rows, random);

        for (int position = 0; position < packed.Length;)
        {
            int length = random.Next(3) == 0 ? random.Next(packed.Length - position + 1) : packed.Length - position;
            WriteChunk(file, "IDAT", packed.AsSpan(position, length));
            position += length;
        }

        WriteChunk(file, "IEND", []);
        return file.ToArray();
    }

    private static byte[] Pack(byte[] rows, Random random)
    {
        using var packed = new MemoryStream();

        using (var stream = new ZLibStream(packed, random.Next(3) == 0 ? CompressionLevel.NoCompression : CompressionLevel.Optimal, leaveOpen: true))
            stream.Write(rows);

        return packed.ToArray();
    }

    private static void WriteChunk(MemoryStream file, string type, ReadOnlySpan<byte> body)
    {
        byte[] chunk = new byte[body.Length + 12];

        BinaryPrimitives.WriteInt32BigEndian(chunk, body.Length);
        System.Text.Encoding.ASCII.GetBytes(type, chunk.AsSpan(4));
        body.CopyTo(chunk.AsSpan(8));
        WriteChecksum(chunk, body.Length);
        file.Write(chunk);
    }

    private static void WriteChecksum(Span<byte> chunk, int bodyLength)
        => BinaryPrimitives.WriteUInt32BigEndian(chunk[(8 + bodyLength)..], GetChecksum(chunk.Slice(4, 4 + bodyLength)));

    // CRC-32, bit by bit as the PNG format defines it.
    private static uint GetChecksum(ReadOnlySpan<byte> bytes)
    {
        uint checksum = uint.MaxValue;

        foreach (byte value in bytes)
        {
            checksum ^= value;

            for (int bit = 0; bit < 8; bit++)
                checksum = (checksum & 1) != 0 ? 0xEDB88320 ^ (checksum >> 1) : checksum >> 1;
        }

        return ~checksum;
    }

    private static void RepairChecksums(byte[] file)
    {
        int position = HeaderChunkPosition;

        while (file.Length - position >= 12)
        {
            uint length = BinaryPrimitives.ReadUInt32BigEndian(file.AsSpan(position));

            if (length > file.Length - position - 12)
                return;

            WriteChecksum(file.AsSpan(position), (int)length);
            position += 12 + (int)length;
        }
    }
}
