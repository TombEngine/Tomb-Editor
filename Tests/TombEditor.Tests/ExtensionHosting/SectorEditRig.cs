using System.IO;
using System.Numerics;
using System.Text;
using TombEditor.Documents;
using TombEditor.Extensions;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// The open level of <see cref="LevelEditRig"/> with a room behind a portal in the outer wall of the hall, sectors of several shapes in the hall, and a texture on every face.
/// </summary>
internal sealed class SectorEditRig : IDisposable
{
    public const int Click = 256;
    public const int Height = 20 * Click;

    // The sectors of the hall that have a shape of their own.
    public static readonly VectorInt2 Slope = new(3, 3);
    public static readonly VectorInt2 Saddle = new(5, 3);
    public static readonly VectorInt2 FloorStep = new(7, 3);
    public static readonly VectorInt2 CeilingStep = new(9, 3);
    public static readonly VectorInt2 Wall = new(11, 3);
    public static readonly VectorInt2 DiagonalWall = new(13, 3);
    public static readonly VectorInt2 Pillar = new(3, 7);
    public static readonly VectorInt2 Crossing = new(5, 7);
    public static readonly VectorInt2 Flat = new(9, 9);

    // The sector of the outer wall with the portal, and the one behind it.
    public static readonly VectorInt2 Door = new(19, 5);
    public static readonly VectorInt2 DoorBehind = new(1, 3);

    public SectorEditRig(TRVersion.Game version = TRVersion.Game.TombEngine)
    {
        Base = new LevelEditRig(version);
        Texture = new LevelTexture(Level.Settings, Path.Combine(Path.GetTempPath(), "Sand.png"));
        typeof(Texture).GetProperty(nameof(TombLib.Utils.Texture.Image))!.SetValue(Texture, ImageC.CreateNew(256, 512));
        Level.Settings.Textures.Add(Texture);

        Next = Level.Rooms[2] = new Room(Level, 8, 10, Vector3.One, "Next") { Position = Hall.Position + new VectorInt3(18, 0, 2) };
        Hall.AddObject(Level, new PortalInstance(new RectangleInt2(19, 4, 19, 6), PortalDirection.WallPositiveX, Next));

        foreach (Room room in new[] { Hall, Next })
        {
            foreach (Sector sector in room.Sectors)
                sector.Ceiling.SetHeight(Height);
        }

        Shape();
        Rebuild();
        SetTextures();
        Rebuild();
        Base.Workspace.Selection.SelectRooms([Hall]);
        Base.Workspace.Document.MarkSaved();
    }

    public LevelEditRig Base { get; }

    public Level Level => Base.Level;

    public Room Hall => Base.Hall;

    public Room Next { get; }

    public LevelTexture Texture { get; }

    public string File => Texture.Path;

    public LevelEditOutcome Apply(params LevelChange[] changes)
        => Base.Apply(changes);

    public RoomSectors Read(Room room)
        => Base.Extension.ReadSectors(Base.IdOf(room)) ?? throw new AssertFailedException("The room is not in the level.");

    public LevelSector Read(VectorInt2 sector)
        => Read(Hall)[sector.X, sector.Y];

    /// <summary>Starts a change of a sector of the hall.</summary>
    public ChangeSector Change(VectorInt2 sector)
        => new(Base.IdOf(Hall), sector.X, sector.Y);

    /// <summary>Makes the change that gives a sector everything that was read.</summary>
    public static ChangeSector Copy(RoomId room, LevelSector sector) => new(room, sector.X, sector.Z)
    {
        Kind = sector.Kind,
        Floor = Copy(sector.Floor),
        Ceiling = Copy(sector.Ceiling),
        Flags = sector.Flags,
        Textures = sector.Faces
    };

    /// <summary>Gets what a save would write and what the rooms draw.</summary>
    public string Save()
        => Base.Save() + Show();

    /// <summary>
    /// Gets everything that shows of the sectors and the faces. It leaves out the fold of a surface that has none now, the kind of death, and the order in which a sector keeps its textures: an undo and a redo, also of work by hand, can put
    /// a texture that they bring back behind the others.
    /// </summary>
    public string Show()
    {
        IEnumerable<string> shapes = Level.ExistingRooms.SelectMany(static room => room.Sectors.Cast<Sector>())
            .Select(static sector => $"{sector.Type} {ShowFlags(sector.Flags)} {sector.ForceFloorSolid} {Show(sector.Floor, sector.ExtraFloorSplits)} {Show(sector.Ceiling, sector.ExtraCeilingSplits)}");

        return string.Join(Environment.NewLine, Level.ExistingRooms.Select(Draw).Concat(shapes).Append(Base.Save().Length.ToString()));
    }

    /// <summary>Compares what two levels show (<see cref="Show"/>), and tells the first part that differs.</summary>
    public static void AssertSame(string expected, string actual, string message)
    {
        foreach ((string First, string Second) line in expected.Split(Environment.NewLine).Zip(actual.Split(Environment.NewLine)))
        {
            foreach ((string First, string Second) part in line.First.Split('|').Zip(line.Second.Split('|')))
                Assert.AreEqual(part.First, part.Second, message);
        }

        Assert.AreEqual(expected.Length, actual.Length, message);
    }

    public void Rebuild()
    {
        foreach (Room room in Level.ExistingRooms)
            room.Rebuild(relight: false);
    }

    public void Dispose()
        => Base.Dispose();

    private static SurfaceChange Copy(LevelSurface surface)
        => new() { Heights = surface.Heights, Splits = surface.Splits, Fold = surface.Fold, Diagonal = surface.Diagonal, Step = surface.Step };

    // The commands can add a second of the three kinds of death, which are one flag for an extension.
    private static string ShowFlags(SectorFlags flags)
    {
        const SectorFlags death = SectorFlags.DeathFire | SectorFlags.DeathElectricity | SectorFlags.DeathLava;

        return $"{flags & ~death} {(flags & death) != 0}";
    }

    private static string Show(SectorSurface surface, List<SectorSplit> splits)
        => $"{surface.DiagonalSplit} {(surface.DiagonalSplit != DiagonalSplit.None || surface.IsQuad ? null : surface.SplitDirectionIsXEqualsZ)} {string.Join(' ', Enumerable.Range(0, 4).Select(corner => surface.GetHeight((SectorEdge)corner)))} " +
            $"{(surface.DiagonalSplit == DiagonalSplit.None ? null : surface.GetStepDiagonal())} {string.Join(' ', splits.Select(static split => (split.XnZp, split.XpZp, split.XpZn, split.XnZn)))}";

    /// <summary>Gets what a room draws: each face with its corners and its texture.</summary>
    public static string Draw(Room room)
    {
        var text = new StringBuilder(room.Name);

        foreach (RoomFace face in room.Drawn.Faces)
        {
            TextureArea texture = room.Drawn.TextureOf(face);

            text.Append('|').Append(face.Id).Append(texture.TexCoord0).Append(texture.TexCoord1).Append(texture.TexCoord2).Append(texture.TexCoord3);

            for (int corner = 0; corner < room.Drawn.CornerCount(face); corner++)
                text.Append(room.Drawn.Positions[room.Drawn.Corner(face, corner)]);
        }

        return text.ToString();
    }

    private void Shape()
    {
        SetFloor(Slope, 0, 0, 4, 4);
        SetFloor(Saddle, 0, 4, 1, 5);
        SetFloor(FloorStep, 8, 8, 2, 8);
        Get(FloorStep).Floor.DiagonalSplit = DiagonalSplit.XnZp;

        Get(CeilingStep).Ceiling.SetHeight(Height - 6 * Click);
        Get(CeilingStep).Ceiling.DiagonalSplit = DiagonalSplit.XpZp;
        Get(CeilingStep).Ceiling.SetHeight(SectorEdge.XnZn, Height);

        Get(Wall).Type = SectorType.Wall;

        Get(DiagonalWall).Type = SectorType.Wall;
        SetFloor(DiagonalWall, 6, 2, 6, 6);
        Get(DiagonalWall).Floor.DiagonalSplit = Get(DiagonalWall).Ceiling.DiagonalSplit = DiagonalSplit.XnZn;
        Get(DiagonalWall).Floor.SetStepDiagonal(2 * Click, 3 * Click);

        SetFloor(Pillar, 12, 12, 12, 12);
        Get(Pillar).ExtraFloorSplits.AddRange([new SectorSplit(8 * Click), new SectorSplit(4 * Click, 4 * Click, 6 * Click, 6 * Click)]);
        Get(Pillar).Ceiling.SetHeight(Height - 4 * Click);
        Get(Pillar).ExtraCeilingSplits.Add(new SectorSplit(Height - 2 * Click));
        Get(Pillar).Flags = SectorFlags.Box | SectorFlags.DeathLava;

        SetFloor(Crossing, 6, 6, 4, 6);
        Get(Crossing).Floor.DiagonalSplit = DiagonalSplit.XnZp;
        Get(Crossing).Floor.SetStepDiagonal(8 * Click, 3 * Click);

        // The floor of the next room behind the door is higher.
        Next.GetSector(DoorBehind).Floor.SetHeight(2 * Click);
    }

    private void SetFloor(VectorInt2 sector, int northWest, int northEast, int southEast, int southWest)
    {
        ref SectorSurface floor = ref Get(sector).Floor;

        (floor.XnZp, floor.XpZp, floor.XpZn, floor.XnZn) = (northWest * Click, northEast * Click, southEast * Click, southWest * Click);
    }

    private Sector Get(VectorInt2 sector)
        => Hall.GetSector(sector);

    // Each face gets another part of the texture, which is turned on some, and a few get none.
    private void SetTextures()
    {
        foreach (Room room in Level.ExistingRooms)
        {
            foreach ((int index, RoomFace face) in room.Drawn.Faces.Index())
            {
                if (index % 11 == 0 || !face.Id.TryGetSector(out SectorFaceIdentity place))
                    continue;

                int x = index % 7 * 32;
                int y = index % 15 * 32;
                TextureArea area = index % 13 == 0
                    ? TextureArea.Invisible
                    : new TextureArea { Texture = Texture, TexCoord0 = new Vector2(x, y + 32), TexCoord1 = new Vector2(x, y), TexCoord2 = new Vector2(x + 32, y), TexCoord3 = new Vector2(x + 32, y + 32) };

                if (index % 13 != 0)
                    area.Rotate(index % 3);

                if (face.Shape == FaceShape.Triangle)
                    area.TexCoord3 = area.TexCoord2;

                room.GetSector(place.Position).SetFaceTexture(place.Face, area);
            }
        }
    }
}
