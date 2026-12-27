using CommunityToolkit.Mvvm.Messaging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using System.Linq;
using TombLib;
using TombLib.LevelData;
using TombLib.Extensions.Hosting;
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
    private readonly SortedDictionary<WadPlace, Happened> _happened = [];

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

        messenger.Register<OpenWads, WadSessionChangedMessage>(this, static (wads, message) => wads.Add(GetPlace(message.Area), Happened.Replaced));
        messenger.Register<OpenWads, WadChangedMessage>(this, static (wads, message) => wads.Add(message.Session, Happened.Changed));
        messenger.Register<OpenWads, WadSavedMessage>(this, static (wads, message) => wads.Add(message.Session, Happened.Saved));
    }

    /// <inheritdoc />
    public event Action<WadPlace>? Opened;

    /// <inheritdoc />
    public event Action<WadPlace>? Closed;

    /// <inheritdoc />
    public event Action<WadPlace>? Changed;

    /// <inheritdoc />
    public event Action<WadPlace>? Saved;

    [Flags]
    private enum Happened
    {
        Nothing = 0,
        Replaced = 1,
        Changed = 2,
        Saved = 4
    }

    /// <inheritdoc />
    public OpenWad? Get(WadPlace place)
    {
        OpenWad? wad = null;

        _dispatcher.RunOnUiThread(() => wad = GetSession(place) is { } session ? Read(session) : null);

        return wad;
    }

    /// <summary>
    /// Stops listening.
    /// </summary>
    public void Dispose()
        => _messenger.UnregisterAll(this);

    private static WadPlace GetPlace(WadArea area)
        => area is WadArea.Source ? WadPlace.Source : WadPlace.Destination;

    private static OpenWad Read(WadSession session)
    {
        WadDocumentState document = WadDocumentState.Of(session);
        Wad2 wad = session.Wad;

        return new OpenWad
        {
            FileName = document.FileName,
            Engine = wad.GameVersion.Native().ToString(),
            HasUnsavedChanges = document.HasUnsavedChanges,
            Objects =
            [
                .. wad.Moveables.Values.Select(moveable => new WadObject
                {
                    Slot = WadSlots.GetSlot(moveable.Id),
                    Name = TrCatalog.GetMoveableName(wad.GameVersion, moveable.Id.TypeId),
                    MeshCount = moveable.Bones.Count,
                    PolygonCount = moveable.Bones.Sum(static bone => bone.Mesh?.Polys.Count ?? 0),
                    Lighting = GetLighting(moveable.Bones.Select(static bone => bone.Mesh).OfType<WadMesh>()),
                    AnimationCount = moveable.Animations.Count
                }),
                .. wad.Statics.Values.Select(wadStatic => new WadObject
                {
                    Slot = WadSlots.GetSlot(wadStatic.Id),
                    Name = TrCatalog.GetStaticName(wad.GameVersion, wadStatic.Id.TypeId),
                    MeshCount = 1,
                    PolygonCount = wadStatic.Mesh.Polys.Count,
                    Lighting = GetLighting([wadStatic.Mesh])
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

        return types.Length != 1 ? null : types[0] is WadMeshLightingType.VertexColors ? WadLighting.Static : WadLighting.Dynamic;
    }

    private WadSession? GetSession(WadPlace place)
        => place switch
        {
            WadPlace.Destination => _workspace.Destination,
            WadPlace.Source => _workspace.Source,
            _ => throw new ArgumentOutOfRangeException(nameof(place), place, "A wad is open in the place of the destination or of the source.")
        };

    private void Add(WadSession session, Happened happened)
    {
        if (session == _workspace.Destination)
            Add(WadPlace.Destination, happened);
        else if (session == _workspace.Source)
            Add(WadPlace.Source, happened);
    }

    private void Add(WadPlace place, Happened happened)
    {
        bool isPosted = _happened.Count > 0;

        _happened[place] = _happened.GetValueOrDefault(place) | happened;

        if (isPosted)
            return;

        if (_dispatcher is null)
            RaiseAll();
        else
            _dispatcher.Post(RaiseAll);
    }

    private void RaiseAll()
    {
        KeyValuePair<WadPlace, Happened>[] places = [.. _happened];

        // What the handlers do is told in a turn after this one.
        _happened.Clear();

        foreach ((WadPlace place, Happened happened) in places)
        {
            if (happened.HasFlag(Happened.Replaced))
                Raise(GetSession(place) is null ? Closed : Opened, place);
            else if (happened.HasFlag(Happened.Changed))
                Raise(Changed, place);

            if (happened.HasFlag(Happened.Saved))
                Raise(Saved, place);
        }
    }

    private void Raise(Action<WadPlace>? handlers, WadPlace place)
        => _notices.Raise(handlers, handler => handler(place));
}
