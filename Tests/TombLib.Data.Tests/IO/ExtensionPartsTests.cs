using System.IO;
using System.Text;
using System.Threading;
using TestSupport;
using TombLib.IO;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.Wad;

namespace TombLib.Data.Tests.IO;

/// <summary>
/// What extensions keep in the files of levels and wads: it comes back as it was, nothing of it is lost when it cannot be read, and a file without it has the bytes that it always had.
/// </summary>
[TestClass]
public class ExtensionPartsTests
{
    private static readonly ExtensionPart s_notes = new("sample.notes", "Room Notes", 3, new byte[] { 1, 2, 3, 0, 255 });
    private static readonly ExtensionPart s_generator = new("sample.generator", "Generator", 0, ReadOnlyMemory<byte>.Empty);

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AFileWithoutPartsHasTheBytesThatItHadBefore(bool isWad)
    {
        byte[] file = Save(isWad, ExtensionParts.None);

        CollectionAssert.AreEqual(file, Save(isWad, ExtensionParts.None.With(s_notes).Without(s_notes.Id)));
        Assert.AreEqual(-1, file.AsSpan().IndexOf("ExtensionData"u8));
        Assert.AreEqual(0, Load(isWad, file).Parts.Count());
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void SavingALoadedFileGivesTheSameBytes(bool isWad)
    {
        byte[] large = new byte[5_000_000];
        new Random(1).NextBytes(large);

        ExtensionParts parts = ExtensionParts.None.With(s_notes).With(s_generator).With(new ExtensionPart("sample.large", "Gr\u00F6\u00DFe", int.MaxValue, large)).With(new ExtensionPart("sample.negative", "", -5, new byte[1]));
        byte[] file = Save(isWad, parts);
        ExtensionParts loaded = Load(isWad, file);

        CollectionAssert.AreEqual(file, Save(isWad, loaded));
        CollectionAssert.AreEqual(Describe(parts), Describe(loaded));
        CollectionAssert.AreEqual(large, loaded.Find("sample.large")?.Content.ToArray());
        Assert.AreEqual(-5, loaded.Find("sample.negative")?.Version);
        Assert.AreEqual(0, loaded.Find(s_generator.Id)?.Content.Length, "Empty data is not the same as none.");
    }

    [TestMethod]
    public void ThePartsOfALevelAreNoChangeOfTheLevelBeforeThem()
    {
        byte[] without = Save(isWad: false, ExtensionParts.None);
        byte[] with = Save(isWad: false, ExtensionParts.None.With(s_notes));

        CollectionAssert.AreEqual(without[..^1], with[..(without.Length - 1)]);
    }

    [TestMethod]
    public void CaseDoesNotCountInAnId()
    {
        ExtensionParts parts = ExtensionParts.None.With(s_notes).With(s_generator);
        ExtensionParts changed = parts.With(s_notes with { Id = "SAMPLE.Notes", Version = 4 });

        Assert.AreEqual(4, changed.Find("sample.NOTES")?.Version);
        CollectionAssert.AreEqual(new[] { "SAMPLE.Notes", "sample.generator" }, changed.Parts.Select(static part => part.Id).ToArray(), "The part keeps its place.");
        CollectionAssert.AreEqual(new[] { "sample.generator" }, changed.Without("sample.notes").Parts.Select(static part => part.Id).ToArray());
        Assert.AreEqual(3, parts.Find(s_notes.Id)?.Version, "The parts from before the change stay as they are.");
    }

    [TestMethod]
    public void TheSamePartAgainIsNoChange()
    {
        ExtensionParts parts = ExtensionParts.None.With(s_notes);

        Assert.AreSame(parts, parts.With(s_notes with { Content = s_notes.Content.ToArray() }));
        Assert.AreSame(parts, parts.Without("sample.other"));
        Assert.AreNotSame(parts, parts.With(s_notes with { Version = 4 }));
    }

    [TestMethod]
    public void APartDoesNotChangeWithTheArrayThatItWasMadeOf()
    {
        byte[] bytes = [1, 2, 3];
        ExtensionParts parts = ExtensionParts.None.With(s_notes with { Content = bytes });

        bytes[0] = 9;

        Assert.AreEqual((byte)1, parts.Find(s_notes.Id)?.Content.Span[0]);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void TwoPartsWhoseIdsDifferOnlyInCaseAreKeptUntilTheExtensionWrites(bool isWad)
    {
        ExtensionParts parts = Read([.. Section(s_notes)[..^1], .. Section(s_notes with { Id = "Sample.Notes", Version = 9 })]);
        byte[] file = Save(isWad, parts);

        CollectionAssert.AreEqual(file, Save(isWad, Load(isWad, file)));
        Assert.AreEqual(3, parts.Find("sample.notes")?.Version);
        Assert.AreEqual(1, parts.With(s_notes with { Version = 10 }).Parts.Count());
        Assert.AreEqual(0, parts.Without("sample.notes").Parts.Count());
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void WhatALaterVersionAddsIsKeptAndTheFileCanStillBeSaved(bool isWad)
    {
        byte[] part = Section(s_notes)[..^1];
        int size = 1 + "ExtensionPart".Length;

        // A value behind the lists of the part, a chunk of another kind, and bytes behind the end mark.
        byte[] section = [.. part[..size], (byte)(part[size] + 2), .. part[(size + 1)..], 7, 7, 3, .. "New"u8, 2, 5, 5, 0, 42];
        ExtensionParts parts = Read(section);

        CollectionAssert.AreEqual(s_notes.Content.ToArray(), parts.Find(s_notes.Id)?.Content.ToArray());

        byte[] file = Save(isWad, parts);

        CollectionAssert.AreEqual(section, SectionOf(Load(isWad, file, expectDamage: false)));

        ExtensionParts changed = parts.With(s_generator);

        Assert.AreEqual(2, changed.Parts.Count());
        Assert.IsTrue(SectionOf(changed).AsSpan().IndexOf("New"u8) > 0);
        Assert.AreEqual(42, SectionOf(changed)[^1]);
    }

    [TestMethod]
    public void NoDamageLosesTheRestOfTheSection()
    {
        byte[] section = SectionOf(ExtensionParts.None.With(s_notes).With(s_generator));

        // Every byte in turn has a wrong value, among them each length.
        for (int i = 0; i < section.Length; i++)
        {
            foreach (byte value in new byte[] { 0, 0x3F, 0x7F, 0x80, 0xFF })
            {
                byte[] damaged = [.. section];
                damaged[i] = value;

                ExtensionParts parts = Read(damaged);
                ExtensionParts loaded = Load(isWad: false, Save(isWad: false, parts));

                CollectionAssert.AreEqual(Describe(parts), Describe(loaded));

                // With a wrong length, bytes of the extension can look like numbers of rooms, which the file gets anew.
                if (parts.Parts.All(static part => part.Rooms.Count + part.Objects.Count == 0))
                    CollectionAssert.AreEqual(damaged, SectionOf(loaded), $"Byte {i} is {value}.");
            }
        }
    }

    [TestMethod]
    public void ADamagedPartLeavesTheOthersReadable()
    {
        byte[] damaged = SectionOf(ExtensionParts.None.With(s_notes).With(s_generator));

        // The id of the first part claims to be longer than the part.
        damaged[1 + "ExtensionPart".Length + 1] = 0x3F;

        ExtensionParts parts = Read(damaged);

        Assert.IsNull(parts.Find(s_notes.Id));
        Assert.IsNotNull(parts.Find(s_generator.Id));
        CollectionAssert.AreEqual(damaged, SectionOf(parts));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AFileThatWasCutOffInTheSectionOpensWithAllThatCameBefore(bool isWad)
    {
        byte[] whole = Save(isWad, ExtensionParts.None.With(s_generator).With(s_notes));
        int size = Save(isWad, ExtensionParts.None).Length;

        // From the first byte of the content of the section on.
        for (int length = size + (isWad ? "W2ExtensionData" : "TeExtensionData").Length + 2; length < whole.Length; length++)
            Assert.IsTrue(Load(isWad, whole[..length], expectDamage: true).Parts.Count() <= 2);

        Assert.IsNotNull(Load(isWad, whole[..^4], expectDamage: true).Find(s_generator.Id));
    }

    [TestMethod]
    public void NumbersInTheListsOfAWadStayAsTheyAre()
    {
        byte[] section = SectionOf(ExtensionParts.None.With(s_notes));

        // The part ends with the lengths of its two lists, and one byte ends the section.
        byte[] later = [.. section[..^3], 2, 5, 6, 1, 7, section[^1]];
        later["ExtensionPart".Length + 1] += 3;

        ExtensionParts loaded = Load(isWad: true, Save(isWad: true, Read(later)));

        Assert.AreEqual(2, loaded.Find(s_notes.Id)?.Rooms.Count);
        CollectionAssert.AreEqual(later, SectionOf(loaded));
        CollectionAssert.AreEqual(later, SectionOf(loaded.With(s_generator).Without(s_generator.Id)));
    }

    [TestMethod]
    public void PartsOfALevelCarryNothingOfTheFile()
    {
        Level level = CreateLevel();

        byte[] Write()
        {
            using var stream = new MemoryStream();

            Prj2Writer.SaveToPrj2(stream, level, new Prj2Writer.Filter { RoomPredicate = static _ => true });
            return stream.ToArray();
        }

        byte[] without = Write();

        level.ExtensionParts = ExtensionParts.None.With(s_notes);
        CollectionAssert.AreEqual(without, Write());
    }

    private static string[] Describe(ExtensionParts parts)
        => [.. parts.Parts.Select(static part => $"{part.Id}|{part.Name}|{part.Version}|{Convert.ToHexString(part.Content.Span)}")];

    private static byte[] Section(ExtensionPart part)
        => SectionOf(ExtensionParts.None.With(part));

    // The content of the section, without its id and its length.
    private static byte[] SectionOf(ExtensionParts parts)
    {
        using var stream = new MemoryStream();

        using (var writer = new ChunkWriter(Encoding.ASCII.GetBytes("TEST"), stream, ChunkWriter.Compression.None))
            parts.Write(writer, ChunkId.FromString("S"));

        byte[] file = stream.ToArray();
        int start = file.AsSpan().LastIndexOf(new byte[] { 1, (byte)'S' }) + 2;
        using var reader = new BinaryReader(new MemoryStream(file, start, file.Length - start));
        int length = LEB128.ReadInt(reader);

        return reader.ReadBytes(length);
    }

    private static ExtensionParts Read(byte[] section)
    {
        using var stream = new MemoryStream([.. "TEST"u8, 0, 0, 0, 0, .. section]);
        var reader = new ChunkReader(Encoding.ASCII.GetBytes("TEST"), stream);

        return ExtensionParts.Read(reader, section.Length);
    }

    private static Level CreateLevel()
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);

        builder.AddRoom("Hall", 6, 6, slot: 0).Add(new CameraInstance { LuaName = "kept" });

        return builder.Build();
    }

    private static byte[] Save(bool isWad, ExtensionParts parts)
    {
        using var stream = new MemoryStream();

        if (isWad)
        {
            Wad2 wad = WadFixture.Create();

            wad.Timestamp = new DateTime(2025, 1, 2);
            wad.ExtensionParts = parts;
            Wad2Writer.SaveToStream(wad, stream);
        }
        else
        {
            Level level = CreateLevel();

            level.ExtensionParts = parts;
            Prj2Writer.SaveToPrj2(stream, level);
        }

        return stream.ToArray();
    }

    private static ExtensionParts Load(bool isWad, byte[] file, bool expectDamage = false)
    {
        using var stream = new MemoryStream(file, writable: false);

        if (isWad)
        {
            Wad2 wad = Wad2Loader.LoadFromStream(stream, "test.wad2");

            Assert.AreEqual(expectDamage, wad.HasDamagedData);
            Assert.IsFalse(wad.HasUnknownData);
            Assert.AreEqual(WadFixture.Create().Moveables.Count, wad.Moveables.Count);

            return wad.ExtensionParts;
        }

        Level level = Prj2Loader.LoadFromPrj2("test.prj2", stream, null, CancellationToken.None, new Prj2Loader.Settings());

        Assert.AreEqual(expectDamage, level.HasDamagedData);
        Assert.IsFalse(level.Settings.HasUnknownData);
        Assert.AreEqual("kept", ((CameraInstance)level.Rooms[0].Objects.Single()).LuaName);

        return level.ExtensionParts;
    }
}
