using System.IO;
using System.Numerics;
using System.Threading;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Analysis.Checks;
using TombLib.LevelData.IO;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.Data.Tests.LevelData.IO;

/// <summary>
/// A level for a look in the editor and in the games: diagonal steps whose halves cross, on the floor, the ceiling and both, and ghost blocks with a diagonal of their own. With a folder in the
/// variable TOMBEDITOR_LEVEL_DIR the level is written there for each game, with its texture; the wad has to be added. The rows are described in docs/windows-checks.md, "Crossing halves and
/// diagonal ghost blocks".
/// </summary>
[TestClass]
public class DiagonalShapesLevelTests
{
    private const int Click = Level.FullClickHeight;
    private const string TextureName = "DiagonalShapes.png";

    private static readonly DiagonalSplit[] s_splits = [DiagonalSplit.XnZp, DiagonalSplit.XpZp, DiagonalSplit.XpZn, DiagonalSplit.XnZn];

    // The tiles of the texture.
    private enum Tile
    {
        Ground,
        OtherGround,
        StepHalf,
        Wall,
        Diagonal,
        Reverse
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TombEngine, "MissedStep ReplacedDiagonal")]
    [DataRow(TRVersion.Game.TRNG, "Crossing ReplacedDiagonal")]
    [DataRow(TRVersion.Game.TR4, "Crossing ReplacedDiagonal")]
    [DataRow(TRVersion.Game.TR2X, "Crossing ReplacedDiagonal")]
    [DataRow(TRVersion.Game.TR2, "Crossing OneSlope")]
    public void TheLevelIsSavedAndReadAgain_AndTheCheckListsWhatTheGameDoesNotHold(TRVersion.Game game, string expected)
    {
        string? kept = Environment.GetEnvironmentVariable("TOMBEDITOR_LEVEL_DIR");
        string folder = string.IsNullOrEmpty(kept) ? Directory.CreateTempSubdirectory("DiagonalShapes").FullName : Directory.CreateDirectory(kept).FullName;

        try
        {
            WriteTexture(Path.Combine(folder, TextureName));
            string path = Path.Combine(folder, $"DiagonalShapes.{game}.prj2");
            Level level = Build(game, path);

            Prj2Writer.SaveToPrj2(path, level);
            Level loaded = Prj2Loader.LoadFromPrj2(path, null, CancellationToken.None, new Prj2Loader.Settings { IgnoreWads = true });

            Assert.IsFalse(loaded.Settings.HasUnknownData);
            CollectionAssert.AreEqual(Shapes(level), Shapes(loaded));

            LevelTexture texture = loaded.Settings.Textures.Single();
            Assert.AreEqual(Path.Combine(folder, TextureName), Path.GetFullPath(loaded.Settings.MakeAbsolute(texture.Path)), "The texture is found beside the level.");
            Assert.AreEqual(512, ImageC.FromFile(loaded.Settings.MakeAbsolute(texture.Path)).Width);
            Assert.AreSame(texture, loaded.ExistingRooms.First().Sectors[2, 2].GetFaceTexture(SectorFace.Wall_Diagonal_QA_Reverse).Texture);
            Assert.AreEqual(expected, string.Join(' ', new DiagonalStepsCheck().Run(loaded).Select(static finding => Kind(finding.Message.ToString()))));
        }
        finally
        {
            if (string.IsNullOrEmpty(kept))
                Directory.Delete(folder, recursive: true);
        }
    }

    // A column for each corner that the main half can have, and the rows from the south wall, where Lara stands, to the north.
    private static Level Build(TRVersion.Game game, string path)
    {
        var builder = new LevelBuilder(game);
        LevelSettings settings = builder.Level.Settings;
        settings.LevelFilePath = path;
        var texture = new LevelTexture(settings, settings.MakeRelative(Path.Combine(Path.GetDirectoryName(path)!, TextureName), VariableType.LevelDirectory));
        settings.Textures.Add(texture);

        RoomBuilder crossing = builder.AddRoom("Crossing halves", 11, 11, ceiling: 8 * Click);
        RoomBuilder ghosts = builder.AddRoom("Ghost blocks", 11, 14, new VectorInt3(0, 0, 9), ceiling: 8 * Click);
        RoomBuilder pit = builder.AddRoom("Pit", 11, 4, new VectorInt3(0, -4 * Click, 19), ceiling: 4 * Click);

        for (int i = 0; i < s_splits.Length; i++)
        {
            DiagonalSplit split = s_splits[i];
            int x = 2 + (2 * i);

            // Floor; ceiling; both; and the floor with the higher end at the other side.
            crossing.Room.Sectors[x, 2].Floor = Crossing(split, 2, atLowXEnd: 1, atHighXEnd: 3);
            crossing.Room.Sectors[x, 4].Ceiling = Crossing(split, 4, atLowXEnd: 3, atHighXEnd: 5);
            crossing.Room.Sectors[x, 6].Floor = Crossing(split, 1, atLowXEnd: 0, atHighXEnd: 2);
            crossing.Room.Sectors[x, 6].Ceiling = Crossing(split, 5, atLowXEnd: 6, atHighXEnd: 4);
            crossing.Room.Sectors[x, 8].Floor = Crossing(split, 2, atLowXEnd: 3, atHighXEnd: 1);

            // A step over a plain floor, over a slope and over a fold along the other line; a wall over a plain floor and over a slope.
            ghosts.GhostBlock(x, 2, Halves(split, 2, 0), default);
            ghosts.FloorSlope(new RectangleInt2(x, 4, x, 4), Direction.PositiveX, Click).GhostBlock(x, 4, Halves(split, 1, 0), default);
            SectorSurface fold = default;
            fold.SetHeight(s_splits[(i + 1) % s_splits.Length].GetMainCorner(), Click);
            ghosts.FloorCorners(x, 6, fold.XnZp, fold.XpZp, fold.XpZn, fold.XnZn).GhostBlock(x, 6, Halves(split, 1, 0), default);
            ghosts.GhostWall(x, 8, split);
            ghosts.FloorSlope(new RectangleInt2(x, 10, x, 10), Direction.PositiveX, Click).GhostWall(x, 10, split);

            // Over the pit the ghost block closes one half of the opening.
            ghosts.GhostBlock(x, 11, Halves(split, 1, 0), default);
        }

        crossing.Portal(new RectangleInt2(1, 10, 9, 10), PortalDirection.WallPositiveZ, ghosts.Room);
        ghosts.Portal(new RectangleInt2(1, 11, 9, 12), PortalDirection.Floor, pit.Room);

        foreach (Room room in new[] { crossing.Room, ghosts.Room, pit.Room })
            SetTextures(room, texture);

        crossing.Add(new MoveableInstance { WadObjectId = WadMoveableId.Lara, Position = new Vector3(5.5f * Level.SectorSizeUnit, 0.0f, 1.5f * Level.SectorSizeUnit) });

        return builder.Build();
    }

    private static SectorSurface Halves(DiagonalSplit split, int main, int step)
    {
        var surface = new SectorSurface { DiagonalSplit = split };
        surface.SetHeight(main * Click);
        surface.SetHeight(split.GetApex(), step * Click);

        return surface;
    }

    // An even main half and a step half that is past it at one end of the diagonal, on each side.
    private static SectorSurface Crossing(DiagonalSplit split, int height, int atLowXEnd, int atHighXEnd)
    {
        SectorSurface surface = Halves(split, height, height);
        surface.SetStepDiagonal(atLowXEnd * Click, atHighXEnd * Click);

        return surface;
    }

    private static void SetTextures(Room room, LevelTexture texture)
    {
        for (int x = 0; x < room.NumXSectors; x++)
        {
            for (int z = 0; z < room.NumZSectors; z++)
            {
                foreach (SectorFace face in Enum.GetValues<SectorFace>())
                {
                    Tile tile = face switch
                    {
                        SectorFace.Floor or SectorFace.Ceiling => (x + z) % 2 == 0 ? Tile.Ground : Tile.OtherGround,
                        SectorFace.Floor_Triangle2 or SectorFace.Ceiling_Triangle2 => room.Sectors[x, z].Floor.DiagonalSplit != DiagonalSplit.None || room.Sectors[x, z].Ceiling.DiagonalSplit != DiagonalSplit.None
                            ? Tile.StepHalf
                            : (x + z) % 2 == 0 ? Tile.Ground : Tile.OtherGround,
                        SectorFace.Wall_Diagonal_QA or SectorFace.Wall_Diagonal_WS => Tile.Diagonal,
                        SectorFace.Wall_Diagonal_QA_Reverse or SectorFace.Wall_Diagonal_WS_Reverse => Tile.Reverse,
                        _ => Tile.Wall
                    };

                    float left = (int)tile * 64.0f;
                    room.Sectors[x, z].SetFaceTexture(face, new TextureArea
                    {
                        Texture = texture,
                        TexCoord0 = new Vector2(left + 0.5f, 63.5f),
                        TexCoord1 = new Vector2(left + 0.5f, 0.5f),
                        TexCoord2 = new Vector2(left + 63.5f, 0.5f),
                        TexCoord3 = new Vector2(left + 63.5f, 63.5f)
                    });
                }
            }
        }
    }

    // A tile for each kind of face, in a color of its own with a darker frame.
    private static void WriteTexture(string path)
    {
        (byte Red, byte Green, byte Blue)[] colors = [(150, 150, 150), (125, 125, 125), (90, 130, 200), (140, 120, 90), (210, 50, 50), (50, 190, 70)];
        ImageC image = ImageC.CreateNew(512, 64);

        for (int x = 0; x < image.Width; x++)
        {
            for (int y = 0; y < image.Height; y++)
            {
                (byte red, byte green, byte blue) = colors[Math.Min(x / 64, colors.Length - 1)];
                bool isFrame = x % 64 is < 2 or > 61 || y is < 2 or > 61;
                image.SetPixel(x, y, (byte)(isFrame ? red / 2 : red), (byte)(isFrame ? green / 2 : green), (byte)(isFrame ? blue / 2 : blue));
            }
        }

        image.SaveToFile(path);
    }

    private static string[] Shapes(Level level)
        => [.. level.ExistingRooms.SelectMany(static room => room.Sectors.Cast<Sector>(), static (room, sector) => $"{room} {Text(sector.Floor)} {Text(sector.Ceiling)} {sector.GhostBlock?.InfoMessage()}")];

    private static string Text(SectorSurface surface)
        => $"{surface.XnZp} {surface.XpZp} {surface.XpZn} {surface.XnZn} {surface.DiagonalSplit} {(surface.DiagonalSplit == DiagonalSplit.None ? string.Empty : surface.GetStepDiagonal())}";

    private static string Kind(string message)
    {
        return message.Contains("two halves that cross exactly in the middle", StringComparison.Ordinal) ? nameof(DiagonalStepIssue.MissedStep)
            : message.Contains("two halves that cross", StringComparison.Ordinal) ? nameof(DiagonalStepIssue.Crossing)
            : message.Contains("tilted step half", StringComparison.Ordinal) ? nameof(DiagonalStepIssue.OneSlopeStep)
            : message.Contains("one slope for a whole", StringComparison.Ordinal) ? nameof(DiagonalStepIssue.OneSlope)
            : message.Contains("along the other line", StringComparison.Ordinal) ? nameof(DiagonalStepIssue.ReplacedDiagonal)
            : nameof(DiagonalStepIssue.Uneven);
    }
}
