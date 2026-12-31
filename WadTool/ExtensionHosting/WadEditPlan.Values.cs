#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.Extensions;
using TombLib.Extensions.GameData;
using TombLib.LuaProperties;
using TombLib.Wad;
using WadTool.Extensions;
using WadTool.Operations;

namespace WadTool.ExtensionHosting;

// The changes that give an object other values, or that make a new one of them.
internal sealed partial class WadEditPlan
{
    private void Change(int index, SetStatic change, WadLighting? lighting)
    {
        WadStaticId target = PrepareTarget<SetStatic, WadStaticId>(index, change.Slot, change.Mesh is null ? "NoMesh" : null);
        WadStatic? old = _next.Statics.GetValueOrDefault(target);
        WadStatic edited = old is not null ? WadObjectEdits.CopyStatic(old) : new WadStatic(target);

        // The static editor offers this for TombEngine alone.
        if (change.Shatters == true && !edited.Shatter && !_rules.HasShatterOnStatics)
            throw Refuse(index, "NotInEngine", nameof(change.Shatters));

        Fit(index, () => StaticChanges.Apply(edited, old, change, lighting, change.Mesh is null ? null : GetMesh(index, change.Mesh)));
        Place(edited);
    }

    private void Change(int index, SetSprites change)
    {
        WadSpriteSequenceId target = PrepareTarget<SetSprites, WadSpriteSequenceId>(index, change.Slot);
        var edited = new WadSpriteSequence(target);

        Fit(index, () => edited.Sprites.AddRange(SpriteChanges.Create(change.Sprites, _next.SpriteSequences.GetValueOrDefault(target)?.Sprites ?? [])));
        Place(edited);
    }

    private void Change(int index, SetMoveable change)
    {
        WadMoveableId target = PrepareTarget<SetMoveable, WadMoveableId>(index, change.Slot, change.Bones is null ? "NoBones" : null);
        WadMoveable edited = _next.Moveables.GetValueOrDefault(target) is { } old ? WadObjectEdits.CopyMoveable(old) : new WadMoveable(target);

        if (change.Skin is not null && !_rules.HasSkinnedMeshes)
            throw Refuse(index, "NotInEngine", nameof(change.Skin));

        if (change.Bones is { } bones)
            Fit(index, () => SetBones(index, edited, bones));

        if (change.RemoveSkin)
            edited.Skin = null;

        if (change.Skin is { } skin)
            SetSkin(index, edited, GetMesh(index, skin));

        Place(edited);
    }

    private void SetSkin(int index, WadMoveable edited, WadMesh skin)
    {
        int[] missing =
        [
            .. skin.VertexWeights
                .SelectMany(static weight => weight.Index.Where((_, place) => weight.Weight[place] > 0.0f))
                .Where(bone => bone < 0 || bone >= edited.Bones.Count)
                .Take(1)
        ];

        // A skin that the moveable has already can go back to it, whatever its weights are.
        if (missing.Length > 0 && edited.Skin?.HasSameContent(skin) != true)
            Fit(index, () => throw new UnfitValueException(nameof(BoneWeight.Bone), missing[0]));

        edited.Skin = skin;
    }

    private void SetBones(int index, WadMoveable edited, IReadOnlyList<SkeletonBone> bones)
    {
        SkeletonChanges.Check(bones, edited.Bones.Count);

        string? oldProblem = WadSkeletonCheck.FindProblem(edited.Bones.ConvertAll(static bone => bone.OpCode));

        SkeletonChanges.Apply(edited, bones);

        if (WadSkeletonCheck.FindProblem(edited.Bones.ConvertAll(static bone => bone.OpCode)) is { } problem && problem != oldProblem)
            _warnings.Add(_text.Format("~WadToolCommands.ExtensionEditUnbalanced", edited.Id.ToString(_wad.GameVersion), problem));

        List<WadMesh> oldMeshes = edited.Meshes;

        for (int i = 0; i < bones.Count; i++)
        {
            if (bones[i].Mesh is not { } mesh)
                continue;

            edited.Bones[i].Mesh = GetMesh(index, mesh);

            // A new bone has no mesh to compare with.
            if (bones[i].Origin is null)
                oldMeshes[i] = edited.Bones[i].Mesh;
            else
                _oldMeshes[edited.Id] = oldMeshes;
        }
    }

    private void Change(int index, SetAnimations change)
    {
        // The slot is empty before an edit that makes the moveable.
        WadMoveableId target = WadSlots.GetId(change.Slot) is WadMoveableId id && _done.Contains((typeof(SetMoveable), id)) && !_wad.Moveables.ContainsKey(id)
            ? _done.Add((typeof(SetAnimations), id)) ? id : throw Refuse(index, "NamedTwice", id)
            : PrepareTarget<SetAnimations, WadMoveableId>(index, change.Slot, "NoObject");

        WadMoveable edited = WadObjectEdits.CopyMoveable(_next.Moveables[target]);
        var writer = new AnimationWriter(edited.Bones.Count, _wad.GameVersion, [.. edited.Animations]);

        CheckNumbers(index, change, edited.Animations.Count);

        Fit(index, () =>
        {
            foreach ((int number, MoveableAnimation animation) in change.Changed)
                edited.Animations[number] = writer.Create(animation, edited.Animations[number]);

            edited.Animations.AddRange(change.Added.Select(animation => writer.Create(animation, null)));
        });

        if (change.Deleted.Count > 0)
            WadAnimationEdits.Delete(edited.Animations, change.Deleted);

        Place(edited);
    }

    private void Change(int index, SetLuaProperties change)
    {
        IWadObjectId id = WadSlots.GetId(change.Slot);

        // The edit can make the object too.
        if (_wad.Contains(id) || !(_done.Contains((typeof(SetMoveable), id)) || _done.Contains((typeof(SetStatic), id))))
        {
            Require(index, id);
            id = RequireOnce<SetLuaProperties>(index, id);
        }
        else if (!_done.Add((typeof(SetLuaProperties), id)))
            throw Refuse(index, "NamedTwice", id);

        IWadObject edited = _next.TryGet(id) switch
        {
            WadMoveable moveable => WadObjectEdits.CopyMoveable(moveable),
            WadStatic wadStatic => WadObjectEdits.CopyStatic(wadStatic),
            _ => throw Refuse(index, "OtherKind", id)
        };

        IReadOnlyList<LuaPropertyDefinition> definitions = WadLuaProperties.GetDefinitions(edited, _wad.GameVersion);
        LuaPropertyContainer values = WadLuaProperties.GetValues(edited)!;
        bool isChange = false;

        foreach ((string name, string? value) in change.Values)
        {
            LuaPropertyDefinition definition = definitions.FirstOrDefault(known => known.InternalName == name) ?? throw Refuse(index, "NoLuaProperty", name);
            string defaultValue = definition.GetEffectiveDefault(null);
            string written = value is null
                ? defaultValue
                : LuaValueCheck.Normalize(definition, value) ?? throw new WadEditRefusedException(index, _text.Format("~WadToolCommands.ExtensionEditUnfitValue", name, value));
            string? before = values.GetValue(name);

            values.SetUnlessDefault(name, written, defaultValue);
            isChange |= values.GetValue(name) != before;
        }

        if (isChange)
            WadObjectEdits.Replace(_next, edited);
    }

    private void Resize(int index, ResizeObject change)
    {
        IWadObjectId id = WadSlots.GetId(change.Slot);

        Require(index, id);

        IWadObject old = _next.TryGet(RequireOnce<ResizeObject>(index, id))!;

        try
        {
            if (WadModelResize.Resize(_next, old, change.Factors, change.ResizesMovement, change.FromOriginal) is not { } resized)
                return;

            _warnings.AddRange(WadModelResize.Describe(_next, old, change.Factors, change.FromOriginal));
            WadObjectEdits.Replace(_next, resized);
        }
        catch (ArgumentException exception)
        {
            throw new WadEditRefusedException(index, exception.Message);
        }
    }

    private void Change(int index, SetAnimatedTextures change)
    {
        if (_animatedTexturesAreSet)
            throw Refuse(index, "AnimatedTexturesTwice");

        _animatedTexturesAreSet = true;

        try
        {
            // The objects have their new textures by now, which the frames can show.
            Fit(index, () => _next.AnimatedTextureSets = new AnimatedTextureWriter(_next).Create(change.Textures));
        }
        catch (ArgumentException exception)
        {
            throw new WadEditRefusedException(index, exception.Message);
        }
    }

    private void CheckNumbers(int index, SetAnimations change, int count)
    {
        var numbers = new HashSet<int>();

        foreach (int number in change.Changed.Keys.Concat(change.Deleted))
        {
            if (number < 0 || number >= count)
                throw Refuse(index, "NoAnimation", number.ToString());

            if (!numbers.Add(number))
                throw Refuse(index, "AnimationTwice", number.ToString());
        }
    }

    // Gives the slot after the edit of an object that gets values or that is new, which it can be only when it has all that it needs.
    private TId PrepareTarget<TChange, TId>(int index, WadSlot slot, string? missing = null)
        where TChange : WadChange
        where TId : struct, IWadObjectId
    {
        if (WadSlots.GetId(slot) is not TId id)
            throw Refuse(index, "OtherKind", WadSlots.GetId(slot));

        if (_wad.Contains(id))
            return (TId)RequireOnce<TChange>(index, id);

        if (missing is not null)
            throw Refuse(index, missing, id);

        if (_next.Contains(id))
            throw Refuse(index, "Occupied", id);

        _done.Add((typeof(TChange), id));

        return id;
    }

    // An object never shares a mesh with another one that the edit gives it to.
    private WadMesh GetMesh(int index, IWadMesh mesh)
    {
        if (mesh is not ReadMesh read)
            throw Refuse(index, "ForeignMesh");

        return read.PageSize == WadModels.GetPageSize(_wad) ? read.Mesh.Clone() : throw Refuse(index, "OtherEngine");
    }

    // Values that an object has already are no change.
    private void Place(IWadObject edited)
    {
        if (_next.TryGet(edited.Id) is not { } old || !WadObjectContent.IsSame(old, edited))
            WadObjectEdits.Replace(_next, edited);
    }

    private void Fit(int index, Action work)
    {
        try
        {
            work();
        }
        catch (UnfitValueException exception)
        {
            throw new WadEditRefusedException(index, _text.Format("~WadToolCommands.ExtensionEditUnfitValue", exception.Name, exception.Value ?? string.Empty));
        }
    }
}
