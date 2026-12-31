using CommunityToolkit.Mvvm.Messaging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using TombEditor.Documents;
using TombEditor.Extensions;
using TombEditor.LevelFiles;
using TombEditor.Lighting;
using TombEditor.Sessions;
using TombLib.Extensions.Hosting;
using TombLib.IO;
using TombLib.Workbench.Files;
using TombLib.Workbench.Threading;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Tells extensions about the level of the current session, and reads it for them.
/// </summary>
public sealed class OpenLevelInfo : IOpenLevel, IDisposable
{
    private readonly ILevelSessionHost _sessions;
    private readonly ICurrent<ILevelDocument> _document;
    private readonly LevelReader _reader;
    private readonly SectorReader _sectors;
    private readonly DrawnRoomReader _drawn;
    private readonly ICurrent<ILevelLighting> _lighting;
    private readonly IMessenger _messenger;
    private readonly IUiDispatcher? _dispatcher;
    private readonly ExtensionNotices _notices;
    private readonly NoticeQueue<Notice> _queue;
    private readonly LevelChangeLog _log;
    private readonly OpenLevelMark _mark;

    /// <summary>
    /// Initializes a new instance of the <see cref="OpenLevelInfo"/> class and starts listening.
    /// </summary>
    /// <param name="sessions">Gives the current session.</param>
    /// <param name="document">Knows whether the open level has unsaved changes.</param>
    /// <param name="reader">Copies the level.</param>
    /// <param name="sectors">Copies the sectors of its rooms.</param>
    /// <param name="drawn">Copies the faces that its rooms draw.</param>
    /// <param name="lighting">Gives the light of those faces.</param>
    /// <param name="messenger">The messenger of the program.</param>
    /// <param name="ids">Numbers the rooms and the objects.</param>
    /// <param name="notices">Calls the extensions.</param>
    /// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to work on the thread of the caller.</param>
    /// <param name="mark">The mark of the file that this window has open, or <see langword="null"/> when it marks none.</param>
    public OpenLevelInfo(ILevelSessionHost sessions, ICurrent<ILevelDocument> document, LevelReader reader, SectorReader sectors, DrawnRoomReader drawn,
        ICurrent<ILevelLighting> lighting, IMessenger messenger, LevelIds ids, ExtensionNotices notices, IUiDispatcher? dispatcher = null, OpenLevelMark? mark = null)
    {
        _sessions = sessions;
        _document = document;
        _reader = reader;
        _sectors = sectors;
        _drawn = drawn;
        _lighting = lighting;
        _messenger = messenger;
        _dispatcher = dispatcher;
        _notices = notices;
        _mark = mark ?? new OpenLevelMark();
        _queue = new NoticeQueue<Notice>(dispatcher, Raise, notices);
        _log = new LevelChangeLog(ids);
        _log.Open(sessions.Current?.Level);

        messenger.Register<OpenLevelInfo, LevelOpenedMessage>(this, static (level, _) =>
        {
            level._log.Open(level._sessions.Current?.Level);
            level.Add(Notice.Opened);
        });
        messenger.Register<OpenLevelInfo, LevelChangedMessage>(this, static (level, message) =>
        {
            level._log.Add(message.Change, level._sessions.Current?.Level);
            level.Add(Notice.Changed);
        });
        messenger.Register<OpenLevelInfo, LevelSavedMessage>(this, static (level, _) =>
        {
            level._log.AddSave(level._sessions.Current?.Level);
            level.Add(Notice.Saved);
        });
        messenger.Register<OpenLevelInfo, LevelLeavingMessage>(this, static (level, _) => level._queue.TellNow());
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
    public string? FileName => _sessions.Current is { } session ? LevelReader.GetFileName(session.Level) : null;

    /// <inheritdoc />
    public long Revision => _log.Revision;

    /// <inheritdoc />
    public Task<LevelFileState?> ReadFileStateAsync(CancellationToken cancellationToken = default)
        => _dispatcher.RunOnUiThreadAsync(ReadFileState, cancellationToken);

    /// <inheritdoc />
    public Task<bool> IsOpenElsewhereAsync(string path, CancellationToken cancellationToken = default)
        => Path.IsPathFullyQualified(path)
            ? _dispatcher.RunOnUiThreadAsync(() => _mark.IsOpenElsewhere(path), cancellationToken)
            : throw new ArgumentException($"\"{path}\" is not a full path.", nameof(path));

    /// <inheritdoc />
    public Task<LevelChanges?> GetChangesSinceAsync(long revision, CancellationToken cancellationToken = default)
        => _dispatcher.RunOnUiThreadAsync(() => _log.GetSince(revision, _sessions.Current?.Level), cancellationToken);

    /// <inheritdoc />
    public Task<LevelContent?> ReadAsync(CancellationToken cancellationToken = default)
        => _dispatcher.RunOnUiThreadAsync(Read, cancellationToken);

    /// <inheritdoc />
    public Task<LevelObjects?> ReadObjectsAsync(IReadOnlyCollection<ObjectId> objects, CancellationToken cancellationToken = default)
    {
        HashSet<ObjectId> wanted = [.. objects];

        return _dispatcher.RunOnUiThreadAsync(() =>
        {
            if (_sessions.Current is not { } session)
                return null;

            _log.LookThrough(session.Level);

            return new LevelObjects(Revision, _reader.ReadObjects(session.Level, wanted));
        }, cancellationToken);
    }

    /// <inheritdoc />
    public Task<RoomSectors?> ReadSectorsAsync(RoomId room, CancellationToken cancellationToken = default)
        => _dispatcher.RunOnUiThreadAsync(() => _sessions.Current is { } session ? _sectors.Read(session.Level, room, Revision) : null, cancellationToken);

    /// <inheritdoc />
    public Task<DrawnRoom?> ReadDrawnAsync(RoomId room, CancellationToken cancellationToken = default)
        => ReadDrawnAsync(room, string.Empty, cancellationToken);

    /// <summary>Gives the level to one extension.</summary>
    /// <param name="extension">The id of the extension.</param>
    /// <returns>The level, whose drawn faces tell which ones the extension added.</returns>
    public IOpenLevel For(string extension)
        => new OwnView(this, extension);

    /// <summary>
    /// Stops listening.
    /// </summary>
    public void Dispose()
        => _messenger.UnregisterAll(this);

    // On the UI thread, where no save can come between the two looks.
    private LevelFileState? ReadFileState()
    {
        if (_sessions.Current is not { } session || LevelReader.GetFileName(session.Level) is not { } file)
            return null;

        // The level settings can name another file, which was never read here.
        DiskFileStamp? known = FilePaths.AreSameFile(session.Level.KnownFile?.Path, file) ? session.Level.KnownFile : null;

        return DiskFileStamp.IsChanged(file, known) ? LevelFileState.Changed : File.Exists(file) ? LevelFileState.Unchanged : LevelFileState.Missing;
    }

    private LevelContent? Read()
    {
        if (_sessions.Current is not { } session)
            return null;

        _log.LookThrough(session.Level);

        return _reader.Read(session.Level, _document.Value.HasUnsavedChanges, Revision);
    }

    private Task<DrawnRoom?> ReadDrawnAsync(RoomId room, string extension, CancellationToken cancellationToken)
        => _dispatcher.RunOnUiThreadAsync(() => _sessions.Current is { } session ? _drawn.Read(session.Level, room, Revision, _lighting.Value, extension) : null, cancellationToken);

    private Func<LevelNotice, Task>? GetHandlers(Notice notice) => notice switch
    {
        Notice.Opened => Opened,
        Notice.Changed => Changed,
        _ => Saved
    };

    private void Raise(Notice notice, string? author)
        => _ = _notices.RaiseAsync(GetHandlers(notice), extension => new LevelNotice(Revision) { IsOwn = author is not null && author == extension });

    // Work in the background can mark the level as changed.
    private void Add(Notice notice)
        => _dispatcher.RunOnUiThread(() => _queue.Add(notice));

    /// <summary>The level as one extension sees it. All but its own added faces is the same for every extension.</summary>
    private sealed class OwnView(OpenLevelInfo level, string extension) : IOpenLevel
    {
        /// <inheritdoc />
        public event Func<LevelNotice, Task> Opened
        {
            add => level.Opened += value;
            remove => level.Opened -= value;
        }

        /// <inheritdoc />
        public event Func<LevelNotice, Task> Changed
        {
            add => level.Changed += value;
            remove => level.Changed -= value;
        }

        /// <inheritdoc />
        public event Func<LevelNotice, Task> Saved
        {
            add => level.Saved += value;
            remove => level.Saved -= value;
        }

        /// <inheritdoc />
        public string? FileName => level.FileName;

        /// <inheritdoc />
        public long Revision => level.Revision;

        /// <inheritdoc />
        public Task<LevelFileState?> ReadFileStateAsync(CancellationToken cancellationToken = default)
            => level.ReadFileStateAsync(cancellationToken);

        /// <inheritdoc />
        public Task<bool> IsOpenElsewhereAsync(string path, CancellationToken cancellationToken = default)
            => level.IsOpenElsewhereAsync(path, cancellationToken);

        /// <inheritdoc />
        public Task<LevelChanges?> GetChangesSinceAsync(long revision, CancellationToken cancellationToken = default)
            => level.GetChangesSinceAsync(revision, cancellationToken);

        /// <inheritdoc />
        public Task<LevelContent?> ReadAsync(CancellationToken cancellationToken = default)
            => level.ReadAsync(cancellationToken);

        /// <inheritdoc />
        public Task<LevelObjects?> ReadObjectsAsync(IReadOnlyCollection<ObjectId> objects, CancellationToken cancellationToken = default)
            => level.ReadObjectsAsync(objects, cancellationToken);

        /// <inheritdoc />
        public Task<RoomSectors?> ReadSectorsAsync(RoomId room, CancellationToken cancellationToken = default)
            => level.ReadSectorsAsync(room, cancellationToken);

        /// <inheritdoc />
        public Task<DrawnRoom?> ReadDrawnAsync(RoomId room, CancellationToken cancellationToken = default)
            => level.ReadDrawnAsync(room, extension, cancellationToken);
    }
}
