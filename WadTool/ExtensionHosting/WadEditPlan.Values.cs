#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.Extensions;
using TombLib.Extensions.GameData;
using TombLib.Wad;
using WadTool.Extensions;
using WadTool.Operations;

namespace WadTool.ExtensionHosting;

// The changes that give an object other values, or that make a new one of them.
internal sealed partial class WadEditPlan
{
    private void Change(int index, SetStatic change)
    {
        WadStaticId target = PrepareTarget<SetStatic, WadStaticId>(index, change.Slot, change.Mesh is null ? "NoMesh" : null);
        WadStatic? old = _next.Statics.GetValueOrDefault(target);
        WadStatic edited = old is not null ? WadObjectEdits.CopyStatic(old) : new WadStatic(target);

        // The static editor offers this for TombEngine alone.
        if (change.Shatters == true && !edited.Shatter && !_rules.HasShatterOnStatics)
            throw Refuse(index, "NotInEngine", nameof(change.Shatters));

        Fit(index, () => StaticChanges.Apply(edited, old, change, change.Mesh is null ? null : GetMesh(index, change.Mesh)));
        Place(edited);
    }

    private void Change(int index, SetSprites change)
    {
        WadSpriteSequenceId target = PrepareTarget<SetSprites, WadSpriteSequenceId>(index, change.Slot);
        var edited = new WadSpriteSequence(target);

        Fit(index, () => edited.Sprites.AddRange(SpriteChanges.Create(change.Sprites, _next.SpriteSequences.GetValueOrDefault(target)?.Sprites ?? [])));
        Place(edited);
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
