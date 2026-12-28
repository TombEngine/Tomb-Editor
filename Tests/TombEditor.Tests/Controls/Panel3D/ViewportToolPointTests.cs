using System.Numerics;
using TombEditor.Extensions;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using static TombEditor.Tests.Controls.Panel3D.ExtensionToolStage;
using static TombEditor.Tests.Controls.Panel3D.ViewportStage;

namespace TombEditor.Tests.Controls.Panel3D;

/// <summary>
/// The place that a tool of an extension gets for a pixel of the view.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class ViewportToolPointTests
{
    private const int Cameras = 12;
    private const int Presses = 60;

    // A place on an edge can fall a little beside it.
    private const float Inaccuracy = 3.0f;

    [TestMethod]
    [Timeout(5 * Patience)]
    [DataRow(false)]
    [DataRow(true)]
    public void RandomPresses_FromAllSides_LieOnTheSectorThatTheyName(bool isBrush)
    {
        List<ToolPoint> points = [];

        LevelTool tool = Tool("Paint", stroke =>
        {
            points.Add(stroke.Press);

            return Task.CompletedTask;
        }) with { AllRooms = true, Shape = isBrush ? new FloorBrush(300.0f) : null };

        WithTools([tool], view =>
        {
            var random = new Random(5);
            Dictionary<RoomId, Room> rooms = view.Workspace.Level.ExistingRooms.ToDictionary(view.IdOf);
            Room other = rooms.Values.First(room => room != view.Room);

            foreach (Room room in rooms.Values)
                Roughen(room, random);

            view.Panel.ShowAllRooms = true;
            view.Panel.CollectVisibleRooms();
            view.Choose(tool);

            for (int camera = 0; camera < Cameras; camera++)
            {
                Room target = camera % 2 == 0 ? view.Room : other;

                view.Panel.Camera = new ArcBallCamera(target.WorldPos + target.GetLocalCenter(), random.NextSingle() * 1.4f, random.NextSingle() * 6.0f, -1.57f, 1.57f, random.Next(3000, 18000), 10.0f, 1000000.0f, 1.0f);
                view.Panel.UpdateDisplayedCamera();
                view.Panel.CollectVisibleRooms();

                for (int press = 0; press < Presses; press++)
                {
                    nint place = ((nint)random.Next(view.Panel.ClientSize.Height) << 16) | (nint)random.Next(view.Panel.ClientSize.Width);

                    Send(view.Panel, LeftDown, 1, place);
                    Send(view.Panel, LeftUp, 0, place);
                    view.WaitForWork();
                }
            }

            ToolPoint[] wrong = [.. points.Where(point => !IsOnItsSector(point, rooms[point.Room]))];

            Console.WriteLine($"{Cameras * Presses} presses, {points.Count} points: " + string.Join(", ", points.GroupBy(static point => point.Face?.Kind).Select(static group => $"{group.Key} {group.Count()}")));
            Assert.AreEqual(0, view.Errors.Count, string.Join(" ", view.Errors));
            Assert.AreEqual(0, wrong.Length, string.Join("\n", wrong.Take(8)));
            Assert.IsTrue(!isBrush || points.All(static point => point.Face == LevelFace.Floor), "A brush lies on the whole floor, also on one with halves.");
            Assert.IsTrue(points.Count > 100 && points.Select(static point => point.Room).Distinct().Count() > 1, "The presses hit too little to tell anything.");
        });
    }

    // Steps, diagonal steps and walls of random heights.
    private static void Roughen(Room room, Random random)
    {
        for (int x = 1; x < room.NumXSectors - 1; x++)
        {
            for (int z = 1; z < room.NumZSectors - 1; z++)
            {
                Sector sector = room.Sectors[x, z];

                for (SectorEdge edge = 0; edge < SectorEdge.Count; edge++)
                    sector.Floor.SetHeight(edge, random.Next(4) * 256);

                if (random.Next(5) == 0)
                    sector.Floor.DiagonalSplit = (DiagonalSplit)random.Next(1, 5);

                if (random.Next(12) == 0)
                    sector.Type = SectorType.Wall;

                sector.FixHeights();
            }
        }

        room.Rebuild(false, false);
    }

    private static bool IsOnItsSector(ToolPoint point, Room room)
    {
        if (point.SectorX < 0 || point.SectorZ < 0 || point.SectorX >= room.NumXSectors || point.SectorZ >= room.NumZSectors)
            return false;

        Sector sector = room.Sectors[point.SectorX, point.SectorZ];

        return IsBetween(point.PositionInRoom.X, point.SectorX * Level.SectorSizeUnit, (point.SectorX + 1) * Level.SectorSizeUnit)
            && IsBetween(point.PositionInRoom.Z, point.SectorZ * Level.SectorSizeUnit, (point.SectorZ + 1) * Level.SectorSizeUnit)
            && Vector3.Distance(point.Position - room.WorldPos, point.PositionInRoom) < 0.1f
            && point.Face?.Kind switch
            {
                LevelFaceKind.Floor => IsBetween(point.PositionInRoom.Y, sector.Floor.Min, sector.Floor.Max),
                LevelFaceKind.Ceiling => IsBetween(point.PositionInRoom.Y, sector.Ceiling.Min, sector.Ceiling.Max),
                _ => true
            };
    }

    private static bool IsBetween(float value, float low, float high)
        => value >= low - Inaccuracy && value <= high + Inaccuracy;
}
