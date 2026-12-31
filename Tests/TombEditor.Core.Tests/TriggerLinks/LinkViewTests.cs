using CommunityToolkit.Mvvm.Messaging;
using System.Numerics;
using TombEditor.Documents;
using TombEditor.Extensions;
using TombEditor.Modes;
using TombEditor.Settings;
using TombLib;
using TombLib.LevelData;
using TombLib.Rendering;
using static TombEditor.Tests.TriggerLinks.LinkIndexTests;
using static TombEditor.Tests.TriggerLinks.LinkRig;

namespace TombEditor.Tests.TriggerLinks;

/// <summary>When the links are there, how they look, and what they cost.</summary>
[TestClass]
[DoNotParallelize]
public sealed class LinkViewTests
{
    private static readonly RectangleInt2 s_sector = new(1, 1, 1, 1);
    private static readonly Vector3 s_schemeColor = ToVector(ColorScheme.Default.ColorTrigger);

    [TestMethod]
    public void ALinkIsAnArrowInTheColorOfTheTriggers_AndTheTriggerHasAnOutline()
    {
        Level level = Level.CreateSimpleLevel();
        (MoveableInstance door, TriggerInstance trigger) = AddDoor(level);
        using var rig = new LinkRig(level);

        AssertLinks(rig.Find(door), (trigger, door));
        Assert.AreEqual(5, rig.Marks.Lines.Count, "The arrow and four sides.");

        foreach (LevelLine line in rig.Marks.Lines)
        {
            Assert.AreEqual((s_schemeColor, LevelMarkViews.View3D), (line.Color!.Value, line.Views));
            Assert.AreEqual(line.FromObject is not null, line.Style!.HasArrow);
        }

        LevelLine[] sides = [.. rig.Marks.Lines.Where(static line => line.FromObject is null)];
        Assert.IsTrue(sides.All(static side => side.From.Y == 12.0f && side.To.Y == 12.0f));
        CollectionAssert.AreEquivalent(new[] { 1024.0f, 1024.0f, 1024.0f, 2048.0f }, sides.Select(static side => side.From.X).ToArray());

        rig.Find();
        Assert.AreEqual(0, rig.Marks.Lines.Count);
    }

    [TestMethod]
    public void TheOutlineIsWhereTheRoomOfTheTriggerIs()
    {
        Level level = Level.CreateSimpleLevel();
        MoveableInstance door = Place(level.Rooms[0], new MoveableInstance());
        Room far = level.Rooms[1] = new Room(level, 10, 10, Vector3.One, "Far") { WorldPos = new VectorInt3(20480, 1024, 0) };
        Trigger(far, s_sector, door);

        using var rig = new LinkRig(level);
        Assert.AreEqual(1, rig.Find(door).Length);

        // The door is what is selected, so its room is the one that the view shows.
        Assert.AreEqual(1, rig.Marks.Lines.Select(static line => line.Room).Distinct().Count());
        Assert.IsTrue(rig.Marks.Lines.Where(static line => line.FromObject is null).All(static line => line.From is { X: >= 21504.0f and <= 22528.0f, Y: 1036.0f }));

        far.WorldPos += new VectorInt3(1024, 0, 0);
        rig.Document.Announce(new RoomPositionChangedMessage(far));
        rig.Settle();
        Assert.IsTrue(rig.Marks.Lines.Where(static line => line.FromObject is null).All(static line => line.From.X >= 22528.0f));
    }

    [TestMethod]
    public void InTheGeometryModeOnly_UnlessTheUserWantsThemInAllModes()
    {
        Level level = Level.CreateSimpleLevel();
        (MoveableInstance door, _) = AddDoor(level);
        using var rig = new LinkRig(level);
        EditorMode[] others = [EditorMode.FaceEdit, EditorMode.Lighting, EditorMode.ObjectPlacement];

        Assert.AreEqual(1, rig.Find(door).Length);

        foreach (EditorMode mode in others)
        {
            rig.Modes.SwitchMode(mode);
            Assert.AreEqual(0, rig.Links.Length, $"{mode}");
        }

        rig.Set(rig.Names.AllModes, true);

        foreach (EditorMode mode in others.Append(EditorMode.Geometry))
        {
            rig.Modes.SwitchMode(mode);
            Assert.AreEqual(1, rig.Links.Length, $"{mode}");
        }

        rig.Modes.SwitchMode(EditorMode.Map2D);
        Assert.AreEqual(0, rig.Links.Length, "The map covers the 3D view.");

        rig.Modes.SwitchMode(EditorMode.Lighting);
        Assert.AreEqual(1, rig.Links.Length);
        rig.Set(rig.Names.AllModes, false);
        Assert.AreEqual(0, rig.Links.Length);
    }

    [TestMethod]
    public void OnlyForSelectedTriggers_ASelectedObjectShowsNothing()
    {
        Level level = Level.CreateSimpleLevel();
        (MoveableInstance door, TriggerInstance trigger) = AddDoor(level);
        using var rig = new LinkRig(level);

        rig.Find(door);
        rig.Set(rig.Names.OnlyTriggers, true);
        AssertLinks(rig.Links);
        Assert.AreEqual(0, rig.Marks.Lines.Count, "The outline of the trigger is gone too.");

        AssertLinks(rig.Find(trigger), (trigger, door));
        AssertLinks(rig.Find(s_sector), (trigger, door));

        rig.Find(door);
        rig.Set(rig.Names.OnlyTriggers, false);
        AssertLinks(rig.Links, (trigger, door));
    }

    [TestMethod]
    public void OnlyInTheCurrentRoom_BothEndsHaveToBeThere()
    {
        Level level = Level.CreateSimpleLevel();
        (MoveableInstance door, TriggerInstance near) = AddDoor(level);
        Room far = level.Rooms[1] = new Room(level, 10, 10, Vector3.One, "Far") { WorldPos = new VectorInt3(20480, 1024, 0) };
        TriggerInstance ofFar = Trigger(far, s_sector, door);

        using var rig = new LinkRig(level);

        AssertLinks(rig.Find(door), (near, door), (ofFar, door));
        rig.Set(rig.Names.OnlyRoom, true);
        AssertLinks(rig.Links, (near, door));

        rig.Selection.SelectRooms([far]);
        AssertLinks(rig.Find(ofFar));
        rig.Set(rig.Names.OnlyRoom, false);
        AssertLinks(rig.Links, (ofFar, door));
    }

    [TestMethod]
    public void TheHeadOfTheArrow_CanBeTurnedOff()
    {
        Level level = Level.CreateSimpleLevel();
        (MoveableInstance door, _) = AddDoor(level);
        using var rig = new LinkRig(level);

        rig.Find(door);
        Assert.IsTrue(rig.Arrows.Single().Style!.HasArrow);
        rig.Set(rig.Names.Arrow, false);
        Assert.IsFalse(rig.Arrows.Single().Style!.HasArrow);
        rig.Set(rig.Names.Arrow, true);
        Assert.IsTrue(rig.Arrows.Single().Style!.HasArrow);
    }

    [TestMethod]
    public void TheColorFollowsTheScheme_UntilTheUserTakesAnotherOne()
    {
        Level level = Level.CreateSimpleLevel();
        (MoveableInstance door, _) = AddDoor(level);
        using var rig = new LinkRig(level);
        Vector3 red = Vector3.UnitX;
        Vector3 blue = Vector3.UnitZ;

        rig.Find(door);
        Assert.AreEqual(s_schemeColor, GetColor());

        SetScheme("#00FF00FF");
        Assert.AreEqual(Vector3.UnitY, GetColor(), "The user edited the color in the scheme.");
        Assert.AreEqual(Vector3.UnitY, rig.Options.Get(rig.Names.Color), "The field begins with what is shown.");

        rig.Set(rig.Names.SchemeColor, false);
        Assert.AreEqual(Vector3.UnitY, GetColor());

        SetScheme("#FFFF00FF");
        Assert.AreEqual(Vector3.UnitY, GetColor(), "The scheme does not count now.");

        rig.Set(rig.Names.Color, red);
        Assert.AreEqual(red, GetColor());

        rig.Set(rig.Names.SchemeColor, true);
        Assert.AreEqual(new Vector3(1.0f, 1.0f, 0.0f), GetColor());
        SetScheme("#0000FFFF");
        Assert.AreEqual(blue, GetColor());

        rig.Set(rig.Names.SchemeColor, false);
        Assert.AreEqual(red, GetColor(), "The color of the user is still there.");

        Vector3 GetColor()
        {
            rig.Settle();
            Vector3 color = rig.Arrows.Single().Color!.Value;
            Assert.IsTrue(rig.Marks.Lines.All(line => line.Color == color));

            return color;
        }

        void SetScheme(string color)
        {
            rig.Settings.SetAsync(ThemeSettings.Trigger, color).GetAwaiter().GetResult();
            rig.Settle();
        }
    }

    [TestMethod]
    [DataRow("#C800C8FF", DisplayName = "The usual color scheme")]
    [DataRow("#00FF00FF", DisplayName = "Another color scheme")]
    public void AfterTheDefaultsOfThePage_TheColorBeginsWithTheSchemeAgain(string scheme)
    {
        Level level = Level.CreateSimpleLevel();
        (MoveableInstance door, _) = AddDoor(level);
        using var rig = new LinkRig(level);

        rig.Settings.SetAsync(ThemeSettings.Trigger, scheme).GetAwaiter().GetResult();
        rig.Find(door);
        Vector3 shown = GetColor();

        // The color of the user is in use, so it is kept.
        rig.Set(rig.Names.SchemeColor, false);
        rig.Set(rig.Names.Color, Vector3.UnitX);
        rig.Set(rig.Names.SchemeColor, true);
        rig.Set(rig.Names.SchemeColor, false);
        Assert.AreEqual(Vector3.UnitX, GetColor());

        SetDefaults();
        Assert.AreEqual(shown, GetColor());
        Assert.AreEqual(shown, rig.Options.Get(rig.Names.Color), "What the field shows.");
        rig.Set(rig.Names.SchemeColor, false);
        Assert.AreEqual(shown, GetColor());

        // It is a color of the user again, which another scheme leaves alone.
        rig.Settings.SetAsync(ThemeSettings.Trigger, "#0000FFFF").GetAwaiter().GetResult();
        rig.Settle();
        Assert.AreEqual(shown, GetColor());

        // The switch turned off before OK: the links have the color that the field shows then.
        SetDefaults(isSchemeColor: false);
        Assert.AreEqual(rig.Names.Color.Default, GetColor());
        Assert.AreEqual(s_schemeColor, rig.Names.Color.Default);

        Vector3 GetColor()
        {
            rig.Settle();

            return rig.Arrows.Single().Color!.Value;
        }

        // The page knows only the options that it shows.
        void SetDefaults(bool isSchemeColor = true)
        {
            rig.Options.SetAsync([.. rig.Names.All.Where(static option => option.IsOnPage).Select(option => option switch
            {
                TombLib.Extensions.ColorOption color => TombLib.Extensions.OptionValue.Create(color, color.Default),
                TombLib.Extensions.SwitchOption item => TombLib.Extensions.OptionValue.Create(item, item == rig.Names.SchemeColor ? isSchemeColor : item.Default),
                _ => throw new AssertFailedException(option.Name)
            })]).GetAwaiter().GetResult();
            rig.Settle();
        }
    }

    [TestMethod]
    public void TheSwitchAndItsColor_CanBeSetTogether()
    {
        Level level = Level.CreateSimpleLevel();
        (MoveableInstance door, _) = AddDoor(level);
        using var rig = new LinkRig(level);

        rig.Find(door);
        rig.Options.SetAsync([TombLib.Extensions.OptionValue.Create(rig.Names.SchemeColor, false), TombLib.Extensions.OptionValue.Create(rig.Names.Color, Vector3.UnitX)]).GetAwaiter().GetResult();
        rig.Settle();
        Assert.AreEqual(Vector3.UnitX, rig.Arrows.Single().Color);
    }

    [TestMethod]
    public void AllOptionsTogether_AndTheCommandTurnedOff()
    {
        Level level = Level.CreateSimpleLevel();
        (MoveableInstance door, TriggerInstance near) = AddDoor(level);
        Room far = level.Rooms[1] = new Room(level, 10, 10, Vector3.One, "Far") { WorldPos = new VectorInt3(20480, 1024, 0) };
        MoveableInstance lamp = Place(far, new MoveableInstance());
        Trigger(far, s_sector, door);
        Trigger(level.Rooms[0], s_sector, lamp);

        using var rig = new LinkRig(level);

        rig.Set(rig.Names.AllModes, true);
        rig.Set(rig.Names.OnlyTriggers, true);
        rig.Set(rig.Names.OnlyRoom, true);
        rig.Set(rig.Names.Arrow, false);
        rig.Set(rig.Names.SchemeColor, false);
        rig.Set(rig.Names.Color, Vector3.UnitX);
        rig.Modes.SwitchMode(EditorMode.Lighting);

        AssertLinks(rig.Find(door));
        AssertLinks(rig.Find(s_sector), (near, door));
        Assert.AreEqual((Vector3.UnitX, false), (rig.Arrows.Single().Color!.Value, rig.Arrows.Single().Style!.HasArrow));

        // The command of the menu.
        rig.Extension.Options.ToggleAsync().GetAwaiter().GetResult();
        Assert.IsFalse(rig.Extension.Options.IsOn);
        AssertLinks(rig.Links);
        (int reads, int calls) = (rig.Reads.All, rig.Marks.Calls);

        // Nothing is read or shown while they are off, whatever happens.
        rig.Set(rig.Names.Arrow, true);
        rig.Set(rig.Names.OnlyRoom, false);
        rig.Modes.SwitchMode(EditorMode.Geometry);
        AssertLinks(rig.Find(near));
        door.Position += new Vector3(1024.0f, 0.0f, 0.0f);
        rig.Document.AnnounceObjectChange(door, ObjectChangeType.Change);
        AssertLinks(rig.Find(s_sector));
        Assert.AreEqual((reads, calls), (rig.Reads.All, rig.Marks.Calls));

        rig.Extension.Options.ToggleAsync().GetAwaiter().GetResult();
        AssertLinks(rig.Links, (near, door), (level.Rooms[0].Triggers.Last(), lamp));
        Assert.IsTrue(rig.Arrows[0].Style!.HasArrow);
    }

    [TestMethod]
    public void ADragReadsTheLevelOnce_AndOnlyWhatHasChanged()
    {
        Level level = Level.CreateSimpleLevel();
        (MoveableInstance door, TriggerInstance trigger) = AddDoor(level);
        using var rig = new LinkRig(level);

        rig.Find(door);
        Assert.AreEqual(1, rig.Reads.Whole);
        int before = rig.Reads.All;

        for (int step = 0; step < 200; step++)
        {
            door.Position += new Vector3(1.0f, 0.0f, 0.0f);
            rig.Document.AnnounceObjectChange(door, ObjectChangeType.Change);
        }

        AssertLinks(rig.Links, (trigger, door));
        Assert.AreEqual((1, before + 2), (rig.Reads.Whole, rig.Reads.All), "What has changed, and the door.");

        // Another selection of the same level reads nothing but the question what has changed.
        rig.Find(trigger);
        Assert.AreEqual((1, before + 3), (rig.Reads.Whole, rig.Reads.All));
    }

    [TestMethod]
    public void TheLinksFollowTheTriggersOfTheLevel()
    {
        Level level = Level.CreateSimpleLevel();
        Room room = level.Rooms[0];
        (MoveableInstance door, TriggerInstance trigger) = AddDoor(level);
        MoveableInstance lamp = Place(room, new MoveableInstance(), x: 7000.0f);
        using var rig = new LinkRig(level);

        AssertLinks(rig.Find(s_sector), (trigger, door));

        trigger.Target = lamp;
        rig.Document.AnnounceObjectChange(trigger, ObjectChangeType.Change);
        AssertLinks(rig.Links, (trigger, lamp));

        room.RemoveObject(level, trigger);
        rig.Document.AnnounceObjectChange(trigger, ObjectChangeType.Remove, room);
        AssertLinks(rig.Links);
        Assert.AreEqual(0, rig.Marks.Lines.Count);

        room.AddObject(level, trigger);
        rig.Document.AnnounceObjectChange(trigger, ObjectChangeType.Add);
        AssertLinks(rig.Links, (trigger, lamp));

        // The outline follows the floor.
        room.Sectors[1, 1].Floor.SetHeight(TombLib.LevelData.SectorEnums.SectorEdge.XnZn, 512);
        rig.Document.AnnounceRoomGeometryChange(room);
        rig.Settle();
        Assert.AreEqual(2, rig.Marks.Lines.Count(static line => line.FromObject is null && (line.From.Y == 524.0f || line.To.Y == 524.0f)));
    }

    [TestMethod]
    public void AnotherLevel_AlsoWhileTheFirstOneIsRead_HasItsOwnLinks()
    {
        Level level = Level.CreateSimpleLevel();
        (MoveableInstance door, _) = AddDoor(level);
        using var rig = new LinkRig(level);

        rig.Selection.SelectObject(door);

        Level next = Level.CreateSimpleLevel(TRVersion.Game.TombEngine);
        (MoveableInstance other, TriggerInstance trigger) = AddDoor(next);
        rig.Messenger.Send(new LevelOpenedMessage(level, [], rig.Sessions.Open(next)));

        AssertLinks(rig.Links);
        AssertLinks(rig.Find(other), (trigger, other));
    }

    [TestMethod]
    public void AfterTheEndOfTheProgram_NothingIsShown()
    {
        Level level = Level.CreateSimpleLevel();
        (MoveableInstance door, _) = AddDoor(level);
        ShownMarks marks;

        using (var rig = new LinkRig(level))
        {
            marks = rig.Marks;
            rig.Selection.SelectObject(door);
        }

        Assert.AreEqual(0, marks.Lines.Count);
    }

    private static (MoveableInstance Door, TriggerInstance Trigger) AddDoor(Level level)
    {
        MoveableInstance door = Place(level.Rooms[0], new MoveableInstance());

        return (door, Trigger(level.Rooms[0], s_sector, door));
    }

    private static Vector3 ToVector(Vector4 color)
        => new(color.X, color.Y, color.Z);
}
