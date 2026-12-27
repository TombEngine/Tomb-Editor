using System.Collections.Generic;
using System.IO;
using System.Linq;
using TestSupport;
using TombEditor.Rooms;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;

namespace TombEditor.Tests.Rooms;

/// <summary>
/// The sectors of merged rooms with random shapes and textures (<see cref="RandomRooms"/>): their heights, and their textures in the order that they have in a compiled level. The golden has a
/// line for each arrangement of the rooms.
/// </summary>
[TestClass]
public sealed class MergedSectorsTests
{
    private const int Seeds = 20;

    // The rooms share their border walls.
    private const int Step = RandomRooms.Size - 2;

    private static readonly string s_goldenFolder = Path.Combine(Golden.RepositoryRoot, "Tests", "TombEditor.Core.Tests", "Rooms", "Goldens");

    [TestMethod]
    public void MergedRoomsHaveTheSectorsThatTheGoldenSays()
    {
        CatalogSetup.EnsureLoaded();

        Golden.Verify(s_goldenFolder, "MergedSectors", string.Join("\n",
            Describe("side by side on X", withFlipRoom: false, new VectorInt3(Step, 0, 0)),
            Describe("side by side on Z", withFlipRoom: false, new VectorInt3(0, 0, Step)),
            Describe("side by side at other heights", withFlipRoom: false, new VectorInt3(Step, 512, 0), new VectorInt3(0, -768, Step)),
            Describe("over each other", withFlipRoom: false, new VectorInt3(1, 0, 1)),
            Describe("shifted against each other", withFlipRoom: false, new VectorInt3(Step, 256, 2)),
            Describe("around a corner with a flip room", withFlipRoom: true, new VectorInt3(Step, 0, 0), new VectorInt3(0, 256, Step))));
    }

    private static string Describe(string name, bool withFlipRoom, params VectorInt3[] others)
        => $"{name}: {TextChecksum.OfLines(Enumerable.Range(0, Seeds).SelectMany(seed => MergedSectors(seed, others, withFlipRoom)))}";

    // The first room takes the others in. The last of them can have a flip room, and then takes the others in instead.
    private static IEnumerable<string> MergedSectors(int seed, VectorInt3[] others, bool withFlipRoom)
    {
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TR4);
        level.Rooms[0] = null;
        LevelTexture[] pictures = [new LevelTexture(level.Settings, "first.png"), new LevelTexture(level.Settings, "second.png")];
        level.Settings.Textures.AddRange(pictures);

        var random = new RandomRooms(seed, maxSplits: 2);
        List<Room> rooms = [.. others.Prepend(VectorInt3.Zero).Select(place => CreateRoom(level, random, pictures, place))];

        if (withFlipRoom)
        {
            Room flipRoom = CreateRoom(level, random, pictures, others[^1]);
            rooms[^1].AlternateRoom = flipRoom;
            flipRoom.AlternateBaseRoom = rooms[^1];
        }

        var merge = new RoomMerge(rooms);
        merge.Run(level);

        return merge.Kept.Versions.SelectMany(static room => room.Sectors.Cast<Sector>()).Select(sector => $"{SectorText.Describe(sector)}, textures {SectorText.DescribeTextures(sector, pictures)}");
    }

    private static Room CreateRoom(Level level, RandomRooms random, IReadOnlyList<Texture> pictures, VectorInt3 place)
    {
        Room room = random.Create(level, 10 + place.X, 10 + place.Z);
        room.Position = new VectorInt3(room.Position.X, place.Y, room.Position.Z);

        foreach (Sector sector in room.Sectors)
            random.Texture(sector, pictures);

        return room;
    }
}
