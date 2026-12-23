using CommunityToolkit.Mvvm.Messaging;
using NLog;
using System;
using System.Threading;
using System.Threading.Tasks;
using TombEditor.Documents;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Statistics;
using TombLib.LevelData.Compilers;
using TombLib.Workbench.Settings;

namespace TombEditor.Statistics;

/// <summary>
/// The statistics of the level of one level session. A request takes what the count reads on its own thread (the rooms of the level, the selected room, the game version,
/// what the last compile made and the statistics before), the count runs on a thread of the pool, and the result is announced back on the thread of the request, which is
/// the UI thread of the editor.
/// </summary>
/// <remarks>
/// The count reads the objects and the geometry of the rooms while the editor may change them; a count that meets a change logs it and announces nothing, and the change
/// that it met asks for another count. The service ends with its session: a count that ends later is dropped.
/// </remarks>
public sealed class LevelStatisticsService : ILevelStatistics, IDisposable
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private readonly LevelSession _session;
    private readonly ISelectionService _selection;
    private readonly ISettings _settings;
    private readonly IMessenger _messenger;
    private readonly object _requestLock = new();

    private LevelStatistics _current = LevelStatistics.Empty;
    private CompiledLevelCounts? _compiled;
    private bool _counting;
    private Request? _pending;
    private volatile bool _isDisposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="LevelStatisticsService"/> class and counts the level of the session.
    /// </summary>
    /// <param name="session">The level session, whose level is counted.</param>
    /// <param name="selection">The selection of the session, whose selected room is counted apart.</param>
    /// <param name="settings">The settings, which tell whether the statistics bar is shown.</param>
    /// <param name="messenger">
    /// The messenger of the editor, on which the statistics are announced and the changes of the selected rooms, an apply of the settings (which may show the statistics bar)
    /// and a compile of the level are heard.
    /// </param>
    public LevelStatisticsService(LevelSession session, ISelectionService selection, ISettings settings, IMessenger messenger)
    {
        _session = session;
        _selection = selection;
        _settings = settings;
        _messenger = messenger;

        _messenger.Register<LevelStatisticsService, RoomSelectionChangedMessage>(this, static (service, _) => service.Recount());
        _messenger.Register<LevelStatisticsService, SettingsAppliedMessage>(this, static (service, _) => service.Recount());
        _messenger.Register<LevelStatisticsService, LevelCompiledMessage>(this, static (service, message) => service.CompilationCompleted(message.Counts));
        RegisterChanges();
        Recount();
    }

    /// <inheritdoc/>
    public LevelStatistics Current => Volatile.Read(ref _current);

    /// <inheritdoc/>
    public void Recount()
        => Ask(new Request(RoomOnly: false, AnnounceEqual: false));

    /// <inheritdoc/>
    public void RecountRoom(Room room)
    {
        if (room == _selection.Room)
            Ask(new Request(RoomOnly: true, AnnounceEqual: true));
    }

    /// <inheritdoc/>
    public void CompilationCompleted(CompiledLevelCounts counts)
    {
        _compiled = counts;
        Ask(new Request(RoomOnly: false, AnnounceEqual: true));
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _isDisposed = true;
        _messenger.UnregisterAll(this);
    }

    // The changes of the level that change what the statistics count, heard on the channel of the session, so the count is asked for before the views hear of the change: the
    // objects, the rooms, the resources and the game version count the whole level, and a change of the geometry, the textures or the properties of a room counts the selected
    // room when it is that room.
    private void RegisterChanges()
    {
        _messenger.RegisterInSession<LevelStatisticsService, ObjectChangedMessage>(this, _session, static (service, _) => service.Recount());
        _messenger.RegisterInSession<LevelStatisticsService, RoomListChangedMessage>(this, _session, static (service, _) => service.Recount());
        _messenger.RegisterInSession<LevelStatisticsService, MergedStaticsChangedMessage>(this, _session, static (service, _) => service.Recount());
        _messenger.RegisterInSession<LevelStatisticsService, LoadedImportedGeometriesChangedMessage>(this, _session, static (service, _) => service.Recount());
        _messenger.RegisterInSession<LevelStatisticsService, LoadedWadsChangedMessage>(this, _session, static (service, _) => service.Recount());
        _messenger.RegisterInSession<LevelStatisticsService, LoadedTexturesChangedMessage>(this, _session, static (service, _) => service.Recount());
        _messenger.RegisterInSession<LevelStatisticsService, GameVersionChangedMessage>(this, _session, static (service, _) => service.Recount());
        _messenger.RegisterInSession<LevelStatisticsService, RoomGeometryChangedMessage>(this, _session, static (service, message) => service.RecountRoom(message.Room));
        _messenger.RegisterInSession<LevelStatisticsService, RoomTextureChangedMessage>(this, _session, static (service, message) => service.RecountRoom(message.Room));
        _messenger.RegisterInSession<LevelStatisticsService, RoomPropertiesChangedMessage>(this, _session, static (service, message) => service.RecountRoom(message.Room));
    }

    private void Ask(Request request)
    {
        if (_isDisposed || !_settings.Get(UiStateSettings.CurrentLayout).ShowStats)
            return;

        lock (_requestLock)
        {
            if (_counting)
            {
                _pending = _pending is { } pending ? pending.Merge(request) : request;
                return;
            }

            _counting = true;
        }

        _ = CountAsync(request);
    }

    // Counts on the pool and announces on the thread that asked (the UI thread has a synchronization context, so the await comes back to it), then runs the request that
    // came meanwhile, if any, with what the level holds then.
    private async Task CountAsync(Request request)
    {
        try
        {
            for (Request? next = request; next is { } current && !_isDisposed; next = TakePending())
            {
                Snapshot snapshot = TakeSnapshot(current.RoomOnly);
                LevelStatistics? counted = await Task.Run(() => Count(snapshot));

                if (counted is not null && !_isDisposed)
                    Announce(counted, current.AnnounceEqual);
            }
        }
        catch (Exception exception)
        {
            // A recipient of the statistics failed; the next request counts again.
            s_logger.Error(exception, "The statistics of the level could not be announced.");

            lock (_requestLock)
            {
                _counting = false;
                _pending = null;
            }
        }
    }

    private Request? TakePending()
    {
        lock (_requestLock)
        {
            Request? pending = _pending;

            _pending = null;
            _counting = pending is not null;

            return pending;
        }
    }

    private Snapshot TakeSnapshot(bool roomOnly)
    {
        Level level = _session.Level;

        return new Snapshot(roomOnly, [.. level.ExistingRooms], _selection.Room, level.Settings.GameVersion, _compiled, Current);
    }

    private void Announce(LevelStatistics counted, bool announceEqual)
    {
        LevelStatistics previous = Current;

        if (!announceEqual && counted == previous)
            return;

        Volatile.Write(ref _current, counted);
        _messenger.Send(new LevelStatisticsChangedMessage(previous, counted));
    }

    private static LevelStatistics? Count(Snapshot snapshot)
    {
        try
        {
            if (snapshot.RoomOnly)
            {
                (int roomVertices, int roomFaces) = snapshot.SelectedRoom is { } room
                    ? CountGeometry(room)
                    : (snapshot.Previous.RoomVertices, snapshot.Previous.RoomFaces);

                return snapshot.Previous with { RoomVertices = roomVertices, RoomFaces = roomFaces, Compiled = snapshot.Compiled };
            }

            (int vertices, int faces) = snapshot.SelectedRoom is { } selected ? CountGeometry(selected) : (0, 0);
            ObjectCounts levelObjects = ObjectCounts.None;
            ObjectCounts roomObjects = ObjectCounts.None;

            foreach (Room room in snapshot.Rooms)
            {
                ObjectCounts objects = ObjectCounts.Of(room, snapshot.Game);

                levelObjects += objects;

                if (room == snapshot.SelectedRoom)
                    roomObjects = objects;
            }

            return new LevelStatistics(snapshot.Rooms.Length, levelObjects, roomObjects, vertices, faces, snapshot.Compiled);
        }
        catch (Exception exception)
        {
            // The objects and the geometry of the rooms are read while the editor may change them; the change that interrupted the count asks for another one.
            s_logger.Warn(exception, "The statistics of the level were changed faster than they were counted.");
            return null;
        }
    }

    private static (int Vertices, int Faces) CountGeometry(Room room)
    {
        room.GetGeometryStatistics(out int vertices, out int faces);

        return (vertices, faces);
    }

    // A count asked for: of the selected room alone or of the whole level, and whether it is announced even when nothing changed. Requests that wait together count the
    // whole level unless each was of the selected room alone, and are announced as any of them would be.
    private readonly record struct Request(bool RoomOnly, bool AnnounceEqual)
    {
        public Request Merge(Request other)
            => new(RoomOnly && other.RoomOnly, AnnounceEqual || other.AnnounceEqual);
    }

    // What a count reads, taken on the thread of the request.
    private sealed record Snapshot(bool RoomOnly, Room[] Rooms, Room? SelectedRoom, TRVersion.Game Game, CompiledLevelCounts? Compiled, LevelStatistics Previous);
}
