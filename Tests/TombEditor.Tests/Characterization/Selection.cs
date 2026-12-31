using TestSupport;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.LevelData;
using TombLib.Rendering;
using TombLib.Utils;
using TombLib.Wad;

namespace TombEditor.Tests.Characterization;

/// <summary>
/// What is selected in the editor when a command runs: a fixture, a mode, a room (or rooms), an optional sector area, an optional object of the fixture,
/// an optional chosen item of the item browser, and the selected texture.
/// </summary>
/// <param name="Key">The name of the selection, as it is written in a golden.</param>
/// <param name="Mode">The editor mode.</param>
/// <param name="Rooms">The selected rooms by slot; the first is the selected room. Empty means the room of the selected object.</param>
/// <param name="Sectors">The selected sector area of the selected room, or <see langword="null"/> for none.</param>
/// <param name="ObjectName">The name of the selected object in <see cref="FixtureHandles"/>, or <see langword="null"/> for none.</param>
/// <param name="ChosenItem">Whether a moveable is chosen in the item browser.</param>
/// <param name="Fixture">The fixture that the command runs on.</param>
/// <param name="SelectedBlendMode">The blending mode of the selected texture.</param>
/// <param name="VisitedRoom">The slot of a room that is selected first, so that the previous room of the editor is not the selected one.</param>
public sealed record Selection(string Key, EditorMode Mode, int[] Rooms, RectangleInt2? Sectors, string? ObjectName, bool ChosenItem = false,
    FixtureKind Fixture = FixtureKind.TombEngine, BlendMode SelectedBlendMode = BlendMode.Normal, int? VisitedRoom = null)
{
    /// <summary>The hall in geometry mode with a sector area selected (the sectors have slopes, splits, a ghost block and textures).</summary>
    public static Selection InSectors { get; } = new("sectors", EditorMode.Geometry, [FixtureLevel.HallSlot], new RectangleInt2(2, 2, 5, 4), null);

    /// <summary>The hall in geometry mode with nothing else selected.</summary>
    public static Selection InRoom { get; } = new("room", EditorMode.Geometry, [FixtureLevel.HallSlot], null, null);

    /// <summary>The hall and the annex in the 2D map.</summary>
    public static Selection InMap { get; } = new("rooms", EditorMode.Map2D, [FixtureLevel.HallSlot, FixtureLevel.AnnexSlot], null, null);

    /// <summary>All connected rooms of the fixture in the 2D map, so no portal leads out of the selection.</summary>
    public static Selection InMapAll { get; } = new("all-rooms", EditorMode.Map2D, [FixtureLevel.HallSlot, FixtureLevel.AnnexSlot, FixtureLevel.UpperSlot, FixtureLevel.FlippedSlot], null, null);

    /// <summary>The island, which has no portals, in the 2D map.</summary>
    public static Selection OnIsland { get; } = new("island", EditorMode.Map2D, [FixtureLevel.IslandSlot], null, null);

    /// <summary>The hall with a moveable chosen in the item browser.</summary>
    public static Selection WithItem { get; } = new("item", EditorMode.Geometry, [FixtureLevel.HallSlot], null, null, ChosenItem: true);

    /// <summary>The hall of the legacy (TR2) fixture, with a sector area selected.</summary>
    public static Selection Legacy { get; } = new("tr2-sectors", EditorMode.Geometry, [FixtureLevel.HallSlot], new RectangleInt2(2, 2, 5, 4), null, Fixture: FixtureKind.Tr2);

    /// <summary>The hall of the legacy (TR2) fixture, with a moveable selected.</summary>
    public static Selection LegacyObject { get; } = new("tr2-object-Door", EditorMode.Geometry, [], null, "Door", Fixture: FixtureKind.Tr2);

    /// <summary>Gets the selection of an object of the fixture, in geometry mode.</summary>
    /// <param name="objectName">The name of the object in <see cref="FixtureHandles"/>.</param>
    public static Selection Object(string objectName)
        => new("object-" + objectName, EditorMode.Geometry, [], null, objectName);

    /// <summary>Gets the selection of an object of the fixture and a sector area of its room.</summary>
    /// <param name="objectName">The name of the object in <see cref="FixtureHandles"/>.</param>
    /// <param name="area">The sector area.</param>
    public static Selection ObjectAndSectors(string objectName, RectangleInt2 area)
        => new("object-" + objectName + "+sectors", EditorMode.Geometry, [], area, objectName);

    /// <summary>Gets the selection of a sector area of the hall, in geometry mode.</summary>
    /// <param name="key">The name of the selection.</param>
    /// <param name="area">The sector area.</param>
    public static Selection Area(string key, RectangleInt2 area)
        => new(key, EditorMode.Geometry, [FixtureLevel.HallSlot], area, null);

    /// <summary>Gets this selection with another blending mode of the selected texture.</summary>
    /// <param name="blend">The blending mode.</param>
    public Selection WithBlendMode(BlendMode blend)
        => this with { Key = Key + "+" + blend + "-texture", SelectedBlendMode = blend };

    /// <summary>Applies the selection to a workspace over the fixture.</summary>
    public void Apply(Workspace workspace, FixtureHandles handles)
    {
        workspace.Modes.SwitchMode(Mode);

        ObjectInstance? selected = ObjectName is null ? null : handles.Get(ObjectName);
        Room[] rooms = Rooms.Length > 0
            ? Rooms.Select(slot => workspace.Level.Rooms[slot]).OfType<Room>().ToArray()
            : [selected?.Room ?? throw new InvalidOperationException($"The selection {Key} names no room and its object has none.")];

        if (VisitedRoom is { } visited && workspace.Level.Rooms[visited] is { } visitedRoom)
            workspace.Selection.SelectRooms([visitedRoom]);

        workspace.Selection.SelectRooms(rooms);

        if (Sectors is { } area)
            workspace.Selection.SelectSectors(new SectorSelection { Region = area, Arrow = ArrowType.EntireFace });

        if (selected is not null)
            workspace.Selection.SelectObject(selected);

        if (ChosenItem)
            workspace.Picks.ChooseItems([new WadMoveable(new WadMoveableId(10))]);

        workspace.Picks.SelectTexture(FixtureLevel.CreateTextureArea(handles.Texture, SelectedBlendMode, doubleSided: SelectedBlendMode != BlendMode.Normal));
    }

    /// <summary>Describes the selection for a golden.</summary>
    public string Describe()
        => $"{Key}: fixture={Fixture} mode={Mode} rooms=[{string.Join(", ", Rooms)}] sectors={(Sectors is { } area ? $"({area.X0},{area.Y0})-({area.X1},{area.Y1})" : "none")}"
            + $" object={ObjectName ?? "none"}{(ChosenItem ? " chosenItem=moveable#10" : string.Empty)} texture={SelectedBlendMode}{(VisitedRoom is { } visited ? $" visitedRoom={visited}" : string.Empty)}";
}
