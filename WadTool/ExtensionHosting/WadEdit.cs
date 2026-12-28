#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.Extensions;
using TombLib.Extensions.GameData;
using TombLib.Extensions.Hosting;
using TombLib.Wad;
using WadTool.Extensions;
using WadTool.Operations;

namespace WadTool.ExtensionHosting;

/// <summary>
/// One change of an extension. It changes the wad and tells nobody: what runs the change does that when it is complete.
/// </summary>
/// <param name="content">Finds the wads and copies objects.</param>
/// <param name="extension">The extension.</param>
/// <param name="selected">The object that is selected in the destination tree, or <see langword="null"/>.</param>
internal sealed class WadEdit(WadContentService content, ExtensionManifest extension, IWadObjectId? selected) : IWadEdit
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

        WadArea area = WadPlaces.GetArea(from);
        WadCopyOptions rules = options ?? new WadCopyOptions();
        CopyRequest[] requests = [.. copies.Select(static copy => new CopyRequest(WadSlots.GetId(copy.From), copy.To is { } to ? WadSlots.GetId(to) : null))];
        CopyPlan plan = content.PlanCopy(area, requests, rules.Replace, rules.UseShippedLara);

        content.CopyObjects(area, plan, rules.UseShippedLara);

        return [.. plan.Items.Select(static item => WadSlots.GetSlot(item.To))];
    }

    /// <inheritdoc />
    public void SetLighting(WadSlot slot, WadLighting lighting)
        => WadObjectOperations.ConvertLighting(_wad, [Require(slot)], lighting is WadLighting.Static ? WadMeshLightingType.VertexColors : WadMeshLightingType.Normals);

    /// <inheritdoc />
    public void SetMesh(WadSlot slot, IWadMesh mesh)
    {
        CheckNotEnded();

        if (WadSlots.GetId(slot) is not WadStaticId id)
            throw new ArgumentException("Only a static can get a mesh from a file.", nameof(slot));

        if (mesh is not ReadMesh read)
            throw new ArgumentException("The mesh does not come from " + nameof(IWadModels) + "." + nameof(IWadModels.ReadAsync) + ".", nameof(mesh));

        if (read.PageSize != WadModels.GetPageSize(_wad))
            throw new InvalidOperationException("The mesh was read for a wad of another engine. Read it again.");

        WadStatic replacement = _wad.Statics.TryGetValue(id, out WadStatic? old) ? WadObjectEdits.CopyStatic(old) : new WadStatic(id);

        replacement.Mesh = read.Mesh.Clone();
        replacement.VisibilityBox = replacement.CollisionBox = replacement.Mesh.CalculateBoundingBox(Matrix4x4.Identity);

        // Another mesh has its own original size.
        replacement.ScaleNote = null;

        WadObjectEdits.Replace(_wad, replacement);
    }

    /// <inheritdoc />
    public void SetOwnData(ExtensionData? data)
    {
        CheckNotEnded();

        _wad.ExtensionParts = OwnData.Set(_wad.ExtensionParts, extension, data);
    }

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
