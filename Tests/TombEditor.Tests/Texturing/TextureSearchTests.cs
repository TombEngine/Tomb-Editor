using System.Numerics;
using TombEditor.Tests.RoomStructureUndo;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;

namespace TombEditor.Tests.Texturing;

/// <summary>What the search for textures finds for each of its types.</summary>
[TestClass]
[DoNotParallelize]
public sealed class TextureSearchTests
{
    [TestMethod]
    public void EachTypeFindsItsFaces()
    {
        using var scenario = new RoomStructureScenario();
        (Level level, Room near, Room far) = (scenario.Level, scenario.Room1, scenario.Room3);
        var image = new InMemoryTexture(level.Settings);
        TextureArea tile = Tile(image, 64.0f, 64.0f);
        TextureArea turned = tile, line = tile, wide = tile;

        turned.Rotate();
        wide.TexCoord2.X = wide.TexCoord3.X = 400.0f;
        line.TexCoord0 = line.TexCoord1;
        line.TexCoord3 = line.TexCoord2;

        TextureArea other = Tile(new InMemoryTexture(level.Settings), 0.0f, 0.0f);

        // Every face gets a texture first, so each search finds the sectors below only.
        foreach (Room room in level.ExistingRooms)
        {
            room.Rebuild(false);

            foreach (Sector sector in room.Sectors)
            {
                for (SectorFace face = 0; face < SectorFace.Count; face++)
                    sector.SetFaceTexture(face, other);
            }
        }

        near.Sectors[1, 1].SetFaceTexture(SectorFace.Floor, tile);
        far.Sectors[1, 2].SetFaceTexture(SectorFace.Ceiling, turned);
        near.Sectors[2, 1].SetFaceTexture(SectorFace.Floor, Tile(image, 96.0f, 96.0f));
        near.Sectors[2, 2].SetFaceTexture(SectorFace.Floor, Tile(image, 160.0f, 160.0f));
        near.Sectors[3, 1].SetFaceTexture(SectorFace.Floor, TextureArea.None);
        far.Sectors[3, 2].SetFaceTexture(SectorFace.Floor, TextureArea.Invisible);
        near.Sectors[4, 2].SetFaceTexture(SectorFace.Floor, wide);

        // A sector takes the invisible texture in place of one without an area.
        near.Sectors[4, 3].SetFaceTexture(SectorFace.Floor, line);
        near.Sectors[4, 4].SetFaceTexture(SectorFace.Floor, Tile(new InMemoryTexture(level.Settings, isLoaded: false), 0.0f, 0.0f));

        // A face that the geometry does not have, and the second triangle of a floor that has none.
        near.Sectors[5, 5].SetFaceTexture(SectorFace.Wall_PositiveX_QA, TextureArea.None);
        near.Sectors[5, 6].SetFaceTexture(SectorFace.Floor_Triangle2, TextureArea.None);

        TextureArea canonical = tile.GetCanonicalTexture(false);

        Assert.AreEqual("Room 1 3,1", Find(TextureSearchType.Empty));
        Assert.AreEqual("Room 1 4,3; Room 3 3,2", Find(TextureSearchType.Invisible));
        Assert.AreEqual("Room 1 4,2; Room 1 4,4", Find(TextureSearchType.Broken));
        Assert.AreEqual("Room 1 1,1; Room 3 1,2", Find(TextureSearchType.ExactMatch));
        Assert.AreEqual("Room 1 1,1; Room 1 2,1; Room 1 4,2; Room 3 1,2", Find(TextureSearchType.PartialMatch));
        Assert.AreEqual("Room 1 1,1; Room 1 2,1; Room 1 2,2; Room 1 4,2; Room 3 1,2", Find(TextureSearchType.TextureSet));

        scenario.Editor.SelectedRooms = [far, scenario.Room0];
        Assert.AreEqual("Room 3 1,2", Find(TextureSearchType.TextureSet, onlySelectedRooms: true));

        // A face of the default texture of the level counts as empty.
        level.Settings.DefaultTexture = Tile(image, 160.0f, 160.0f);
        Assert.AreEqual("Room 1 2,2; Room 1 3,1", Find(TextureSearchType.Empty));

        string Find(TextureSearchType type, bool onlySelectedRooms = false)
        {
            string found = string.Join("; ", EditorActions.FindTextures(type, canonical, onlySelectedRooms, 1000, out bool isCut)
                .Select(static entry => $"{entry.Key.Name} {entry.Value.X},{entry.Value.Y}").Order(StringComparer.Ordinal));

            Assert.IsFalse(isCut, type.ToString());

            return found;
        }
    }

    [TestMethod]
    public void TheSearchStopsAfterTheMostEntriesThatItMayGive()
    {
        using var scenario = new RoomStructureScenario();
        Room room = scenario.Room1;

        scenario.Editor.SelectedRooms = [room];
        room.Rebuild(false);

        int sectors = EditorActions.FindTextures(TextureSearchType.Empty, TextureArea.None, true, 100000, out bool isCut).Count;

        Assert.IsFalse(isCut);
        Assert.IsTrue(sectors > 100, "Every sector has an empty face.");
        Assert.IsTrue(EditorActions.FindTextures(TextureSearchType.Empty, TextureArea.None, true, 10, out isCut).Count is > 0 and <= 11);
        Assert.IsTrue(isCut);
    }

    private static TextureArea Tile(Texture texture, float x, float y)
        => new() { Texture = texture, TexCoord0 = new(x, y + 64.0f), TexCoord1 = new(x, y), TexCoord2 = new(x + 64.0f, y), TexCoord3 = new(x + 64.0f, y + 64.0f) };

    private sealed class InMemoryTexture : LevelTexture
    {
        public InMemoryTexture(LevelSettings settings, bool isLoaded = true)
            : base(settings, "search.png")
        {
            Image = isLoaded ? ImageC.CreateNew(256, 256) : UnloadedPlaceholder;
            LoadException = isLoaded ? null : new InvalidOperationException();
        }
    }
}
