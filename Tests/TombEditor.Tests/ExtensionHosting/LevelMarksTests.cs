using Microsoft.Extensions.DependencyInjection;
using System.Numerics;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Settings;
using TombEditor.Tests.Controls.Panel3D;
using TombLib.LevelData;
using TombLib.Rendering;
using TombLib.Rendering.Graphics.Text;
using static TombEditor.Tests.Controls.Panel3D.ExtensionToolStage;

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
        Task shown = Task.Run(() =>
        {
            marks.ShowLabels([new LevelLabel(room, place, "door_1") { Color = s_red }, new LevelLabel(new RoomId(-1), place, "nowhere"), new LevelLabel(room, place, string.Empty)]);
            other.ShowLabels([new LevelLabel(room, Vector3.Zero, "other")]);
        });

        view.WaitUntil(() => shown.IsCompleted, "The texts.");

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
