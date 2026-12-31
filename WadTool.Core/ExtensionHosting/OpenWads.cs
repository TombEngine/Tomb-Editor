using CommunityToolkit.Mvvm.Messaging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using TombLib;
using TombLib.Extensions;
using TombLib.Extensions.GameData;
using TombLib.Extensions.Hosting;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.WadValidation;
using TombLib.Wad;
using TombLib.Wad.Catalog;
using TombLib.Workbench.Threading;
using WadTool.Documents;
using WadTool.Extensions;
using WadTool.Sessions;

namespace WadTool.ExtensionHosting;

/// <summary>
/// Tells the extensions about the wads of the workspace.
/// </summary>
/// <remarks>
/// The messages of WadTool come in the middle of its work: a wad that takes a role is marked saved only after that, for example. So the notices are collected and raised in a turn of their own
/// on the UI thread, one of a kind for each wad.
/// </remarks>
public sealed class OpenWads : IOpenWads, IDisposable
{
    private readonly IWadWorkspace _workspace;
    private readonly IMessenger _messenger;
    private readonly ExtensionNotices _notices;
    private readonly IUiDispatcher? _dispatcher;
    private readonly NoticeQueue<(WadArea Area, Happened Happened)> _queue;

    // The revision with which the last opened or closed wad was told. A change that came with it is no news.
    private readonly Dictionary<WadArea, long> _replaced = [];
    private readonly Dictionary<WadArea, long> _revisions = new() { [WadArea.Destination] = 1, [WadArea.Source] = 1 };

    /// <summary>
    /// Initializes a new instance of the <see cref="OpenWads"/> class and starts listening.
    /// </summary>
    /// <param name="workspace">The open wads.</param>
    /// <param name="messenger">The messenger of WadTool.</param>
    /// <param name="notices">Calls the extensions.</param>
    /// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to work on the thread of the caller.</param>
    public OpenWads(IWadWorkspace workspace, IMessenger messenger, ExtensionNotices notices, IUiDispatcher? dispatcher = null)
    {
        _workspace = workspace;
        _messenger = messenger;
        _notices = notices;
        _dispatcher = dispatcher;
        _queue = new NoticeQueue<(WadArea Area, Happened Happened)>(dispatcher, (notice, author) => Raise(notice.Area, notice.Happened, author), notices);

        messenger.Register<OpenWads, WadSessionChangedMessage>(this, static (wads, message) => wads.Add(message.Area, Happened.Replaced));
        messenger.Register<OpenWads, WadChangedMessage>(this, static (wads, message) => wads.Add(message.Session, Happened.Changed));
        messenger.Register<OpenWads, WadSavedMessage>(this, static (wads, message) => wads.Add(message.Session, Happened.Saved));
    }

    /// <inheritdoc />
    public event Func<WadNotice, Task>? Opened;

    /// <inheritdoc />
    public event Func<WadNotice, Task>? Closed;

    /// <inheritdoc />
    public event Func<WadNotice, Task>? Changed;

    /// <inheritdoc />
    public event Func<WadNotice, Task>? Saved;

    // In the order in which they are told.
    private enum Happened
    {
        Replaced,
        Changed,
        Saved
    }

    /// <inheritdoc />
    public bool IsOpen(WadPlace place)
    {
        WadArea area = WadPlaces.GetArea(place);
        bool isOpen = false;

        _dispatcher.RunOnUiThread(() => isOpen = _workspace.Get(area) is not null);

        return isOpen;
    }

    /// <inheritdoc />
    public string? GetFileName(WadPlace place)
    {
        WadArea area = WadPlaces.GetArea(place);
        string? file = null;

        _dispatcher.RunOnUiThread(() => file = _workspace.Get(area) is { } session ? WadDocumentState.Of(session).FileName : null);

        return file;
    }

    /// <inheritdoc />
    public long GetRevision(WadPlace place)
    {
        WadArea area = WadPlaces.GetArea(place);
        long revision = 0;

        _dispatcher.RunOnUiThread(() => revision = _revisions[area]);

        return revision;
    }

    /// <inheritdoc />
    public Task<OpenWad?> ReadAsync(WadPlace place, CancellationToken cancellationToken = default)
    {
        WadArea area = WadPlaces.GetArea(place);

        return _dispatcher.RunOnUiThreadAsync(() => _workspace.Get(area) is { } session ? Read(session, _revisions[area]) : null, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<WadModel?> ReadModelAsync(WadPlace place, WadSlot slot, CancellationToken cancellationToken = default)
    {
        WadArea area = WadPlaces.GetArea(place);
        Task<WadModel?> read = await _dispatcher.RunOnUiThreadAsync(() => ReadModel(_workspace.Get(area)?.Wad, slot, cancellationToken), cancellationToken).ConfigureAwait(false);

        return await read.ConfigureAwait(false);
    }

    /// <inheritdoc />
    public Task<StaticValues?> ReadStaticAsync(WadPlace place, WadSlot slot, CancellationToken cancellationToken = default)
        => ReadObjectAsync(place, slot, static wadObject => wadObject is WadStatic wadStatic ? WadObjectReader.Read(wadStatic) : null, cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<SpriteImage>?> ReadSpritesAsync(WadPlace place, WadSlot slot, CancellationToken cancellationToken = default)
        => await ReadObjectAsync(place, slot, static wadObject => (wadObject as WadSpriteSequence)?.Sprites.ToArray(), cancellationToken).ConfigureAwait(false) is { } sprites
            ? await Task.Run(() => WadObjectReader.Read(sprites), cancellationToken).ConfigureAwait(false)
            : null;

    /// <inheritdoc />
    public Task<IReadOnlyList<SkeletonBone>?> ReadSkeletonAsync(WadPlace place, WadSlot slot, CancellationToken cancellationToken = default)
        => ReadObjectAsync(place, slot, static wadObject => wadObject is WadMoveable moveable ? WadObjectReader.Read(moveable.Bones) : null, cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<MoveableAnimation>?> ReadAnimationsAsync(WadPlace place, WadSlot slot, CancellationToken cancellationToken = default)
        => await ReadObjectAsync(place, slot, static wadObject => (wadObject as WadMoveable)?.Animations.ConvertAll(static animation => animation.Clone()), cancellationToken).ConfigureAwait(false) is { } animations
            ? await Task.Run(() => animations.ConvertAll(WadObjectReader.Read), cancellationToken).ConfigureAwait(false)
            : null;

    /// <inheritdoc />
    public async Task<IReadOnlyList<WadAnimatedTexture>?> ReadAnimatedTexturesAsync(WadPlace place, CancellationToken cancellationToken = default)
    {
        WadArea area = WadPlaces.GetArea(place);

        return await _dispatcher.RunOnUiThreadAsync(() => _workspace.Get(area)?.Wad.AnimatedTextureSets.ConvertAll(static set => set.Clone()), cancellationToken).ConfigureAwait(false) is { } sets
            ? await Task.Run(() => WadObjectReader.Read(sets), cancellationToken).ConfigureAwait(false)
            : null;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<WadPicture>?> ReadPicturesAsync(WadPlace place, CancellationToken cancellationToken = default)
    {
        WadArea area = WadPlaces.GetArea(place);

        return await _dispatcher.RunOnUiThreadAsync(() => _workspace.Get(area)?.Wad.MeshTexturesUnique.ToArray(), cancellationToken).ConfigureAwait(false) is { } textures
            ? await Task.Run(() => WadObjectReader.Read(textures), cancellationToken).ConfigureAwait(false)
            : null;
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<WadLuaProperty>?> ReadLuaPropertiesAsync(WadPlace place, WadSlot slot, CancellationToken cancellationToken = default)
    {
        WadArea area = WadPlaces.GetArea(place);

        return _dispatcher.RunOnUiThreadAsync(
            () => _workspace.Get(area)?.Wad is { } wad && Find(wad, slot) is { } wadObject ? WadLuaProperties.Read(wadObject, wad.GameVersion) : null, cancellationToken);
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<ObjectProblem>?> FindProblemsAsync(WadPlace place, IEnumerable<WadSlot>? slots = null, CancellationToken cancellationToken = default)
    {
        WadArea area = WadPlaces.GetArea(place);
        IWadObjectId[]? ids = slots is null ? null : [.. slots.Where(static slot => Enum.IsDefined(slot.Kind)).Select(WadSlots.GetId)];

        return _dispatcher.RunOnUiThreadAsync<IReadOnlyList<ObjectProblem>?>(
            () => _workspace.Get(area) is { } session ? [.. WadValidator.Validate(session.Wad, ids).Select(WadObjectReader.Read)] : null, cancellationToken);
    }

    /// <summary>
    /// Stops listening.
    /// </summary>
    public void Dispose()
        => _messenger.UnregisterAll(this);

    private Task<T?> ReadObjectAsync<T>(WadPlace place, WadSlot slot, Func<IWadObject, T?> read, CancellationToken cancellationToken)
        where T : class
    {
        WadArea area = WadPlaces.GetArea(place);

        return _dispatcher.RunOnUiThreadAsync(() => Find(_workspace.Get(area)?.Wad, slot) is { } wadObject ? read(wadObject) : null, cancellationToken);
    }

    private static IWadObject? Find(Wad2? wad, WadSlot slot)
        => Enum.IsDefined(slot.Kind) ? wad?.TryGet(WadSlots.GetId(slot)) : null;

    private static Task<WadModel?> ReadModel(Wad2? wad, WadSlot slot, CancellationToken cancellationToken)
        => wad is not null && Find(wad, slot) is { } content
            ? WadModelReader.ReadAsync(content, WadSlots.GetName(slot, wad.GameVersion), cancellationToken)
            : Task.FromResult<WadModel?>(null);

    private static OpenWad Read(WadSession session, long revision)
    {
        WadDocumentState document = WadDocumentState.Of(session);
        Wad2 wad = session.Wad;

        return new OpenWad
        {
            FileName = document.FileName,
            Engine = EngineCatalog.GetName(wad.GameVersion.Native()),
            Revision = revision,
            HasUnsavedChanges = document.HasUnsavedChanges,
            HasLostData = wad.HasUnknownData || wad.HasDamagedData,
            LoadProblems = WadObjectReader.ReadLoadProblems(wad),
            Objects =
            [
                .. wad.Moveables.Values.Select(moveable => new WadObject
                {
                    Slot = WadSlots.GetSlot(moveable.Id),
                    Name = TrCatalog.GetMoveableName(wad.GameVersion, moveable.Id.TypeId),
                    MeshCount = moveable.Bones.Count,
                    PolygonCount = moveable.Bones.Sum(static bone => bone.Mesh?.Polys.Count ?? 0),
                    Lighting = GetLighting(moveable.Bones.Select(static bone => bone.Mesh).OfType<WadMesh>()),
                    Scale = moveable.ScaleNote?.Factors ?? Vector3.One,
                    MovementScale = moveable.ScaleNote?.MovementFactors ?? Vector3.One,
                    AnimationCount = moveable.Animations.Count
                }),
                .. wad.Statics.Values.Select(wadStatic => new WadObject
                {
                    Slot = WadSlots.GetSlot(wadStatic.Id),
                    Name = TrCatalog.GetStaticName(wad.GameVersion, wadStatic.Id.TypeId),
                    MeshCount = 1,
                    PolygonCount = wadStatic.Mesh.Polys.Count,
                    Lighting = GetLighting([wadStatic.Mesh]),
                    Scale = wadStatic.ScaleNote?.Factors ?? Vector3.One
                }),
                .. wad.SpriteSequences.Values.Select(sequence => new WadObject
                {
                    Slot = WadSlots.GetSlot(sequence.Id),
                    Name = TrCatalog.GetSpriteSequenceName(wad.GameVersion, sequence.Id.TypeId),
                    SpriteCount = sequence.Sprites.Count
                })
            ]
        };
    }

    private static WadLighting? GetLighting(IEnumerable<WadMesh> meshes)
    {
        WadMeshLightingType[] types = [.. meshes.Select(static mesh => mesh.LightingType).Distinct().Take(2)];

        return types.Length != 1 ? null : types[0] is WadMeshLightingType.VertexColors ? WadLighting.VertexColors : WadLighting.Normals;
    }

    private void Add(WadSession session, Happened happened)
    {
        if (session == _workspace.Destination)
            Add(WadArea.Destination, happened);
        else if (session == _workspace.Source)
            Add(WadArea.Source, happened);
    }

    private void Add(WadArea area, Happened happened)
    {
        if (happened is not Happened.Saved)
            _revisions[area]++;

        _queue.Add((area, happened));
    }

    private void Raise(WadArea area, Happened happened, string? author)
    {
        if (happened is Happened.Replaced)
            _replaced[area] = _revisions[area];
        else if (happened is Happened.Changed && _replaced.GetValueOrDefault(area) == _revisions[area])
            return;

        Func<WadNotice, Task>? handlers = happened switch
        {
            Happened.Replaced => _workspace.Get(area) is null ? Closed : Opened,
            Happened.Changed => Changed,
            _ => Saved
        };

        _ = _notices.RaiseAsync(handlers, extension => new WadNotice(WadPlaces.GetPlace(area), _revisions[area]) { IsOwn = author is not null && author == extension });
    }
}
