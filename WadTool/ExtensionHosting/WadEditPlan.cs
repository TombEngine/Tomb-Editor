#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.Extensions;
using TombLib.Extensions.GameData;
using TombLib.Extensions.Hosting;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.Wad;
using TombLib.WPF.Services.Abstract;
using WadTool.Extensions;
using WadTool.History;
using WadTool.Operations;
using WadChange = WadTool.Extensions.WadChange;

namespace WadTool.ExtensionHosting;

/// <summary>
/// Works out what the changes of an edit make of the destination wad. It does so with a list of the objects beside the wad, so a change that is not possible leaves the wad as it is.
/// </summary>
/// <remarks>
/// The changes name the objects by their slots before the edit, so they are taken by kind and not by their order: first the objects leave and move, then they get their values and their size, and the copies come
/// last. The lighting and the textures of whole meshes are changed in the meshes themselves, as by hand, and so only when the edit is made.
/// </remarks>
internal sealed partial class WadEditPlan
{
    private readonly WadContentService _content;
    private readonly ILocalizationService _text;
    private readonly Wad2 _wad;
    private readonly WadRules _rules;

    // The objects after the edit, which are the same instances as in the wad while nothing changes them.
    private readonly Wad2 _next;

    // Where the objects are that move, or null for those that are deleted.
    private readonly Dictionary<IWadObjectId, IWadObjectId?> _targets = [];

    // What the changes have done to an object or put into a slot, so that no second change does it again.
    private readonly HashSet<(Type Change, IWadObjectId Id)> _done = [];
    private readonly List<MeshWork> _meshWork = [];
    private readonly List<WadSlot> _copied = [];

    // The meshes that the bones of a moveable had before some of them got others, in the order of the bones after the edit.
    private readonly Dictionary<WadMoveableId, IReadOnlyList<WadMesh>> _oldMeshes = [];
    private readonly List<string> _warnings = [];
    private bool _animatedTexturesAreSet;
    private bool _ownDataIsSet;

    /// <summary>
    /// Initializes a new instance of the <see cref="WadEditPlan"/> class with the changes of an edit.
    /// </summary>
    /// <param name="changes">The changes.</param>
    /// <param name="extension">The extension that they come from.</param>
    /// <param name="content">Finds the wads and copies objects.</param>
    /// <param name="text">The texts of WadTool.</param>
    /// <exception cref="WadEditRefusedException">A change is not possible.</exception>
    public WadEditPlan(IReadOnlyList<WadChange> changes, ExtensionManifest extension, WadContentService content, ILocalizationService text)
    {
        _content = content;
        _text = text;
        _wad = content.RequireWad(WadArea.Destination);
        _rules = EngineSpec.OfOrUnknown(_wad.GameVersion).Wads;
        _next = new Wad2 { GameVersion = _wad.GameVersion, Moveables = new(_wad.Moveables), Statics = new(_wad.Statics), SpriteSequences = new(_wad.SpriteSequences), AnimatedTextureSets = _wad.AnimatedTextureSets, ExtensionParts = _wad.ExtensionParts };

        ForEach<DeleteObject>(changes, (index, change) => SetTarget(index, change.Slot, null));
        ForEach<MoveObject>(changes, (index, change) => SetTarget(index, change.From, WadSlots.GetId(change.To)));

        foreach (IWadObjectId id in _targets.Keys)
            _next.Remove(id);

        ForEach<MoveObject>(changes, Move);
        ForEach<SetStatic>(changes, (index, change) => Change(index, change, changes.OfType<SetLighting>().FirstOrDefault(other => other.Slot == change.Slot)?.Lighting));
        ForEach<SetSprites>(changes, Change);
        ForEach<SetMoveable>(changes, Change);
        ForEach<SetAnimations>(changes, Change);
        ForEach<EditAnimations>(changes, Change);
        ForEach<SetLuaProperties>(changes, Change);
        ForEach<ResizeObject>(changes, Resize);
        ForEach<SetLighting>(changes, Light);
        ForEach<SetTextureMapping>(changes, Map);
        ForEach<PackTextures>(changes, Pack);
        ForEach<CreateObject>(changes, Create);
        ForEach<CopyObjects>(changes, Copy);
        ForEach<SetAnimatedTextures>(changes, Change);
        ForEach<SetPictureFile>(changes, Change);
        ReplacePictures();
        ForEach<SetOwnData>(changes, (index, change) => Set(index, change, extension));

        // The boxes are compared with the animations as they are after the edit.
        foreach ((WadMoveableId id, IReadOnlyList<WadMesh> meshes) in _oldMeshes)
        {
            if (AnimationBoxFit.Describe(_next, _next.Moveables[id], meshes) is { } warning)
                _warnings.Add(warning);
        }
    }

    /// <summary>Gets the slots of the copies.</summary>
    public IReadOnlyList<WadSlot> Copied => _copied;

    /// <summary>Gets what the editors would tell the user after the same work.</summary>
    public IReadOnlyList<string> Warnings => _warnings;

    /// <summary>Gets the meshes that <see cref="Apply"/> changes in place.</summary>
    public IReadOnlyList<WadMesh> ChangedMeshes => WadObjectOperations.GatherObjectMeshes(_next, _meshWork.SelectMany(static work => work.Ids), out _);

    /// <summary>Gets what <see cref="Apply"/> can change of them.</summary>
    public WadMeshParts ChangedParts => _meshWork.Aggregate(WadMeshParts.None, static (parts, work) => parts | work.Parts);

    /// <summary>Tells whether <see cref="Apply"/> would change the wad.</summary>
    /// <returns><see langword="false"/> when the wad is already what the edit makes of it.</returns>
    public bool IsChange()
        => !AreSame(_wad.Moveables, _next.Moveables) || !AreSame(_wad.Statics, _next.Statics) || !AreSame(_wad.SpriteSequences, _next.SpriteSequences)
            || _wad.ExtensionParts != _next.ExtensionParts
            || !AnimatedTextureSet.AreSame(_wad.AnimatedTextureSets, _next.AnimatedTextureSets)
            || (_meshWork.Count > 0 && ChangesMeshes());

    /// <summary>Finds the slot of an object after the edit.</summary>
    /// <param name="id">The slot before the edit.</param>
    /// <returns>The slot, or <see langword="null"/> when the object is gone.</returns>
    public IWadObjectId? Follow(IWadObjectId id)
        => _targets.TryGetValue(id, out IWadObjectId? target) ? target : id;

    /// <summary>Makes the wad what the edit makes of it. Nobody is told.</summary>
    public void Apply()
    {
        Fill(_wad.Moveables, _next.Moveables);
        Fill(_wad.Statics, _next.Statics);
        Fill(_wad.SpriteSequences, _next.SpriteSequences);
        _wad.ExtensionParts = _next.ExtensionParts;

        if (_animatedTexturesAreSet)
        {
            _wad.AnimatedTextureSets.Clear();
            _wad.AnimatedTextureSets.AddRange(_next.AnimatedTextureSets);
        }

        _meshWork.ForEach(work => work.Run(_wad));

        static void Fill<TId, TObject>(SortedList<TId, TObject> objects, SortedList<TId, TObject> next)
            where TId : notnull
        {
            objects.Clear();

            foreach ((TId id, TObject wadObject) in next)
                objects.Add(id, wadObject);
        }
    }

    private static bool AreSame<TId, TObject>(SortedList<TId, TObject> objects, SortedList<TId, TObject> next)
        where TId : notnull
        where TObject : class
        => objects.Count == next.Count && objects.All(pair => next.TryGetValue(pair.Key, out TObject? other) && ReferenceEquals(other, pair.Value));

    private static void ForEach<T>(IReadOnlyList<WadChange> changes, Action<int, T> work)
        where T : WadChange
    {
        for (int i = 0; i < changes.Count; i++)
        {
            if (changes[i] is T change)
                work(i, change);
        }
    }

    private void SetTarget(int index, WadSlot slot, IWadObjectId? target)
    {
        IWadObjectId id = WadSlots.GetId(slot);

        Require(index, id);

        if (target is not null && target.GetType() != id.GetType())
            throw Refuse(index, "OtherKind", target);

        if (!_targets.TryAdd(id, target))
            throw Refuse(index, "NamedTwice", id);
    }

    private void Move(int index, MoveObject change)
    {
        IWadObjectId from = WadSlots.GetId(change.From);
        IWadObjectId to = WadSlots.GetId(change.To);

        if (_next.Contains(to))
            throw Refuse(index, "Occupied", to);

        // An object that goes to its own slot is not a new one.
        if (from.Equals(to))
            WadObjectEdits.Replace(_next, _wad.TryGet(from)!);
        else
            _next.Add(to, _wad.TryGet(from)!);
    }

    private void Light(int index, SetLighting change)
    {
        IWadObjectId id = WadSlots.GetId(change.Slot);

        Require(index, id);

        IWadObjectId[] ids = [RequireOnce<SetLighting>(index, id)];

        WadMeshLightingType lighting = change.Lighting switch
        {
            WadLighting.Normals => WadMeshLightingType.Normals,
            WadLighting.VertexColors => WadMeshLightingType.VertexColors,
            _ => throw new ArgumentException($"WadTool has no lighting {change.Lighting}.")
        };

        _meshWork.Add(new MeshWork(ids, WadMeshParts.Lighting, wad => WadObjectOperations.ConvertLighting(wad, ids, lighting)));
    }

    private void Map(int index, SetTextureMapping change)
    {
        IWadObjectId id = WadSlots.GetId(change.Slot);

        Require(index, id);

        IWadObjectId[] ids = [RequireOnce<SetTextureMapping>(index, id)];
        bool isUvMapped = change.Mapping is TextureMapping.Pages || (change.Mapping is not TextureMapping.Tiles ? throw new ArgumentException($"WadTool has no mapping {change.Mapping}.") : false);

        _meshWork.Add(new MeshWork(ids, WadMeshParts.Polygons, wad => WadObjectOperations.ConvertUvMapping(wad, ids, isUvMapped)));
    }

    private void Pack(int index, PackTextures change)
    {
        IWadObjectId[] ids = [.. change.Slots.Select(WadSlots.GetId)];

        for (int i = 0; i < ids.Length; i++)
        {
            Require(index, ids[i]);
            ids[i] = RequireOnce<PackTextures>(index, ids[i]);
        }

        _meshWork.Add(new MeshWork(ids, WadMeshParts.Polygons, wad => WadObjectOperations.ConsolidateTextures(wad, ids, out _)));
    }

    // Tries the work with copies of the meshes, of which objects that share one get the same.
    private bool ChangesMeshes()
    {
        IReadOnlyList<WadMesh> meshes = ChangedMeshes;
        Dictionary<WadMesh, WadMesh> copies = meshes.ToDictionary(static mesh => mesh, static mesh => mesh.Clone());
        var trial = new Wad2 { GameVersion = _wad.GameVersion };

        foreach (IWadObjectId id in _meshWork.SelectMany(static work => work.Ids).Distinct())
        {
            switch (_next.TryGet(id))
            {
                case WadMoveable moveable:
                    var copy = new WadMoveable(moveable.Id);

                    copy.Bones.AddRange(moveable.Bones.Where(static bone => bone.Mesh is not null).Select(bone => new WadBone { Mesh = copies[bone.Mesh] }));
                    WadObjectEdits.Replace(trial, copy);
                    break;

                case WadStatic { Mesh: not null } wadStatic:
                    WadObjectEdits.Replace(trial, new WadStatic(wadStatic.Id) { Mesh = copies[wadStatic.Mesh] });
                    break;
            }
        }

        MeshState[] before = [.. meshes.Select(mesh => MeshState.Take(copies[mesh], ChangedParts))];

        _meshWork.ForEach(work => work.Run(trial));

        return before.Any(static state => !state.Matches(state.Mesh));
    }

    private void Create(int index, CreateObject change)
    {
        IWadObjectId id = WadSlots.GetId(change.Slot);

        if (_next.Contains(id))
            throw Refuse(index, "Occupied", id);

        _done.Add((typeof(CreateObject), id));
        WadObjectEdits.Replace(_next, WadObjectEdits.CreateEmpty(id));
    }

    private void Copy(int index, CopyObjects change)
    {
        WadArea area = WadPlaces.GetArea(change.From);
        CopyRequest[] requests = [.. change.Copies.Select(static copy => new CopyRequest(WadSlots.GetId(copy.From), copy.To is { } to ? WadSlots.GetId(to) : null))];
        CopyPlan plan;

        try
        {
            plan = _content.PlanCopy(area, requests, change.Replace, change.UseShippedLara, _next);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            throw new WadEditRefusedException(index, exception.Message);
        }

        // A copy replaces only what the edit leaves alone.
        if (plan.Replaced.FirstOrDefault(id => IsPlaced(id)) is { } placed)
            throw Refuse(index, "NamedTwice", placed);

        _content.CopyObjects(area, plan, change.UseShippedLara, _next);

        foreach (CopyPlanItem item in plan.Items)
        {
            _done.Add((typeof(CopyObjects), item.To));
            _copied.Add(WadSlots.GetSlot(item.To));
        }
    }

    private void Set(int index, SetOwnData change, ExtensionManifest extension)
    {
        if (_ownDataIsSet)
            throw Refuse(index, "OwnDataTwice");

        _ownDataIsSet = true;
        _next.ExtensionParts = OwnData.Set(_wad.ExtensionParts, extension, change.Data);
    }

    // Whether a change has put something into the slot, or has changed what is there.
    private bool IsPlaced(IWadObjectId id)
        => _targets.ContainsValue(id) || _done.Any(done => done.Id.Equals(id));

    private void Require(int index, IWadObjectId id)
    {
        if (!_wad.Contains(id))
            throw Refuse(index, "NoObject", id);
    }

    // Gives the slot after the edit of an object to which a change of this kind does something.
    private IWadObjectId RequireOnce<T>(int index, IWadObjectId id)
        where T : WadChange
        => Follow(id) is { } target && _done.Add((typeof(T), target)) ? target : throw Refuse(index, "NamedTwice", id);

    private WadEditRefusedException Refuse(int index, string reason, IWadObjectId? id = null)
        => Refuse(index, reason, id?.ToString(_wad.GameVersion) ?? string.Empty);

    private WadEditRefusedException Refuse(int index, string reason, string value)
        => new(index, _text.Format("~WadToolCommands.ExtensionEdit" + reason, value));

    /// <summary>What a change does to meshes in place.</summary>
    /// <param name="Ids">The objects of the meshes, after the edit.</param>
    /// <param name="Parts">What it can change of a mesh.</param>
    /// <param name="Run">Does it to the objects of a wad.</param>
    private sealed record MeshWork(IReadOnlyList<IWadObjectId> Ids, WadMeshParts Parts, Action<Wad2> Run);
}
