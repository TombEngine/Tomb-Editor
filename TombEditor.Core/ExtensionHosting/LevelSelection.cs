using CommunityToolkit.Mvvm.Messaging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TombEditor.Documents;
using TombEditor.Extensions;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib;
using TombLib.Extensions.Hosting;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Workbench.Threading;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Gives the extensions the selection of the level of the current session.
/// </summary>
public sealed class LevelSelection : ILevelSelection, IDisposable
{
    private readonly ILevelSessionHost _sessions;
    private readonly ICurrent<ISelectionService> _selection;
    private readonly LevelIds _ids;
    private readonly IMessenger _messenger;
    private readonly IUiDispatcher? _dispatcher;

    // What a menu is open for. Reads come to the UI thread, which has it only while it asks the extensions (ReadAs).
    private ClickedPart? _clicked;

    /// <summary>
    /// Initializes a new instance of the <see cref="LevelSelection"/> class and starts listening.
    /// </summary>
    /// <param name="sessions">Gives the open level.</param>
    /// <param name="selection">The selection in the open level.</param>
    /// <param name="ids">Numbers the rooms and the objects.</param>
    /// <param name="messenger">The messenger of the program.</param>
    /// <param name="notices">Calls the extensions.</param>
    /// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to work on the thread of the caller.</param>
    public LevelSelection(ILevelSessionHost sessions, ICurrent<ISelectionService> selection, LevelIds ids, IMessenger messenger, ExtensionNotices notices, IUiDispatcher? dispatcher = null)
    {
        _sessions = sessions;
        _selection = selection;
        _ids = ids;
        _messenger = messenger;
        _dispatcher = dispatcher;

        // One kind of notice, so what it carries counts for nothing.
        var queue = new NoticeQueue<bool>(dispatcher, (_, _) => notices.Raise(Changed, new LevelSelectionNotice()));

        messenger.Register<RoomSelectionChangedMessage>(this, (_, _) => queue.Add(true));
        messenger.Register<ObjectSelectionChangedMessage>(this, (_, _) => queue.Add(true));
        messenger.Register<SectorSelectionChangedMessage>(this, (_, _) => queue.Add(true));
        messenger.Register<LastSelectionKindChangedMessage>(this, (_, _) => queue.Add(true));
        messenger.Register<LevelOpenedMessage>(this, (_, _) => queue.Add(true));
    }

    /// <inheritdoc />
    public event Func<LevelSelectionNotice, Task>? Changed;

    /// <inheritdoc />
    public IReadOnlyList<RoomId> Rooms
        => Read<RoomId>(selection => [.. (GetOtherRoom(selection) is { } room ? [room] : selection.Rooms).Select(_ids.GetId)]);

    /// <inheritdoc />
    public IReadOnlyList<ObjectId> Objects
        => Read<ObjectId>(selection => [.. (_clicked?.Object is { } clicked ? [clicked] : selection.GetSingleObjects()).Select(_ids.GetId)]);

    /// <inheritdoc />
    public IReadOnlyList<SectorArea> Sectors
        => Read<SectorArea>(selection =>
        {
            if (_clicked?.Sector is { } sector)
                return [new SectorArea(sector.X, sector.Y, 1, 1)];

            return selection.Sectors is { Valid: true } sectors && GetOtherRoom(selection) is null ? [.. sectors.Region.ToRectangles().Select(LevelReader.GetArea)] : [];
        });

    /// <inheritdoc />
    public LevelSelectionKind LastSelected
    {
        get
        {
            LevelSelectionKind kind = LevelSelectionKind.None;

            _dispatcher.RunOnUiThread(() =>
            {
                if (_sessions.Current is not null)
                    kind = GetLastSelected(_selection.Value);
            });

            return kind;
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<HalfSector> Halves
        => Read<HalfSector>(selection =>
        {
            if (_clicked?.Sector is not null || selection is not { Sectors: { Valid: true } sectors, Room: { } room } || GetOtherRoom(selection) is not null)
                return [];

            return [.. sectors.Region.Resolve(room).Cells.Where(static cell => cell.Part.IsHalf).Select(static cell => new HalfSector(cell.Position.X, cell.Position.Y, GetFace(cell.Part)))];
        });

    /// <inheritdoc />
    public void SelectRooms(IReadOnlyList<RoomId> rooms)
        => Change((level, selection) => selection.SelectRooms(Find(level.ExistingRooms, _ids.GetId, rooms, nameof(rooms))));

    /// <inheritdoc />
    public void SelectObjects(IReadOnlyList<ObjectId> objects)
        => Change((level, selection) =>
        {
            IReadOnlyList<ObjectInstance> instances = Find(level.ExistingRooms.SelectMany(static room => room.AnyObjects), _ids.GetId, objects, nameof(objects));

            if (instances is [var first, ..] && !selection.Rooms.Contains(first.Room))
                selection.SelectRooms([first.Room]);

            selection.SelectObjects(instances);
        });

    /// <inheritdoc />
    public void SelectSectors(IReadOnlyList<SectorArea> sectors)
        => SelectSectors(sectors, []);

    /// <inheritdoc />
    public void SelectSectors(IReadOnlyList<SectorArea> sectors, IReadOnlyList<HalfSector> halves)
        => Change((_, selection) =>
        {
            Room room = selection.Room ?? throw new InvalidOperationException("The level has no rooms.");

            if (sectors.Any(area => area.X < 0 || area.Z < 0 || area.Width < 1 || area.Length < 1 || area.X > room.NumXSectors - area.Width || area.Z > room.NumZSectors - area.Length))
                throw new ArgumentException("Some of the sectors are outside of the room.", nameof(sectors));

            var region = SectorRegion.FromRectangles(sectors.Select(static area => new RectangleInt2(area.X, area.Z, area.X + area.Width - 1, area.Z + area.Length - 1)));

            foreach (HalfSector half in halves)
            {
                if (half.X < 0 || half.Z < 0 || half.X >= room.NumXSectors || half.Z >= room.NumZSectors)
                    throw new ArgumentException("Some of the sectors are outside of the room.", nameof(halves));

                if (GetPart(half.Face) is not { } part || !part.IsValidOn(room.Sectors[half.X, half.Z]))
                    throw new ArgumentException($"The sector {half.X}, {half.Z} has no such half.", nameof(halves));

                region = region.With(new VectorInt2(half.X, half.Z), part);
            }

            selection.SelectSectors(region.IsEmpty ? SectorSelection.None : new SectorSelection { Region = region });
        });

    /// <summary>
    /// Has the extensions see a part of the level as if it were selected, on the UI thread.
    /// </summary>
    /// <param name="clicked">The part.</param>
    /// <param name="read">What asks the extensions meanwhile. It ends before this method returns.</param>
    public void ReadAs(ClickedPart clicked, Action read)
    {
        ClickedPart? before = _clicked;

        _clicked = clicked;

        try
        {
            read();
        }
        finally
        {
            _clicked = before;
        }
    }

    /// <summary>
    /// Selects a part of the level, on the UI thread.
    /// </summary>
    /// <param name="clicked">The part.</param>
    /// <returns><see langword="false"/> when it is not in the open level any more, so that nothing happened.</returns>
    public bool Select(ClickedPart clicked)
    {
        if (!clicked.Exists || _sessions.Current?.Level != clicked.Room.Level)
            return false;

        ISelectionService selection = _selection.Value;

        if (GetOtherRoom(selection, clicked) is { } room)
            selection.SelectRooms([room]);

        if (clicked.Object is { } instance)
            selection.SelectObjects([instance]);

        if (clicked.Sector is { } sector)
            selection.SelectSectors(new SectorSelection { Region = SectorRegion.FromRectangles([new RectangleInt2(sector, sector)]) });

        return true;
    }

    /// <summary>
    /// Stops listening.
    /// </summary>
    public void Dispose()
        => _messenger.UnregisterAll(this);

    private LevelSelectionKind GetLastSelected(ISelectionService selection)
    {
        if (_clicked is { } clicked)
            return clicked.Object is not null ? LevelSelectionKind.Objects : clicked.Sector is not null ? LevelSelectionKind.Sectors : LevelSelectionKind.None;

        // What was selected last can be deselected by now, and the other kind is still selected.
        bool hasSectors = selection.Sectors.Valid;

        if (hasSectors && (selection.Object is null || selection.LastKind == LastSelectionType.Sector))
            return LevelSelectionKind.Sectors;

        return selection.Object is not null ? LevelSelectionKind.Objects : LevelSelectionKind.None;
    }

    // Both name a half by the corner that only it has, in the same order.
    private static LevelFace GetFace(SectorPart half)
        => half.Surface is SectorVerticalPart.QA ? LevelFace.FloorHalf(SectorCorner.NorthWest + (int)half.Corner) : LevelFace.CeilingHalf(SectorCorner.NorthWest + (int)half.Corner);

    private static SectorPart? GetPart(LevelFace face)
        => face.Half is SectorCorner.None ? null : SectorPart.Half((SectorEdge)(face.Half - SectorCorner.NorthWest), face.Kind is LevelFaceKind.Floor ? SectorVerticalPart.QA : SectorVerticalPart.WS);

    // Sectors are those of the first room. Everything else can be in any of the selected ones.
    private static Room? GetOtherRoom(ISelectionService selection, ClickedPart clicked)
        => (clicked.Sector is null ? selection.Rooms.Contains(clicked.Room) : selection.Room == clicked.Room) ? null : clicked.Room;

    private Room? GetOtherRoom(ISelectionService selection)
        => _clicked is null ? null : GetOtherRoom(selection, _clicked);

    private static IReadOnlyList<T> Find<T, TId>(IEnumerable<T> all, Func<T, TId> getId, IReadOnlyList<TId> wanted, string parameter) where TId : notnull
    {
        HashSet<TId> ids = [.. wanted];
        Dictionary<TId, T> found = all.Select(item => (Id: getId(item), Item: item)).Where(pair => ids.Contains(pair.Id)).DistinctBy(static pair => pair.Id).ToDictionary();

        return [.. wanted.Select(id => found.TryGetValue(id, out T? item) ? item : throw new ArgumentException($"The level does not have {id}.", parameter))];
    }

    private IReadOnlyList<T> Read<T>(Func<ISelectionService, IReadOnlyList<T>> read)
    {
        IReadOnlyList<T> value = [];

        _dispatcher.RunOnUiThread(() =>
        {
            if (_sessions.Current is not null)
                value = read(_selection.Value);
        });

        return value;
    }

    private void Change(Action<Level, ISelectionService> change)
        => _dispatcher.RunOnUiThread(() =>
        {
            if (_sessions.Current is not { } session)
                throw new InvalidOperationException("No level is open.");

            change(session.Level, _selection.Value);
        });
}
