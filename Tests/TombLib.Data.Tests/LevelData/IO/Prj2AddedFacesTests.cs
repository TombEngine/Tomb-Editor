using System.IO;
using System.Text;
using System.Threading;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.AddedFaces;
using TombLib.LevelData.IO;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.Data.Tests.LevelData.IO;

/// <summary>
/// The added faces in a PRJ2 file: they come back as they were, a level without any has no trace of them, and a part that this version cannot read is reported instead of being lost at the
/// next save without a word.
/// </summary>
[TestClass]
public sealed class Prj2AddedFacesTests
{
    private const string ChunkName = "TeAddedFaces";
    private const string Marker = "marked.faces";

    [TestMethod]
    public void TheFacesOfRandomRoomsComeBack()
    {
        CatalogSetup.EnsureLoaded();

        Level level = Level.CreateSimpleLevel(TRVersion.Game.TR4);
        level.Settings.Textures.AddRange([new LevelTexture(level.Settings, "a.png"), new LevelTexture(level.Settings, "b.png")]);
        var added = new RandomAddedFaces(3);

        for (int seed = 0; seed < 4; seed++)
        {
            Room room = new RandomRooms(seed, maxSplits: 2).Create(level, 10 * seed, 40);

            foreach (Sector sector in room.Sectors)
                added.Fill(sector, level.Settings.Textures);

            room.BuildGeometry();
        }

        byte[] file = Save(level);
        Level loaded = Load(file);
        int groups = 0;

        foreach ((Room before, Room after) in level.ExistingRooms.Zip(loaded.ExistingRooms))
        {
            foreach ((Sector first, Sector second) in before.Sectors.Cast<Sector>().Zip(after.Sectors.Cast<Sector>()))
            {
                AddedFaceGroup[] expected = [.. first.Looks.AddedFaces.Select(group => group.WithTextures(area => area with { Texture = loaded.Settings.Textures[level.Settings.Textures.IndexOf((LevelTexture)area.Texture)] }))];

                CollectionAssert.AreEqual(expected, second.Looks.AddedFaces);
                groups += expected.Length;
            }
        }

        Assert.IsTrue(groups > 2000, $"{groups} groups");
        Assert.IsFalse(loaded.Settings.HasUnknownData);
        CollectionAssert.AreEqual(file, Save(loaded), "The loaded level gives the same file.");
    }

    // The faces of a wall that is not there at the moment are kept, unlike its texture.
    [TestMethod]
    public void RestingFacesAreSavedToo()
    {
        Level level = CreateLevel();
        AddedFaceGroup resting = Group("resting", new AddedFaceTarget(SectorFace.Floor, SurfaceHalf.Step));
        level.Rooms[0]!.Sectors[2, 2].Looks.AddFaces(resting);

        CollectionAssert.Contains(Load(Save(level)).Rooms[0]!.Sectors[2, 2].Looks.AddedFaces, resting);
    }

    [TestMethod]
    public void ALevelWithoutAddedFacesHasNoTraceOfThem()
    {
        Level level = CreateLevel();
        byte[] with = Save(level);

        foreach (Sector sector in level.Rooms[0]!.Sectors)
            sector.Looks.RemoveAddedFaces(static _ => true);

        byte[] without = Save(level);
        Level neverHadAny = CreateLevel(withFaces: false);

        Assert.IsTrue(with.AsSpan().IndexOf(Encoding.ASCII.GetBytes(ChunkName)) >= 0);
        Assert.IsTrue(without.AsSpan().IndexOf(Encoding.ASCII.GetBytes(ChunkName)) < 0);
        CollectionAssert.AreEqual(Save(neverHadAny), without);
    }

    // As an older version sees the chunk: it opens the level without the faces and knows that a save would lose them.
    [TestMethod]
    public void AReaderThatDoesNotKnowTheChunkReportsUnknownData()
    {
        byte[] file = Save(CreateLevel());
        file[file.AsSpan().IndexOf(Encoding.ASCII.GetBytes(ChunkName))] = (byte)'X';

        Level loaded = Load(file);

        Assert.IsTrue(loaded.Settings.HasUnknownData);
        Assert.IsTrue(loaded.Rooms[0]!.Sectors[2, 2].Looks.AddedFaces.IsEmpty);
        Assert.AreEqual("Hall", loaded.Rooms[0]!.Name);
    }

    // A group for a face that only a later version knows is left out and reported, so the editor refuses to save the level; the other groups are there.
    [TestMethod]
    public void AGroupForAnUnknownFaceIsSkippedAndReported()
    {
        byte[] file = Save(CreateLevel());

        // The number of the face stands before the half and the length of the id.
        file[PlaceOfMarker(file) - 4] = (byte)SectorFace.Count;

        Level loaded = Load(file);

        Assert.IsTrue(loaded.Settings.HasUnknownData);
        CollectionAssert.AreEqual(new[] { "other.faces" }, loaded.Rooms[0]!.Sectors[2, 2].Looks.AddedFaces.Select(static group => group.ExtensionId).ToArray());

        // Why the editor refuses: after a save the group is gone and nothing is unknown any more.
        Level savedAgain = Load(Save(loaded));

        Assert.IsFalse(savedAgain.Settings.HasUnknownData);
        Assert.AreEqual(1, savedAgain.Rooms[0]!.Sectors[2, 2].Looks.AddedFaces.Length);
    }

    // A later version writes something new with a flag, also when this version cannot make sense of the rest.
    [TestMethod]
    public void AGroupOfALaterVersionIsNeverLostWithoutAWord()
    {
        byte[] file = Save(CreateLevel());
        int place = PlaceOfMarker(file);

        file[place - 5] |= 0x40;
        Level loaded = Load(file);

        Assert.IsTrue(loaded.Settings.HasUnknownData);
        Assert.IsFalse(loaded.HasDamagedData);
        Assert.AreEqual(2, loaded.Rooms[0]!.Sectors[2, 2].Looks.AddedFaces.Length, "What this version knows is shown.");

        file[place + Marker.Length + 1 + 2 + 1] = 0xFF;
        loaded = Load(file);

        Assert.IsTrue(loaded.Settings.HasUnknownData);
        Assert.IsFalse(loaded.HasDamagedData);
        CollectionAssert.AreEqual(new[] { "other.faces" }, loaded.Rooms[0]!.Sectors[2, 2].Looks.AddedFaces.Select(static group => group.ExtensionId).ToArray());
    }

    // A Debug build stops at damaged data, as it does for every other chunk. A Release build opens the level without the group and says that a part was lost.
    [TestMethod]
    public void ADamagedGroupTakesNoOtherWithIt()
    {
        byte[] file = Save(CreateLevel());

        // The first corner gets a place far outside of the face.
        int place = PlaceOfMarker(file) + Marker.Length + 1 + 2;
        file[place + 1] = 0xFF;

#if DEBUG
        Assert.ThrowsException<ArgumentException>(() => Load(file));
#else
        Level loaded = Load(file);

        Assert.IsTrue(loaded.HasDamagedData);
        CollectionAssert.AreEqual(new[] { "other.faces" }, loaded.Rooms[0]!.Sectors[2, 2].Looks.AddedFaces.Select(static group => group.ExtensionId).ToArray());
#endif
    }

    private static int PlaceOfMarker(byte[] file)
    {
        int place = file.AsSpan().IndexOf(Encoding.ASCII.GetBytes(Marker));
        Assert.IsTrue(place > 0, "The file has the group.");

        return place;
    }

    private static Level CreateLevel(bool withFaces = true)
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        Room room = builder.AddRoom("Hall", 5, 5).Room;

        if (withFaces)
        {
            room.Sectors[2, 2].Looks.AddFaces(Group(Marker, new AddedFaceTarget(SectorFace.Floor)));
            room.Sectors[2, 2].Looks.AddFaces(Group("other.faces", new AddedFaceTarget(SectorFace.Floor)));
        }

        return builder.Build();
    }

    private static AddedFaceGroup Group(string extension, AddedFaceTarget target)
        => new(extension, target, [new(0, 0), new(0, 1024), new(1024, 0)], [new(0, 1, 2)]);

    private static byte[] Save(Level level)
    {
        using var stream = new MemoryStream();
        Prj2Writer.SaveToPrj2(stream, level);

        return stream.ToArray();
    }

    private static Level Load(byte[] file)
    {
        using var stream = new MemoryStream(file, writable: false);

        return Prj2Loader.LoadFromPrj2("faces.prj2", stream, null, CancellationToken.None, new Prj2Loader.Settings());
    }
}
