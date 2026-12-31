using Microsoft.Extensions.DependencyInjection;
using System.Diagnostics;
using System.Numerics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TestSupport;
using TombEditor.Documents;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Features.DockableViews.SectorOptionsPanel;
using TombEditor.Features.Map2D;
using TombEditor.Navigation;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Surfaces;
using TombLib;
using TombLib.Extensions;
using TombLib.LevelData;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// The texts, lines, boxes and colored sectors of extensions on the 2D map and in the 2D grid.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class FlatMarksTests
{
    private const int Width = 480;
    private const int Height = 400;
    private const float Sector = Level.SectorSizeUnit;

    private static readonly Vector3 s_red = Vector3.UnitX;
    private static readonly Vector3 s_blue = Vector3.UnitZ;

    [TestMethod]
    public void TheMap_ShowsEachKindOfMark_WhereItIs()
        => WithViews((stage, map, _) =>
        {
            ILevelMarks marks = stage.Marks;
            Room room = stage.Room;
            string before = Snapshot(map).Text;

            marks.ShowBoxes([new LevelBox(stage.Id, new Vector3(2 * Sector, 0.0f, 2 * Sector), new Vector3(5 * Sector, 300.0f, 6 * Sector)) { Color = s_red }]);

            Picture picture = Snapshot(map);

            AssertColor(Colors.Red, picture, OnMap(2.0f, 4.0f));
            AssertColor(Colors.Red, picture, OnMap(5.0f, 3.0f));
            AssertColor(Colors.Red, picture, OnMap(3.0f, 6.0f));
            Assert.AreNotEqual(Colors.Red, picture.At(OnMap(3.5f, 4.0f)), "Only the edges.");

            // It goes along with the room.
            room.Position += new VectorInt3(3, 0, 0);
            map.InvalidateVisual();
            AssertColor(Colors.Red, Snapshot(map), OnMap(2.0f, 4.0f));
            room.Position -= new VectorInt3(3, 0, 0);

            marks.ShowBoxes([]);
            marks.ShowLines([new LevelLine(stage.Id, new Vector3(-4 * Sector, 0.0f, 3.5f * Sector), new Vector3(4 * Sector, 0.0f, 3.5f * Sector)) { Color = s_blue }]);
            picture = Snapshot(map);
            AssertColor(Colors.Blue, picture, OnMap(-3.0f, 3.5f));
            AssertColor(Colors.Blue, picture, OnMap(3.0f, 3.5f));

            marks.ShowLines([]);
            marks.ShowSectors([new SectorMark(stage.Id, new SectorArea(2, 2, 2, 1), s_blue)]);
            picture = Snapshot(map);
            Assert.IsTrue(picture.At(OnMap(3.5f, 2.5f)).B > 150, "The sectors are blue.");
            Assert.AreNotEqual(Colors.Blue, picture.At(OnMap(3.5f, 2.5f)), "The room shines through.");
            Assert.IsTrue(picture.At(OnMap(4.5f, 2.5f)).B < 150);

            marks.ShowSectors([]);
            marks.ShowLabels([new LevelLabel(stage.Id, new Vector3(3 * Sector, 0.0f, 3 * Sector), "IIIIIIII") { Color = s_red }]);
            Assert.AreEqual(before, Snapshot(map).Text, "A text is for the 3D view, unless the extension says otherwise.");
            marks.ShowLabels([new LevelLabel(stage.Id, new Vector3(3 * Sector, 0.0f, 3 * Sector), "IIIIIIII") { Color = s_red, Views = LevelMarkViews.Map }]);
            Assert.AreNotEqual(before, Snapshot(map).Text);

            marks.Clear();
            Assert.AreEqual(before, Snapshot(map).Text);

            Point OnMap(float x, float z)
                => map.ToVisualCoord(new Vector2(room.SectorPos.X + x, room.SectorPos.Y + z));
        });

    [TestMethod]
    public void AnArrowBetweenObjects_IsDrawnFromAbove_AndFollowsThem()
        => WithViews((stage, map, _) =>
        {
            Room room = stage.Room;
            var from = new MemoInstance { Position = new Vector3(1.5f, 0.0f, 3.5f) * Sector };
            var to = new MemoInstance { Position = new Vector3(6.5f, 0.0f, 3.5f) * Sector };

            room.AddObject(stage.Workspace.Level, from);
            room.AddObject(stage.Workspace.Level, to);
            stage.Marks.ShowLines([new LevelLine(stage.Id) { FromObject = stage.IdOf(from), ToObject = stage.IdOf(to), Color = s_red, Style = new LevelLineStyle { HasArrow = true, Width = 4 } }]);

            Picture picture = Snapshot(map);
            Point tip = At(6.5f, 3.5f);

            AssertColor(Colors.Red, picture, At(3.0f, 3.5f));
            Assert.IsTrue(CountRed(picture, tip.X - 10) > CountRed(picture, tip.X - 40), "The head is wider than the line.");
            Assert.IsTrue(CountRed(picture, tip.X - 40) >= 3);

            to.Position += new Vector3(0.0f, 0.0f, 2.0f * Sector);
            stage.Workspace.Document.AnnounceObjectChange(to, ObjectChangeType.Change);
            AssertColor(Colors.Red, Snapshot(map), At(4.0f, 4.5f));

            Point At(float x, float z)
                => map.ToVisualCoord(new Vector2(room.SectorPos.X + x, room.SectorPos.Y + z));

            int CountRed(Picture shown, double x)
                => Enumerable.Range((int)tip.Y - 15, 31).Count(y => shown.At(new Point(x, y)) is { R: > 200, G: < 90, B: < 90 });
        });

    [TestMethod]
    public void TheGrid_ShowsTheMarksOfItsRoom()
        => WithViews((stage, _, grid) =>
        {
            ILevelMarks marks = stage.Marks;
            RoomId other = stage.IdOf(stage.Workspace.Level.Rooms[1]!);
            string before = Snapshot(grid).Text;

            marks.ShowLines([new LevelLine(other, Vector3.Zero, new Vector3(4 * Sector)) { Color = s_red }]);
            Assert.AreEqual(before, Snapshot(grid).Text, "Another room.");

            LevelLine line = new(stage.Id, new Vector3(0.0f, 0.0f, 3.5f * Sector), new Vector3(10 * Sector, 0.0f, 3.5f * Sector)) { Color = s_red };

            marks.ShowLines([line with { Views = LevelMarkViews.View3D | LevelMarkViews.Map }]);
            Assert.AreEqual(before, Snapshot(grid).Text, "Another view.");

            marks.ShowLines([line]);

            string withLine = Snapshot(grid).Text;

            Assert.AreNotEqual(before, withLine);

            // Without a color it is one that can be seen on a floor.
            marks.ShowLines([line with { Color = null }]);
            Assert.IsFalse(Snapshot(grid).Text == before || Snapshot(grid).Text == withLine);
            marks.Clear();
            Assert.AreEqual(before, Snapshot(grid).Text);
        });

    [TestMethod]
    [DataRow(1e7f)]
    [DataRow(1e12f)]
    [DataRow(1e20f)]
    [DataRow(1e30f)]
    [DataRow(float.MaxValue)]
    public void AMarkThatIsExtremelyLong_LeavesTheOthersAndCrossesTheView(float far)
        => WithViews((stage, map, grid) =>
        {
            LevelLine near = new(stage.Id, new Vector3(1 * Sector, 0.0f, 1 * Sector), new Vector3(6 * Sector, 0.0f, 5 * Sector)) { Color = s_red };
            LevelLine past = near with { From = new Vector3(-far, 0.0f, -far * 0.9f), To = new Vector3(-far * 0.5f, 0.0f, far) };
            LevelLine across = near with { From = new Vector3(-far, 0.0f, 3 * Sector), To = new Vector3(far, 0.0f, 3.1f * Sector) };

            foreach (FrameworkElement view in new FrameworkElement[] { map, grid })
            {
                stage.Marks.Clear();
                stage.Marks.ShowLines([near]);

                Picture alone = Snapshot(view);

                stage.Marks.ShowLines([near, past]);
                Assert.AreEqual(alone.Text, Snapshot(view).Text, "The long line is outside of the view.");

                stage.Marks.ShowLines([near, across]);

                Picture both = Snapshot(view);

                Assert.IsTrue(alone.Reds.All(both.Reds.Contains), "The other line is still there.");
                Assert.IsTrue(both.Reds.Count > alone.Reds.Count + (Width / 2), "The long line crosses the view.");

                stage.Marks.ShowLines([near]);
                stage.Marks.ShowBoxes([new LevelBox(stage.Id, new Vector3(-far, 0.0f, 2 * Sector), new Vector3(far, 0.0f, far)) { Color = s_red }]);
                both = Snapshot(view);
                Assert.IsTrue(alone.Reds.All(both.Reds.Contains));
                Assert.IsTrue(both.Reds.Count > alone.Reds.Count + (Width / 2), "The edge of the box crosses the view.");
            }
        });

    [TestMethod]
    public void ALineThatLeavesTheView_IsDrawnWhereItIs()
        => WithViews((stage, map, _) =>
        {
            LevelLine line = new(stage.Id, new Vector3(4 * Sector, 0.0f, 4 * Sector), new Vector3(104 * Sector, 0.0f, 54 * Sector)) { Color = s_red };

            stage.Marks.ShowLines([line]);

            Picture picture = Snapshot(map);
            Room room = stage.Room;
            Point start = map.ToVisualCoord(new Vector2(room.SectorPos.X + 4.0f, room.SectorPos.Y + 4.0f));

            // The depth bar is at the right side.
            for (double x = start.X + 2.0; x < Width - 70.0; x += 5.0)
                AssertColor(Colors.Red, picture, new Point(x, start.Y - ((x - start.X) / 2.0)));
        });

    [TestMethod]
    public void ColoredSectorsOfARoomThatGetsSmaller_StayInIt()
        => WithViews((stage, map, _) =>
        {
            stage.Marks.ShowSectors([new SectorMark(stage.Id, new SectorArea(0, 0, 10, 8), s_blue), new SectorMark(stage.Id, new SectorArea(7, 6, 2, 1), s_blue)]);

            Room room = stage.Room;
            Point outside = map.ToVisualCoord(new Vector2(room.SectorPos.X + 7.5f, room.SectorPos.Y + 6.5f));
            Point inside = map.ToVisualCoord(new Vector2(room.SectorPos.X + 2.5f, room.SectorPos.Y + 2.5f));

            Assert.IsTrue(Snapshot(map).At(outside).B > 150);
            Assert.AreEqual(OutcomeKind.Done, stage.Edits.ApplyAsync(new LevelEdit("Smaller", [new ResizeRoom(stage.Id, new SectorArea(0, 0, 5, 5))])).GetAwaiter().GetResult().Kind);
            map.InvalidateVisual();

            Picture smaller = Snapshot(map);

            Assert.IsTrue(smaller.At(inside).B > 150);
            stage.Marks.ShowSectors([]);
            Assert.AreEqual(Snapshot(map).At(outside), smaller.At(outside));
        });

    [TestMethod]
    public void ThousandsOfMarks_AreDrawnQuickly()
        => WithViews((stage, map, _) =>
        {
            LevelLine[] lines = [.. Enumerable.Range(0, 5000).Select(number => new LevelLine(stage.Id, new Vector3(number), new Vector3(9 * Sector - number, 0.0f, number)))];
            LevelLabel[] labels = [.. Enumerable.Range(0, 1000).Select(number => new LevelLabel(stage.Id, new Vector3(number * 5), "door " + number) { Views = LevelMarkViews.Map })];
            double empty = Measure();

            stage.Marks.ShowLines(lines);

            double withLines = Measure();

            stage.Marks.ShowLines([]);
            stage.Marks.ShowLabels(labels);

            // The median leaves out the first time, which shapes the texts.
            double withTexts = Measure();

            Console.WriteLine($"The map without marks: {empty:F1} ms, with 5000 lines: {withLines:F1} ms, with 1000 texts: {withTexts:F1} ms");
            Assert.IsTrue(withLines - empty < 100.0, $"The lines take {withLines - empty:F1} ms.");
            Assert.IsTrue(withTexts - empty < 100.0, $"The texts take {withTexts - empty:F1} ms.");

            double Measure()
            {
                var times = new List<double>();

                for (int i = 0; i < 9; i++)
                {
                    long start = Stopwatch.GetTimestamp();

                    map.InvalidateVisual();
                    map.UpdateLayout();
                    times.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
                }

                return times.Order().ElementAt(times.Count / 2);
            }
        });

    // The line can be a pixel beside the place.
    private static void AssertColor(Color expected, Picture picture, Point place)
    {
        for (int x = -1; x <= 1; x++)
        {
            for (int y = -1; y <= 1; y++)
            {
                if (picture.At(place + new System.Windows.Vector(x, y)) == expected)
                    return;
            }
        }

        Assert.Fail($"There is no {expected} at {place}, but {picture.At(place)}.");
    }

    private static void WithViews(Action<Stage, Panel2DMap, Panel2DGrid> body)
        => StaUiThread.Run(() =>
        {
            using SurfaceRig rig = SurfaceRig.Create();
            Workspace workspace = rig.Workspace;
            var room = new Room(workspace.Level, 10, 8, Vector3.One) { Position = new VectorInt3(43, 0, 44) };

            Array.Clear(workspace.Level.Rooms);
            workspace.Level.Rooms[0] = room;
            workspace.Level.Rooms[1] = new Room(workspace.Level, 6, 6, Vector3.One) { Position = new VectorInt3(5, 0, 5) };
            workspace.Get<RoomNavigation>().SelectRoom(room);

            using Panel2DMap map = workspace.Attached(new Panel2DMap { Width = Width, Height = Height });
            using var grid = new Panel2DGrid { Width = Width, Height = Height };

            TestPanels.Of(workspace).Attach(grid);
            workspace.Document.AnnounceGameVersionChange();

            foreach (FrameworkElement view in new FrameworkElement[] { map, grid })
            {
                VisualTreeHelper.SetRootDpi(view, new DpiScale(1.0, 1.0));
                view.Measure(new Size(Width, Height));
                view.Arrange(new Rect(0.0, 0.0, Width, Height));
                view.UpdateLayout();
            }

            grid.Room = room;
            map.ViewScale = 20.0f;
            map.ViewPosition = new Vector2(48.0f, 48.0f);
            map.InvalidateVisual();
            body(new Stage(rig, room), map, grid);
        });

    // It draws again only when it asked for that.
    private static Picture Snapshot(FrameworkElement view)
    {
        view.UpdateLayout();

        var bitmap = new RenderTargetBitmap(Width, Height, 96.0, 96.0, PixelFormats.Pbgra32);

        bitmap.Render(view);

        return new Picture(bitmap);
    }

    private sealed class Stage(SurfaceRig rig, Room room)
    {
        public Workspace Workspace => rig.Workspace;

        public Room Room => room;

        public RoomId Id => IdOf(room);

        public ILevelMarks Marks { get; } = rig.Provider.GetRequiredService<LevelMarks>().CreateMarks();

        public ILevelEdits Edits => rig.Provider.GetForExtension<ILevelEdits>();

        public ObjectId IdOf(ObjectInstance wanted)
            => rig.Provider.GetRequiredService<LevelIds>().GetId(wanted);

        public RoomId IdOf(Room wanted)
            => rig.Provider.GetRequiredService<LevelIds>().GetId(wanted);
    }

    private sealed class Picture
    {
        private readonly byte[] _pixels = new byte[Width * Height * 4];

        public Picture(BitmapSource bitmap)
            => bitmap.CopyPixels(_pixels, Width * 4, 0);

        public string Text => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(_pixels));

        /// <summary>Gets the places of the pixels that are red.</summary>
        public HashSet<int> Reds => [.. Enumerable.Range(0, Width * Height).Where(place => _pixels[(place * 4) + 2] > 180 && _pixels[(place * 4) + 1] < 90 && _pixels[place * 4] < 90)];

        public Color At(Point place)
        {
            int start = (((int)place.Y * Width) + (int)place.X) * 4;

            return Color.FromRgb(_pixels[start + 2], _pixels[start + 1], _pixels[start]);
        }
    }
}
