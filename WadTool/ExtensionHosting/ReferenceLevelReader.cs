#nullable enable

using CommunityToolkit.Mvvm.Messaging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Extensions;
using TombLib.Extensions.GameData;
using TombLib.Extensions.Hosting;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Sounds;
using TombLib.Wad;
using TombLib.Workbench.Threading;
using WadTool.Extensions;
using WadTool.Features.Main;
using WadTool.Services;

namespace WadTool.ExtensionHosting;

/// <summary>
/// Loads and reads the reference level for the extensions.
/// </summary>
public sealed class ReferenceLevelReader : IReferenceLevel, IDisposable
{
    private readonly WadToolShell _shell;
    private readonly IReferenceLevelService _service;
    private readonly IMessenger _messenger;
    private readonly WadFileRuns _files;
    private readonly IUiDispatcher? _dispatcher;
    private readonly NoticeQueue<bool> _queue;

    /// <summary>
    /// Initializes a new instance of the <see cref="ReferenceLevelReader"/> class and starts listening.
    /// </summary>
    /// <param name="shell">The operations of the main window.</param>
    /// <param name="service">Holds the reference level.</param>
    /// <param name="messenger">The messenger of WadTool.</param>
    /// <param name="files">Runs the operations and says how they ended.</param>
    /// <param name="notices">Calls the extensions.</param>
    /// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to work on the thread of the caller.</param>
    public ReferenceLevelReader(WadToolShell shell, IReferenceLevelService service, IMessenger messenger, WadFileRuns files, ExtensionNotices notices, IUiDispatcher? dispatcher = null)
    {
        _shell = shell;
        _service = service;
        _messenger = messenger;
        _files = files;
        _dispatcher = dispatcher;
        _queue = new NoticeQueue<bool>(dispatcher, (_, _) => notices.Raise(Changed, new ReferenceLevelNotice()));

        messenger.Register<ReferenceLevelReader, ReferenceLevelChangedMessage>(this, static (reader, _) => reader._queue.Add(true));
    }

    /// <inheritdoc />
    public event Func<ReferenceLevelNotice, Task>? Changed;

    /// <inheritdoc />
    public Task<ReferenceLevel?> ReadAsync(CancellationToken cancellationToken = default)
        => _dispatcher.RunOnUiThreadAsync(() => _service.Level is { } level ? Read(level) : null, cancellationToken);

    /// <inheritdoc />
    public Task<WadFileOutcome> LoadAsync(string file, CancellationToken cancellationToken = default)
    {
        WadFileRuns.CheckPath(file);

        return _files.RunAsync(() => _files.GetOutcome(_shell.LoadReference(file)), cancellationToken);
    }

    /// <inheritdoc />
    public Task<WadFileOutcome> UnloadAsync(CancellationToken cancellationToken = default)
        => _files.RunAsync(Unload, cancellationToken);

    /// <summary>
    /// Stops listening.
    /// </summary>
    public void Dispose()
        => _messenger.UnregisterAll(this);

    private static ReferenceLevel Read(Level level)
    {
        LevelSettings settings = level.Settings;
        IReadOnlyList<LevelSound> sounds = LevelSounds.Of(settings);

        return new ReferenceLevel
        {
            FileName = settings.LevelFilePath,
            Engine = EngineCatalog.GetName(settings.GameVersion.Native()),
            Objects =
            [
                .. level.ExistingRooms.SelectMany(static room => room.Objects).Select(GetSlot).OfType<WadSlot>().CountBy(static slot => slot)
                    .Select(static slot => new ReferenceObject(slot.Key, slot.Value)).OrderBy(static used => used.Slot.Kind).ThenBy(static used => used.Slot.Number)
            ],
            Sounds = [.. sounds.Where(static sound => sound.Info is not null).Select(sound => Read(sound, settings))],
            MissingSounds = [.. sounds.Where(static sound => sound.Info is null).Select(sound => Read(sound, settings))],
            Catalogs =
            [
                .. settings.SoundCatalogs.Select(catalog => new ReferenceCatalog(GetFile(catalog, settings))
                {
                    Problem = catalog.LoadException?.Message,
                    SoundCount = catalog.LoadException is null ? catalog.Sounds?.SoundInfos.Count ?? 0 : 0
                })
            ]
        };
    }

    private static ReferenceSound Read(LevelSound sound, LevelSettings settings) => new(sound.Id, sound.Name)
    {
        IsIncluded = sound.Selected,
        SampleCount = sound.Info?.Samples.Count ?? 0,
        Catalog = sound.Catalog is { } catalog ? GetFile(settings.SoundCatalogs[catalog], settings) : null
    };

    private static string GetFile(ReferencedSoundCatalog catalog, LevelSettings settings)
        => string.IsNullOrEmpty(catalog.Path) ? string.Empty : settings.MakeAbsolute(catalog.Path);

    private static WadSlot? GetSlot(PositionBasedObjectInstance instance) => instance switch
    {
        MoveableInstance moveable => WadSlots.GetSlot(moveable.WadObjectId),
        StaticInstance wadStatic => WadSlots.GetSlot(wadStatic.WadObjectId),
        SpriteInstance { Sequence: >= 0 } sprite => WadSlots.GetSlot(new WadSpriteSequenceId((uint)sprite.Sequence)),
        _ => null
    };

    private WadFileOutcome Unload()
    {
        if (_service.Level is null)
            return new WadFileOutcome(OutcomeKind.Unchanged);

        _shell.UnloadReference();

        return new WadFileOutcome(OutcomeKind.Done);
    }
}
