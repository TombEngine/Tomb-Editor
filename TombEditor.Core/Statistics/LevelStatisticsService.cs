using CommunityToolkit.Mvvm.Messaging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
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
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;

namespace TombEditor.Statistics;

/// <summary>
/// The statistics of the level of one level session. The objects of the rooms and the geometry of the selected room are counted on the thread of the request, which is the UI
/// thread, the meshes in the selected room on a thread of the pool, and the result is announced back on the thread of the request.
/// </summary>
/// <remarks>
/// An edit changes the lists of a room and its geometry in place, so only the thread that edits can read them. The objects of 512 rooms of 12 by 12 sectors take about 1 ms, and
/// the requests of an edit that changes many objects are counted together. The meshes, which can be large, are not changed in place. The service ends with its session: a count
/// that ends later is dropped.
/// </remarks>
public sealed class LevelStatisticsService : ILevelStatistics, IDisposable
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private readonly LevelSession _session;
    private readonly ISelectionService _selection;
    private readonly ISettings _settings;
    private readonly IMessenger _messenger;
    private readonly IUiDispatcher? _dispatcher;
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
    /// The messenger of the program, on which the statistics are announced and the changes of the selected rooms and an apply of the settings (which may show the statistics
    /// bar) are heard, on the channel of the session.
    /// </param>
    /// <param name="dispatcher">The dispatcher of the UI thread, on which a compile is taken; without one, it is taken on the thread that compiled.</param>
    public LevelStatisticsService(LevelSession session, ISelectionService selection, ISettings settings, IMessenger messenger, IUiDispatcher? dispatcher = null)
    {
        _session = session;
        _selection = selection;
        _settings = settings;
        _messenger = messenger;
        _dispatcher = dispatcher;

        _messenger.RegisterInSession<LevelStatisticsService, RoomSelectionChangedMessage>(this, session, static (service, _) => service.Recount());
        _messenger.RegisterInSession<LevelStatisticsService, SettingsAppliedMessage>(this, session, static (service, _) => service.Recount());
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
        => _dispatcher.RunOnUiThread(() => TakeCompile(counts));

    private void TakeCompile(CompiledLevelCounts counts)
    {
        if (_isDisposed)
            return;

        _compiled = counts;
        Ask(new Request(RoomOnly: false, AnnounceEqual: true));
        _messenger.Send(new LevelCompiledMessage(counts));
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

    // Counts the rooms on the thread that asked and the meshes on the pool, and announces on the thread that asked (the UI thread has a synchronization context, so the await comes
    // back to it), then runs the request that came meanwhile, if any, with what the level holds then.
    private async Task CountAsync(Request request)
    {
        try
        {
            for (Request? next = request; next is { } current && !_isDisposed; next = TakePending())
            {
                LevelStatistics counted = CountRooms(current.RoomOnly);

                if (_selection.Room is { } room)
                {
                    RoomGeometryStatistics geometry = RoomGeometryStatistics.Begin(room);
                    (int vertices, int faces) = await Task.Run(geometry.Count);

                    counted = counted with { RoomVertices = vertices, RoomFaces = faces };
                }
                else
                {
                    // The requests that come meanwhile are counted together here too.
                    await Task.Run(static () => { });
                }

                if (!_isDisposed)
                    Announce(counted, current.AnnounceEqual);
            }
        }
        catch (Exception exception)
        {
            // The next request counts again.
            s_logger.Error(exception, "The statistics of the level could not be counted or announced.");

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

    // Counts everything but the geometry of the selected room. For a change of the selected room alone, everything else stays as it was counted before.
    private LevelStatistics CountRooms(bool roomOnly)
    {
        LevelStatistics previous = Current;

        if (roomOnly)
            return previous with { Compiled = _compiled };

        Level level = _session.Level;
        Room? selected = _selection.Room;
        TRVersion.Game game = level.Settings.GameVersion;
        int roomCount = 0;
        ObjectCounts levelObjects = ObjectCounts.None;
        ObjectCounts roomObjects = ObjectCounts.None;

        foreach (Room? room in level.Rooms)
        {
            if (room is null)
                continue;

            ObjectCounts objects = ObjectCounts.Of(room, game);

            roomCount++;
            levelObjects += objects;

            if (room == selected)
                roomObjects = objects;
        }

        return new LevelStatistics(roomCount, levelObjects, roomObjects, RoomVertices: 0, RoomFaces: 0, _compiled);
    }

    private void Announce(LevelStatistics counted, bool announceEqual)
    {
        LevelStatistics previous = Current;

        if (!announceEqual && counted == previous)
            return;

        Volatile.Write(ref _current, counted);
        _messenger.Send(new LevelStatisticsChangedMessage(previous, counted));
    }

    // A count asked for: of the selected room alone or of the whole level, and whether it is announced even when nothing changed. Requests that wait together count the
    // whole level unless each was of the selected room alone, and are announced as any of them would be.
    private readonly record struct Request(bool RoomOnly, bool AnnounceEqual)
    {
        public Request Merge(Request other)
            => new(RoomOnly && other.RoomOnly, AnnounceEqual || other.AnnounceEqual);
    }
}
