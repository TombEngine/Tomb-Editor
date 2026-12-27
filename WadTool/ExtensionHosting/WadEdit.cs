#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.Wad;
using WadTool.Extensions;
using WadTool.Operations;

namespace WadTool.ExtensionHosting;

/// <summary>
/// One change of an extension. It changes the wad and tells nobody: what runs the change does that when it is complete.
/// </summary>
/// <param name="content">Finds the wads and copies objects.</param>
/// <param name="selected">The object that is selected in the destination tree, or <see langword="null"/>.</param>
internal sealed class WadEdit(WadContentService content, IWadObjectId? selected) : IWadEdit
{
    private readonly Wad2 _wad = content.RequireWad(WadArea.Destination);
    private bool _isEnded;

    /// <summary>Gets the object to select after the change: the one that was selected before, also when it was moved, or <see langword="null"/> when it is gone.</summary>
    public IWadObjectId? Selected { get; private set; } = selected;

    /// <summary>Ends the change, so an extension that kept it cannot change the wad beside the undo list.</summary>
    public void End()
        => _isEnded = true;

    /// <inheritdoc />
    public void Delete(WadSlot slot)
    {
        IWadObjectId id = Require(slot);

        WadObjectOperations.RemoveObjects(_wad, [id]);

        if (id.Equals(Selected))
            Selected = null;
    }

    /// <inheritdoc />
    public void Move(WadSlot from, WadSlot to)
    {
        IWadObjectId id = Require(from);
        IWadObjectId target = WadSlots.GetId(to);

        WadObjectOperations.AssignId(_wad, id, target);

        if (id.Equals(Selected))
            Selected = target;
    }

    /// <inheritdoc />
    public IReadOnlyList<WadSlot> Copy(WadPlace from, IReadOnlyList<WadCopy> copies, WadCopyOptions? options = null)
    {
        CheckNotEnded();

        WadArea area = from is WadPlace.Source ? WadArea.Source : WadArea.Destination;
        WadCopyOptions rules = options ?? new WadCopyOptions();
        CopyRequest[] requests = [.. copies.Select(static copy => new CopyRequest(WadSlots.GetId(copy.From), copy.To is { } to ? WadSlots.GetId(to) : null))];
        CopyPlan plan = content.PlanCopy(area, requests, rules.Replace, rules.UseShippedLara);

        content.CopyObjects(area, plan, rules.UseShippedLara);

        return [.. plan.Items.Select(static item => WadSlots.GetSlot(item.To))];
    }

    /// <inheritdoc />
    public void SetLighting(WadSlot slot, WadLighting lighting)
        => WadObjectOperations.ConvertLighting(_wad, [Require(slot)], lighting is WadLighting.Static ? WadMeshLightingType.VertexColors : WadMeshLightingType.Normals);

    private IWadObjectId Require(WadSlot slot)
    {
        CheckNotEnded();

        return content.RequireObject(WadArea.Destination, WadSlots.GetId(slot)).Id;
    }

    private void CheckNotEnded()
    {
        if (_isEnded)
            throw new InvalidOperationException("The change has ended. Start another one with " + nameof(IWadEdits) + "." + nameof(IWadEdits.Run) + ".");
    }
}
