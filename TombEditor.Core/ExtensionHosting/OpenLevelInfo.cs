using CommunityToolkit.Mvvm.Messaging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombEditor.Documents;
using TombEditor.Extensions;
using TombEditor.Lighting;
using TombEditor.Sessions;
using TombLib.Extensions.Hosting;
using TombLib.LevelData;
using TombLib.Workbench.Threading;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Tells extensions about the level of the current session, and reads it for them.
/// </summary>
public sealed class OpenLevelInfo : IOpenLevel, IDisposable
{
    // They are lit side by side, so a few more than a machine has cores.
    private const int RoomsAtOnce = 32;

    private readonly ILevelSessionHost _sessions;
    private readonly ICurrent<ILevelDocument> _document;
    private readonly ICurrent<ILevelLighting> _lighting;
    private readonly LevelIds _ids;
    private readonly LevelReader _reader;
    private readonly SectorReader _sectors;
    private readonly DrawnRoomReader _drawn;
    private readonly IMessenger _messenger;
    private readonly IUiDispatcher? _dispatcher;
    private readonly ExtensionNotices _notices;
    private readonly NoticeQueue<Notice> _queue;

    private long _revision;

    /// <summary>
    /// Initializes a new instance of the <see cref="OpenLevelInfo"/> class and starts listening.
    /// </summary>
    /// <param name="sessions">Gives the current session.</param>
    /// <param name="document">Knows whether the open level has unsaved changes.</param>
    /// <param name="lighting">Lights the rooms of the open level.</param>
    /// <param name="ids">Knows the numbers of the rooms.</param>
    /// <param name="reader">Copies the level.</param>
    /// <param name="sectors">Copies the sectors of its rooms.</param>
    /// <param name="drawn">Copies the faces that its rooms draw.</param>
    /// <param name="messenger">The messenger of the program.</param>
    /// <param name="notices">Calls the extensions.</param>
    /// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to work on the thread of the caller.</param>
    public OpenLevelInfo(ILevelSessionHost sessions, ICurrent<ILevelDocument> document, ICurrent<ILevelLighting> lighting, LevelIds ids, LevelReader reader, SectorReader sectors,
        DrawnRoomReader drawn, IMessenger messenger, ExtensionNotices notices, IUiDispatcher? dispatcher = null)
    {
        _sessions = sessions;
        _document = document;
        _lighting = lighting;
        _ids = ids;
        _reader = reader;
        _sectors = sectors;
        _drawn = drawn;
        _messenger = messenger;
        _dispatcher = dispatcher;
        _notices = notices;
        _queue = new NoticeQueue<Notice>(dispatcher, Raise, notices);

        messenger.Register<OpenLevelInfo, LevelOpenedMessage>(this, static (level, _) => level.AddRevision(Notice.Opened));
        messenger.Register<OpenLevelInfo, LevelChangedMessage>(this, static (level, _) => level.AddRevision(Notice.Changed));
        messenger.Register<OpenLevelInfo, LevelSavedMessage>(this, static (level, _) => level.Add(Notice.Saved));
    }

    /// <inheritdoc />
    public event Func<LevelNotice, Task>? Opened;

    /// <inheritdoc />
    public event Func<LevelNotice, Task>? Changed;

    /// <inheritdoc />
    public event Func<LevelNotice, Task>? Saved;

    // In the order in which they are told.
    private enum Notice
    {
        Opened,
        Changed,
        Saved
    }

    /// <inheritdoc />
    public string? FileName => _sessions.Current?.Level.Settings.LevelFilePath is { Length: > 0 } file ? file : null;

    /// <inheritdoc />
    public long Revision => Interlocked.Read(ref _revision);

    /// <inheritdoc />
    public Task<LevelContent?> ReadAsync(CancellationToken cancellationToken = default)
        => _dispatcher.RunOnUiThreadAsync(() => _sessions.Current is { } session ? _reader.Read(session.Level, _document.Value.HasUnsavedChanges, Revision) : null, cancellationToken);

    /// <inheritdoc />
    public Task<RoomSectors?> ReadSectorsAsync(RoomId room, CancellationToken cancellationToken = default)
        => _dispatcher.RunOnUiThreadAsync(() => _sessions.Current is { } session ? _sectors.Read(session.Level, room, Revision) : null, cancellationToken);

    /// <inheritdoc />
    public Task<DrawnRoom?> ReadDrawnAsync(RoomId room, CancellationToken cancellationToken = default)
        => _dispatcher.RunOnUiThreadAsync(() => _sessions.Current is { } session ? _drawn.Read(session.Level, room, Revision) : null, cancellationToken);

    /// <inheritdoc />
    public async Task LightRoomsAsync(IReadOnlyList<RoomId>? rooms = null, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<Room> wanted = await _dispatcher.RunOnUiThreadAsync<IReadOnlyList<Room>>(
            () => _sessions.Current is { } session ? [.. session.Level.ExistingRooms.Where(room => rooms is null || rooms.Contains(_ids.GetId(room)))] : [], cancellationToken);

        foreach (Room[] part in wanted.Chunk(RoomsAtOnce))
        {
            // The user can delete one of the rooms between two parts, or open another level.
            await _dispatcher.RunOnUiThreadAsync(
                () =>
                {
                    if (_sessions.Current is { } session)
                        _lighting.Value.LightPending(part.Where(room => room.ExistsInLevel && room.Level == session.Level));

                    return true;
                },
                cancellationToken);
        }
    }

    /// <summary>
    /// Stops listening.
    /// </summary>
    public void Dispose()
        => _messenger.UnregisterAll(this);

    private Func<LevelNotice, Task>? GetHandlers(Notice notice) => notice switch
    {
        Notice.Opened => Opened,
        Notice.Changed => Changed,
        _ => Saved
    };

    private void Raise(Notice notice, string? author)
        => _ = _notices.RaiseAsync(GetHandlers(notice), extension => new LevelNotice(Revision) { IsOwn = author is not null && author == extension });

    private void AddRevision(Notice notice)
    {
        Interlocked.Increment(ref _revision);
        Add(notice);
    }

    // Work in the background can mark the level as changed.
    private void Add(Notice notice)
        => _dispatcher.RunOnUiThread(() => _queue.Add(notice));
}
