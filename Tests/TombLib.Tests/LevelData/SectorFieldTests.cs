using System.Text;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Tests.LevelData.Compilers;
using TombLib.Utils;

namespace TombLib.Tests.LevelData;

/// <summary>
/// What every field of a sector is after each thing that copies, changes, saves or restores a sector. A new field has to get a value in
/// <see cref="SectorFields.CreateFull"/>, and then a line in the golden, which shows where it was forgotten. The clipboard belongs to the editor and is held by its tests.
/// </summary>
[TestClass]
public class SectorFieldTests
{
    private static readonly VectorInt2 s_place = new(2, 2);
    private static readonly string s_goldenFolder = Path.Combine(Golden.RepositoryRoot, "Tests", "TombLib.Tests", "LevelData", "Goldens");

    [TestMethod]
    public void EveryFieldOfASectorIsKeptWhereTheGoldenSays()
    {
        IReadOnlyList<(string Name, string Value)> full = SectorFields.Read(CreateSector().Sector, links: true);
        IReadOnlyList<(string Name, string Value)> empty = SectorFields.Read(new Sector(0, Room.DefaultHeight), links: true);

        CollectionAssert.AreEqual(Array.Empty<string>(), full.Zip(empty).Where(static pair => pair.First.Value == pair.Second.Value).Select(static pair => pair.First.Name).ToArray(),
            "A field with the value of a new sector does not show whether it is kept. Give it another one.");

        (string Name, Func<Level, Sector, Sector> Do)[] ways =
        [
            ("Clone", static (_, sector) => sector.Clone()),
            ("ReplaceGeometry", static (level, sector) => ReplacedBy(new Sector(0, Room.DefaultHeight), level, sector)),
            ("ReplaceGeometry of a border wall", static (level, sector) => ReplacedBy(new Sector(0, Room.DefaultHeight) { Type = SectorType.BorderWall }, level, sector)),
            ("quarter turn", static (_, sector) => Transformed(sector, new RectTransformation { QuadrantRotation = 1 })),
            ("mirror", static (_, sector) => Transformed(sector, new RectTransformation { MirrorX = true })),
            ("undo of a geometry change", static (level, sector) =>
            {
                Sector before = sector.Clone();
                sector.ReplaceGeometry(level, new Sector(0, Room.DefaultHeight));
                sector.ReplaceGeometry(level, before);
                return sector;
            }),
            ("undo of a room change", static (level, sector) =>
            {
                RoomStructureSnapshot before = RoomStructureSnapshot.Capture(level, [level.Rooms[0]!]);
                sector.ReplaceGeometry(level, new Sector(0, Room.DefaultHeight));
                sector.FloorPortal = sector.WallPortal = sector.CeilingPortal = null;
                sector.GhostBlock = null;
                sector.Triggers.Clear();
                before.Restore();
                return sector;
            })
        ];

        var results = ways.Select(way => (way.Name, Values: ReadAfter(way.Do, links: true))).ToList();
        var saved = ReadAfter(static (level, _) => SaveAndLoad(level).Rooms[0]!.Sectors[s_place.X, s_place.Y], links: false);
        var text = new StringBuilder();

        text.AppendLine("A field, its value, and under it each way that does not keep the value, with what it makes of it.");
        text.Append("Ways: ").AppendJoin(", ", results.Select(static result => result.Name)).AppendLine(", project file.");
        text.AppendLine("A project file has the portals, the triggers and the ghost block among the objects of the room, so they are not compared.");
        text.AppendLine();

        foreach ((string name, string value) in full)
        {
            text.Append(name).Append(": ").AppendLine(value);

            foreach ((string way, Dictionary<string, string> values) in results)
                AppendChange(text, way, value, values[name]);

            if (saved.TryGetValue(name, out string? savedValue))
                AppendChange(text, "project file", value, savedValue);
        }

        Golden.Verify(s_goldenFolder, "SectorFields", text.ToString());
    }

    // A copy owns its splits and textures: a change of the copy does not reach the sector it was made from.
    [TestMethod]
    public void AChangedCopyOfASectorLeavesTheSectorAlone()
    {
        Sector sector = CreateSector().Sector;
        List<(string Name, string Value)> before = [.. SectorFields.Read(sector, links: true)];
        Sector copy = sector.Clone();

        copy.ExtraFloorSplits[0].XnZp++;
        copy.ExtraCeilingSplits[0].XnZp++;
        copy.SetFaceTexture(SectorFace.Ceiling, TextureArea.Invisible);
        copy.Floor.XnZp++;

        CollectionAssert.AreEqual(before, SectorFields.Read(sector, links: true).ToList());
    }

    private static Dictionary<string, string> ReadAfter(Func<Level, Sector, Sector> way, bool links)
    {
        (Level level, Sector sector) = CreateSector();

        return SectorFields.Read(way(level, sector), links).ToDictionary(static field => field.Name, static field => field.Value);
    }

    // The sector stands in a room whose other sectors are flat. It has its links without the objects being in the room: no sector has all of them in a level.
    private static (Level Level, Sector Sector) CreateSector()
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        var texture = new MemoryTexture(builder.Level.Settings, "textures/sector.png", ImageC.CreateNew(256, 256));
        Room room = builder.AddRoom("Room", 5, 5).Room;

        builder.Level.Settings.Textures.Add(texture);
        room.Sectors[s_place.X, s_place.Y] = SectorFields.CreateFull(texture);
        builder.Build();

        Sector sector = room.Sectors[s_place.X, s_place.Y];
        var area = new RectangleInt2(s_place, s_place);

        sector.FloorPortal = new PortalInstance(area, PortalDirection.Floor, room);
        sector.CeilingPortal = new PortalInstance(area, PortalDirection.Ceiling, room);
        sector.WallPortal = new PortalInstance(area, PortalDirection.WallPositiveX, room);
        sector.Triggers.Add(new TriggerInstance(area));
        sector.GhostBlock = new GhostBlockInstance { SectorPosition = s_place, Floor = new SectorSurface { XnZp = 256, XpZp = 512 }, Ceiling = new SectorSurface { XpZn = -256 } };

        return (builder.Level, sector);
    }

    private static Sector ReplacedBy(Sector sector, Level level, Sector replacement)
    {
        sector.ReplaceGeometry(level, replacement);
        return sector;
    }

    private static Sector Transformed(Sector sector, RectTransformation transformation)
    {
        sector.Transform(transformation, oldFaceIsTriangle: static _ => FaceShape.Quad);
        return sector;
    }

    private static void AppendChange(StringBuilder text, string way, string before, string after)
    {
        if (after != before)
            text.Append("    ").Append(way).Append(": ").AppendLine(after);
    }

    private static Level SaveAndLoad(Level level)
    {
        // The portals that are not in the room would keep the walls of the sector from being built.
        Sector sector = level.Rooms[0]!.Sectors[s_place.X, s_place.Y];
        sector.FloorPortal = sector.WallPortal = sector.CeilingPortal = null;
        sector.GhostBlock = null;
        level.Rooms[0]!.BuildGeometry();

        using var stream = new MemoryStream();
        Prj2Writer.SaveToPrj2(stream, level);
        stream.Position = 0;

        return Prj2Loader.LoadFromPrj2("fields.prj2", stream, null, CancellationToken.None, new Prj2Loader.Settings());
    }
}
