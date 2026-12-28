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
        messenger.Register<LevelOpenedMessage>(this, (_, _) => queue.Add(true));
    }

    /// <inheritdoc />
    public event Func<LevelSelectionNotice, Task>? Changed;

    /// <inheritdoc />
    public IReadOnlyList<RoomId> Rooms
        => Read<RoomId>(selection => [.. selection.Rooms.Select(_ids.GetId)]);

    /// <inheritdoc />
    public IReadOnlyList<ObjectId> Objects
        => Read<ObjectId>(selection => [.. selection.GetSingleObjects().Select(_ids.GetId)]);

    /// <inheritdoc />
    public IReadOnlyList<SectorArea> Sectors
        => Read<SectorArea>(static selection => selection.Sectors is { Valid: true } sectors ? [.. sectors.Region.ToRectangles().Select(LevelReader.GetArea)] : []);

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
        => Change((_, selection) =>
        {
            Room room = selection.Room ?? throw new InvalidOperationException("The level has no rooms.");

            if (sectors.Any(area => area.X < 0 || area.Z < 0 || area.Width < 1 || area.Length < 1 || area.X > room.NumXSectors - area.Width || area.Z > room.NumZSectors - area.Length))
                throw new ArgumentException("Some of the sectors are outside of the room.", nameof(sectors));

            var region = SectorRegion.FromRectangles(sectors.Select(static area => new RectangleInt2(area.X, area.Z, area.X + area.Width - 1, area.Z + area.Length - 1)));

            selection.SelectSectors(region.IsEmpty ? SectorSelection.None : new SectorSelection { Region = region });
        });

    /// <summary>
    /// Stops listening.
    /// </summary>
    public void Dispose()
        => _messenger.UnregisterAll(this);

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
