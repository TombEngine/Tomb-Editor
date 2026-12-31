using Microsoft.Extensions.DependencyInjection;
using System.Numerics;
using TestSupport;
using TombEditor.Extensions;
using TombLib;
using TombLib.Extensions;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;
using static TombEditor.Tests.Controls.Panel3D.ExtensionToolStage;
using static TombEditor.Tests.Controls.Panel3D.ViewportStage;
using SectorSide = TombEditor.Extensions.SectorSide;

namespace TombEditor.Tests.Controls.Panel3D;

/// <summary>
/// The face that a tool of an extension gets for a pixel of the view is the one that an edit paints and that a reading of the sectors names.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class ViewportToolFaceTests
{
    private const int Click = 256;
    private const int Height = 16 * Click;
    private const int Cameras = 24;
    private const int Presses = 40;

    // The parts of the texture, of which each press takes another one than the press before.
    private const int Tiles = 15 * 15;

    // A place on an edge can fall a little beside it.
    private const float Inaccuracy = 3.0f;

    [TestMethod]
    [Timeout(5 * Patience)]
    public void TheFaceUnderTheMouse_IsTheOneThatAnEditPaints()
    {
        ToolPoint? pressed = null;
        LevelEditOutcome? outcome = null;
        PickedTexture? tile = null;
        ILevelEdits? edits = null;

        LevelTool tool = Tool("Paint", async stroke =>
        {
            pressed = stroke.Press;
            outcome = await edits!.ApplyAsync(new LevelEdit("Paint", [new ChangeSector(pressed.Room, pressed.SectorX, pressed.SectorZ) { Textures = [new FaceTexture(pressed.Face!, tile)] }]));
        });

        WithTools([tool], view =>
        {
            var random = new Random(11);
            Room room = view.Room;
            IOpenLevel level = view.Rig.Provider.GetRequiredService<IOpenLevel>();
            string file = view.Workspace.Level.Settings.MakeAbsolute(view.Workspace.Level.Settings.Textures[0].Path);
            HashSet<LevelFace> met = [];
            int count = 0;

            edits = view.Rig.Provider.GetForExtension<ILevelEdits>();
            Shape(room, random);
            view.Choose(tool);

            for (int camera = 0; camera < Cameras; camera++)
            {
                Aim(view, camera, random);

                for (int press = 0; press < Presses; press++)
                {
                    nint place = ((nint)random.Next(view.Panel.ClientSize.Height) << 16) | (nint)random.Next(view.Panel.ClientSize.Width);
                    Dictionary<FaceId, TextureArea> before = GetTextures(room);
                    RoomSectors read = level.ReadSectors(view.IdOf(room))!;

                    (pressed, outcome) = (null, null);
                    tile = PickedTexture.FromRectangle(file, count % Tiles % 15 * 16, count % Tiles / 15 * 16, 16, 16) with { Blend = "Additive" };
                    Send(view.Panel, LeftDown, 1, place);
                    Send(view.Panel, LeftUp, 0, place);
                    view.WaitForWork();

                    if (pressed is null)
                        continue;

                    string message = $"{pressed}: {outcome}";

                    Assert.AreEqual((OutcomeKind.Done, 0), (outcome!.Kind, outcome.MissingFaces.Count), message);

                    // Exactly one face shows it, and that is the one under the mouse.
                    KeyValuePair<FaceId, TextureArea>[] changed = [.. GetTextures(room).Except(before)];

                    Assert.AreEqual(1, changed.Length, message);
                    Assert.IsTrue(room.Drawn.TryGet(changed[0].Key, out RoomFace drawn));
                    Assert.IsTrue(IsOn(room.Drawn, drawn, pressed.PositionInRoom), message);

                    // A reading tells the same.
                    FaceTexture[] painted = [.. level.ReadSectors(view.IdOf(room))![pressed.SectorX, pressed.SectorZ].Faces.Except(read[pressed.SectorX, pressed.SectorZ].Faces)];

                    Assert.AreEqual(1, painted.Length, message);
                    Assert.AreEqual((pressed.Face, file, "Additive"), (painted[0].Face, painted[0].Texture?.File, painted[0].Texture?.Blend), message);
                    met.Add(pressed.Face!);
                    count++;
                }
            }

            Console.WriteLine($"{count} faces, {met.Count} names: " + string.Join("; ", met.Select(static face => $"{face.Kind} {face.Half} {face.Side} {face.Part} {face.Split}").Order()));
            Assert.AreEqual(0, view.Errors.Count, string.Join(" ", view.Errors));
            Assert.AreEqual(10, met.Count(static face => face.Kind != LevelFaceKind.Wall), "The whole floor and ceiling, and their halves at each corner.");
            Assert.AreEqual(5, met.Where(static face => face.Side is not null and not SectorSide.DiagonalBack).Select(static face => face.Side).Distinct().Count(), "All sides.");

            foreach (WallPart part in Enum.GetValues<WallPart>())
                Assert.IsTrue(met.Any(face => face.Part == part), part.ToString());

            foreach (WallPart part in new[] { WallPart.BelowFloor, WallPart.AboveCeiling })
                Assert.IsTrue(met.Any(face => face.Part == part && face.Split == 1), $"A split, {part}");
        });
    }

    /// <summary>Looks at the room from outside and from its middle, and also from below, where the ceilings show.</summary>
    internal static void Aim(TestView view, int number, Random random)
    {
        Room room = view.Room;
        Vector3 target = room.WorldPos + new Vector3((random.NextSingle() * (room.NumXSectors - 2) + 1) * Level.SectorSizeUnit, Height / 2, (random.NextSingle() * (room.NumZSectors - 2) + 1) * Level.SectorSizeUnit);
        float tilt = random.NextSingle() * 1.4f * (number % 2 == 0 ? 1 : -1);
        float distance = number % 4 < 2 ? random.Next(500, 3000) : random.Next(8000, 18000);

        view.Panel.Camera = new ArcBallCamera(target, tilt, random.NextSingle() * 6.0f, -1.57f, 1.57f, distance, 10.0f, 1000000.0f, 1.0f);
        view.Panel.UpdateDisplayedCamera();
        view.Panel.CollectVisibleRooms();
    }

    /// <summary>Gives a room slopes, folds, diagonal steps, walls, diagonal walls and splits.</summary>
    internal static void Shape(Room room, Random random)
    {
        for (int x = 1; x < room.NumXSectors - 1; x++)
        {
            for (int z = 1; z < room.NumZSectors - 1; z++)
            {
                Sector sector = room.Sectors[x, z];
                var split = (DiagonalSplit)random.Next(1, 5);
                int type = random.Next(8);

                sector.Floor.SetHeight(random.Next(4) * Click);
                sector.Ceiling.SetHeight(Height - (random.Next(4) * Click));

                if (random.Next(2) == 0)
                {
                    sector.Floor.SetHeight((SectorEdge)random.Next(4), random.Next(4) * Click);
                    sector.Ceiling.SetHeight((SectorEdge)random.Next(4), Height - (random.Next(4) * Click));
                }

                if (type < 2)
                    sector.Type = SectorType.Wall;

                // A diagonal wall has the same diagonal above and below.
                if (type is 1 or 2 or 3)
                    sector.Floor.DiagonalSplit = sector.Ceiling.DiagonalSplit = split;

                sector.ExtraFloorSplits.Add(new SectorSplit(Click / 2));
                sector.ExtraCeilingSplits.Add(new SectorSplit(Height - (Click / 2)));
                sector.FixHeights();
            }
        }

        room.Rebuild(false, false);
    }

    private static Dictionary<FaceId, TextureArea> GetTextures(Room room)
        => room.Drawn.Faces.ToDictionary(static face => face.Id, face => room.Drawn.TextureOf(face));

    private static bool IsOn(RoomFaces faces, RoomFace face, Vector3 place)
    {
        Vector3[] corners = [.. Enumerable.Range(0, faces.CornerCount(face)).Select(number => faces.Positions[faces.Corner(face, number)])];

        return IsOnTriangle(corners[0], corners[1], corners[2], place) || (corners.Length == 4 && IsOnTriangle(corners[0], corners[2], corners[3], place));
    }

    private static bool IsOnTriangle(Vector3 first, Vector3 second, Vector3 third, Vector3 place)
    {
        var normal = Vector3.Normalize(Vector3.Cross(second - first, third - first));

        bool IsInside(Vector3 from, Vector3 to)
            => Vector3.Dot(Vector3.Normalize(Vector3.Cross(normal, to - from)), place - from) > -Inaccuracy;

        return float.Abs(Vector3.Dot(normal, place - first)) < Inaccuracy && IsInside(first, second) && IsInside(second, third) && IsInside(third, first);
    }
}
