using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System.Diagnostics;
using System.Numerics;
using System.Reflection;
using TestSupport;
using TombEditor.Documents;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Objects;
using TombEditor.Rendering;
using TombEditor.Settings;
using TombEditor.Tests.Controls.Panel3D;
using TombEditor.Tests.Surfaces;
using TombLib.LevelData;
using TombLib.Rendering;
using TombLib.Rendering.Graphics.Text;
using static TombEditor.Tests.Controls.Panel3D.ExtensionToolStage;
using LevelPanel = TombEditor.Controls.Panel3D.Panel3D;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// The texts and the colored sectors that extensions show: where the views draw them, whose they are, and when they go away.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class LevelMarksTests
{
    private static readonly Vector3 s_red = Vector3.UnitX;
    private static readonly Vector3 s_blue = Vector3.UnitZ;

    [TestMethod]
    [Timeout(Patience)]
    public void Texts_AreShownInTheirRoom_UntilTheExtensionShowsOthers() => WithTools([], view =>
    {
        ILevelMarks marks = view.CreateMarks();
        ILevelMarks other = view.CreateMarks();
        var place = new Vector3(1500.0f, 256.0f, 2500.0f);
        RoomId room = view.IdOf(view.Room);

        Assert.AreEqual(0, GetTexts(view).Length);

        // From the threads of the extensions.
        _ = Task.Run(() =>
        {
            marks.ShowLabels([new LevelLabel(room, place, "door_1") { Color = s_red }, new LevelLabel(new RoomId(-1), place, "nowhere"), new LevelLabel(room, place, string.Empty)]);
            other.ShowLabels([new LevelLabel(room, Vector3.Zero, "other")]);
        });

        view.WaitUntil(() => GetTexts(view).Length == 2, "The texts.");

        TextLabel[] texts = GetTexts(view);

        CollectionAssert.AreEqual(new[] { "door_1", "other" }, texts.Select(static text => text.Text).ToArray());
        Assert.AreEqual((view.Room.WorldPos + place, new Vector4(s_red, 1.0f)), (texts[0].WorldPosition, texts[0].Color));

        view.Room.Position += new TombLib.VectorInt3(0, 512, 0);
        Assert.AreEqual(view.Room.WorldPos + place, GetTexts(view)[0].WorldPosition, "It goes along with the room.");

        marks.ShowLabels([new LevelLabel(room, place, "door_2")]);
        CollectionAssert.AreEquivalent(new[] { "door_2", "other" }, GetTexts(view).Select(static text => text.Text).ToArray());
        marks.Clear();
        Assert.AreEqual("other", GetTexts(view).Single().Text, "Each extension has its own.");
    });

    [TestMethod]
    [Timeout(Patience)]
    public void LinesAndBoxes_AreLinesOfTheirRoom_UntilTheExtensionShowsOthers() => WithTools([], view =>
    {
        ILevelMarks marks = view.CreateMarks();
        ILevelMarks other = view.CreateMarks();
        var levelMarks = view.Rig.Provider.GetRequiredService<LevelMarks>();
        RoomId room = view.IdOf(view.Room);

        Assert.IsNull(levelMarks.Lines, "Without marks nothing is looked up.");
        marks.ShowLines([new LevelLine(room, Vector3.Zero, Vector3.One) { Color = s_red }, new LevelLine(new RoomId(-1), Vector3.Zero, Vector3.One), new LevelLine(room, Vector3.Zero, Vector3.One) { Views = LevelMarkViews.Map }]);
        Assert.AreEqual(new MarkLine(Vector3.Zero, Vector3.One, new Vector4(s_red, 1.0f)), levelMarks.Lines![view.Room].Single());

        other.ShowBoxes([new LevelBox(room, new Vector3(1.0f, 2.0f, 3.0f), new Vector3(10.0f, 20.0f, 30.0f))]);

        MarkLine[] edges = levelMarks.Lines![view.Room][1..];

        // Each edge is along one axis, and three edges meet at each corner.
        Assert.AreEqual(12, edges.Select(static edge => (edge.From, edge.To)).Distinct().Count());
        Assert.IsTrue(edges.All(static edge => new[] { edge.From.X != edge.To.X, edge.From.Y != edge.To.Y, edge.From.Z != edge.To.Z }.Count(static differs => differs) == 1));
        CollectionAssert.AreEqual(Enumerable.Repeat(3, 8).ToArray(), edges.SelectMany(static edge => new[] { edge.From, edge.To }).GroupBy(static corner => corner).Select(static corner => corner.Count()).ToArray());

        marks.ShowLines([]);
        Assert.AreEqual(12, levelMarks.Lines![view.Room].Length);
        other.Clear();
        Assert.IsNull(levelMarks.Lines);

        marks.ShowBoxes([new LevelBox(room, Vector3.Zero, Vector3.One)]);
        view.Workspace.Open(Level.CreateSimpleLevel(TRVersion.Game.TombEngine));
        Assert.IsNull(levelMarks.Lines);
        Assert.AreEqual(0, levelMarks.OnMap.Count + levelMarks.OnGrid.Count + levelMarks.Areas.Count);
    });

    [TestMethod]
    [Timeout(Patience)]
    public void ALineBetweenObjects_GoesWithThem_AndComesBackWithThem() => WithTools([], view =>
    {
        Level level = view.Workspace.Level;
        Room other = level.Rooms[1] = new Room(level, 6, 6, Vector3.One, "Other");
        var memo = new MemoInstance { Position = new Vector3(1500.0f, 256.0f, 1500.0f) };
        var trigger = new TriggerInstance(new TombLib.RectangleInt2(1, 1, 1, 1));
        var levelMarks = view.Rig.Provider.GetRequiredService<LevelMarks>();
        var messenger = view.Rig.Provider.GetRequiredService<IMessenger>();

        view.Room.AddObject(level, memo);
        other.AddObject(level, trigger);

        var line = new LevelLine(view.IdOf(view.Room)) { FromObject = view.IdOf(trigger), ToObject = view.IdOf(memo), Style = new LevelLineStyle { HasArrow = true } };
        ILevelMarks marks = view.CreateMarks();

        marks.ShowLines([line, line with { FromObject = new ObjectId(-5) }]);

        MarkLine shown = levelMarks.Lines![view.Room].Single();
        Assert.AreEqual((trigger, memo, line.Style), ((TriggerInstance)shown.FromObject!, (MemoInstance)shown.ToObject!, shown.Style));

        view.Workspace.Get<ObjectDeletion>().Delete([memo]);
        Assert.IsFalse(levelMarks.Lines is { } left && left[view.Room].Any(mark => mark.TryGetEnds(view.Room, out _, out _)));

        view.Workspace.Undo.Undo();
        Assert.IsTrue(levelMarks.Lines![view.Room].Single().TryGetEnds(view.Room, out _, out _));

        // The object is still in the room, which is gone.
        level.Rooms[1] = null;
        messenger.Send(new RoomListChangedMessage());
        Assert.IsNull(levelMarks.Lines);
        level.Rooms[1] = other;
        messenger.Send(new RoomListChangedMessage());
        Assert.AreSame(trigger, levelMarks.Lines![view.Room].Single().FromObject);

        marks.Clear();
        messenger.Send(new RoomListChangedMessage());
        Assert.IsNull(levelMarks.Lines);
    });

    [TestMethod]
    [Timeout(Patience)]
    public void ALineOfARoomOutOfThePicture_IsDrawnInTheView() => WithTools([], view =>
    {
        LevelPanel panel = view.Panel;
        var device = new RecordingDevice();
        const BindingFlags Members = BindingFlags.Instance | BindingFlags.NonPublic;
        FieldInfo rendererField = typeof(LevelPanel).GetField("_levelRenderer", Members)!;

        rendererField.SetValue(panel, new LevelRenderer(device, (WadSceneGeometry)typeof(LevelPanel).GetField("_wadGeometry", Members)!.GetValue(panel)!));
        view.CreateMarks().ShowLines([new LevelLine(view.IdOf(view.Room), Vector3.Zero, new Vector3(100 * Level.SectorSizeUnit, 0.0f, 0.0f))]);

        // Somewhere far away the camera looks past all rooms.
        Vector3[] places = [Vector3.UnitX, -Vector3.UnitX, Vector3.UnitZ, -Vector3.UnitZ];

        Assert.IsTrue(places.Any(place =>
        {
            panel.Camera.Target = place * 500 * Level.SectorSizeUnit;
            panel.UpdateDisplayedCamera();

            return panel.CollectVisibleRooms().Length == 0;
        }));

        typeof(LevelPanel).GetMethod("DrawLevel", Members)!.Invoke(panel, [device]);
        CollectionAssert.Contains(device.Drawn.ToArray(), "EditorGeometryVertices");
    });

    [TestMethod]
    [Timeout(Patience)]
    public void TooManyMarks_OrOnesWithoutAPlace_AreRefusedAndChangeNothing() => WithTools([], view =>
    {
        ILevelMarks marks = view.CreateMarks();
        var levelMarks = view.Rig.Provider.GetRequiredService<LevelMarks>();
        RoomId room = view.IdOf(view.Room);
        var line = new LevelLine(room, Vector3.Zero, Vector3.One);
        var box = new LevelBox(room, Vector3.Zero, Vector3.One);
        var label = new LevelLabel(room, Vector3.Zero, "door");
        var nowhere = new Vector3(float.NaN, 0.0f, 0.0f);

        marks.ShowLines([line]);
        marks.ShowLabels([label]);
        Assert.ThrowsException<ArgumentException>(() => marks.ShowLines([.. Enumerable.Repeat(line, 5001)]));
        Assert.ThrowsException<ArgumentException>(() => marks.ShowBoxes([.. Enumerable.Repeat(box, 5001)]));
        Assert.ThrowsException<ArgumentException>(() => marks.ShowLabels([.. Enumerable.Repeat(label, 5001)]));
        Assert.ThrowsException<ArgumentException>(() => marks.ShowLines([line with { To = nowhere }]));
        Assert.ThrowsException<ArgumentException>(() => marks.ShowBoxes([box with { Corner = nowhere }]));
        Assert.ThrowsException<ArgumentException>(() => marks.ShowLabels([label with { PositionInRoom = nowhere }]));
        Assert.ThrowsException<ArgumentException>(() => marks.ShowLines([null!]));

        foreach (float width in new[] { 0.0f, 51.0f, float.NaN })
            Assert.ThrowsException<ArgumentException>(() => marks.ShowLines([line with { Style = new LevelLineStyle { Width = width } }]), $"{width}");

        Assert.AreEqual((1, 1), (levelMarks.Lines![view.Room].Length, levelMarks.Labels[view.Room].Count));

        marks.ShowLabels([.. Enumerable.Repeat(label, 5000)]);
        Assert.AreEqual(5000, levelMarks.Labels[view.Room].Count);
        marks.ShowBoxes([.. Enumerable.Repeat(box, 5000)]);
        Assert.AreEqual(60001, levelMarks.Lines![view.Room].Length);
    });

    [TestMethod]
    [Timeout(Patience)]
    public void ColoredSectors_TakeTheirColorInAllViews_UntilTheyAreTakenAway() => WithTools([], view =>
    {
        ILevelMarks marks = view.CreateMarks();
        ILevelMarks other = view.CreateMarks();
        RoomId room = view.IdOf(view.Room);
        string before = GetColors(view);

        marks.ShowSectors([new SectorMark(room, new SectorArea(1, 1, 2, 2), s_red), new SectorMark(room, new SectorArea(-5, 3, int.MaxValue, int.MaxValue), s_red), new SectorMark(new RoomId(-1), new SectorArea(0, 0, 9, 9), s_red)]);
        other.ShowSectors([new SectorMark(room, new SectorArea(2, 2, 1, 1), s_blue), new SectorMark(room, new SectorArea(50, 50, 1, 1), s_blue), new SectorMark(room, new SectorArea(1, 1, 0, 3), s_blue)]);

        Assert.AreEqual(new Vector4(s_red, 1.0f), GetColor(view, 1, 1));
        Assert.AreEqual(new Vector4(s_blue, 1.0f), GetColor(view, 2, 2), "The last mark counts.");
        Assert.AreEqual(new Vector4(s_red, 1.0f), GetColor(view, 0, 4));
        Assert.AreNotEqual(new Vector4(s_red, 1.0f), GetColor(view, 4, 1));

        marks.Clear();
        Assert.AreEqual(new Vector4(s_blue, 1.0f), GetColor(view, 2, 2));
        other.Clear();
        Assert.AreEqual(before, GetColors(view));
        Assert.IsNull(view.Coloring.FindMark, "Without marks nothing is asked for.");
    });

    [TestMethod]
    [Timeout(Patience)]
    public void AnotherLevel_TakesTheMarksAway() => WithTools([], view =>
    {
        ILevelMarks marks = view.CreateMarks();
        RoomId room = view.IdOf(view.Room);
        string saved = view.Save();

        Show();
        Assert.AreEqual(1, GetTexts(view).Length);
        Assert.AreEqual(saved, view.Save(), "They are no part of the level.");
        Assert.IsFalse(view.Workspace.Undo.UndoPossible || view.Workspace.Document.HasUnsavedChanges);

        view.Workspace.Open(Level.CreateSimpleLevel(TRVersion.Game.TombEngine));
        Assert.AreEqual(0, GetTexts(view).Length);
        Assert.IsNull(view.Coloring.FindMark);

        Show();
        Assert.AreEqual(0, GetTexts(view).Length, "The room is of the level before.");
        Assert.IsNull(view.Coloring.FindMark);

        void Show()
        {
            marks.ShowLabels([new LevelLabel(room, Vector3.Zero, "door")]);
            marks.ShowSectors([new SectorMark(room, new SectorArea(1, 1, 1, 1), s_red)]);
        }
    });

    // An extension may show marks while it holds something that the UI thread waits for.
    [TestMethod]
    [Timeout(Patience)]
    public void WhileTheUserInterfaceIsBusy_NoCallWaits_AndOnlyTheLastOneIsSeen() => WithTools([], view =>
    {
        ILevelMarks marks = view.CreateMarks();
        RoomId room = view.IdOf(view.Room);
        var messenger = view.Rig.Provider.GetRequiredService<IMessenger>();
        int changes = 0;

        messenger.Register<LevelMarksChangedMessage>(this, (_, _) => changes++);
        ShowFromAnotherThread();
        Assert.AreEqual(0, GetTexts(view).Length);
        Assert.IsNull(view.Coloring.FindMark);

        view.WaitUntil(() => changes > 0, "The marks.");
        SurfaceRig.Pump();
        Assert.AreEqual("door 99", GetTexts(view).Single().Text);
        Assert.AreEqual(1, changes);
        Assert.AreEqual(new Vector4(s_red, 1.0f), GetColor(view, 1, 1), "The texts do not take the place of the colors.");

        // What the UI thread shows itself is newer.
        ShowFromAnotherThread();
        marks.Clear();
        SurfaceRig.Pump();
        Assert.AreEqual(0, GetTexts(view).Length);
        Assert.IsNull(view.Coloring.FindMark);

        ShowFromAnotherThread();
        view.Workspace.Open(Level.CreateSimpleLevel(TRVersion.Game.TombEngine));
        SurfaceRig.Pump();
        Assert.AreEqual(0, GetTexts(view).Length, "The room is of the level before.");
        Assert.IsNull(view.Coloring.FindMark);

        void ShowFromAnotherThread()
            => Assert.IsTrue(Task.Run(() =>
            {
                marks.ShowSectors([new SectorMark(room, new SectorArea(1, 1, 1, 1), s_red)]);

                for (int number = 0; number < 100; number++)
                    marks.ShowLabels([new LevelLabel(room, Vector3.Zero, "door " + number)]);
            }).Wait(Patience / 4));
    });

    [TestMethod]
    [Timeout(Patience)]
    public void AMissingMark_IsRefusedWhereItIsGiven() => WithTools([], view =>
    {
        ILevelMarks marks = view.CreateMarks();
        RoomId room = view.IdOf(view.Room);

        // A fault on the UI thread would come out of the pump.
        Task.Run(() =>
        {
            Assert.ThrowsException<ArgumentException>(() => marks.ShowLabels([new LevelLabel(room, Vector3.Zero, "door"), null!]));
            Assert.ThrowsException<ArgumentException>(() => marks.ShowSectors([new SectorMark(room, new SectorArea(1, 1, 1, 1), s_red), null!]));
        }).Wait();

        SurfaceRig.Pump();
        Assert.AreEqual(0, GetTexts(view).Length);
        Assert.IsNull(view.Coloring.FindMark);
    });

    // A frame may take 16 ms, and the texts are a small part of it.
    [TestMethod]
    [Timeout(Patience)]
    public void ThousandsOfTexts_CostAFrameLittleTimeAndNoMemory() => WithTools([], view =>
    {
        const int Count = 5000;
        const int Frames = 100;

        RoomId room = view.IdOf(view.Room);
        LevelLabel[] labels = [.. Enumerable.Range(0, Count).Select(number => new LevelLabel(room, new Vector3(number), "door " + number))];
        ILevelMarks marks = view.CreateMarks();
        long before = GC.GetTotalMemory(forceFullCollection: true);

        marks.ShowLabels(labels);

        long kept = GC.GetTotalMemory(forceFullCollection: true) - before;

        Assert.AreEqual(Count, GetTexts(view).Length);

        // The first ones may still compile and grow the list.
        for (int frame = 0; frame < Frames; frame++)
            view.Panel.BuildSceneLabels(view.Panel.CollectVisibleRooms(), out _);

        List<double> times = [];
        long allocated = GC.GetAllocatedBytesForCurrentThread();

        for (int frame = 0; frame < Frames; frame++)
        {
            long start = Stopwatch.GetTimestamp();

            view.Panel.BuildSceneLabels(view.Panel.CollectVisibleRooms(), out _);
            times.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        }

        allocated = (GC.GetAllocatedBytesForCurrentThread() - allocated) / Frames;

        double time = times.Order().ElementAt(times.Count / 2);

        Console.WriteLine($"{Count} texts: {time:F2} ms and {allocated} bytes for the labels of a frame, {kept / 1024} KB kept");
        Assert.IsTrue(time < 8.0, $"The labels of a frame take {time:F2} ms.");
        Assert.IsTrue(allocated < 1024, $"The labels of a frame take {allocated} bytes.");
        Assert.IsTrue(kept < Count * 200, $"The view keeps {kept} bytes.");
        GC.KeepAlive(labels);
    });

    [TestMethod]
    [Timeout(Patience)]
    public void AFrame_CreatesNothingForTheTexts() => WithTools([], view =>
    {
        view.CreateMarks().ShowLabels([.. Enumerable.Range(0, 100).Select(number => new LevelLabel(view.IdOf(view.Room), new Vector3(number), "door"))]);
        Assert.AreEqual(100, GetTexts(view).Length);

        // The first ones may still compile and grow the list.
        for (int frame = 0; frame < 100; frame++)
            view.Panel.BuildSceneLabels(view.Panel.CollectVisibleRooms(), out _);

        long before = GC.GetAllocatedBytesForCurrentThread();

        for (int frame = 0; frame < 100; frame++)
            view.Panel.BuildSceneLabels(view.Panel.CollectVisibleRooms(), out _);

        Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before);
    });

    private static TextLabel[] GetTexts(TestView view)
        => [.. view.Panel.BuildSceneLabels(view.Panel.CollectVisibleRooms(), out _).Where(static label => !label.ScreenSpace)];

    private static Vector4 GetColor(TestView view, int x, int z)
        => view.Coloring.GetColors(ViewColorScheme.Read(view.Workspace.Settings), view.Room, x, z, false)!.First(static color => color.Shape == SectorColoringShape.Rectangle).Color;

    private static string GetColors(TestView view)
        => string.Join(" ", Enumerable.Range(0, view.Room.NumXSectors).SelectMany(x => Enumerable.Range(0, view.Room.NumZSectors).Select(z => GetColor(view, x, z))));
}
