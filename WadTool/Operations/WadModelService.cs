#nullable enable

using System;
using System.Numerics;
using TombLib.Wad;

namespace WadTool.Operations;

/// <summary>The operations on whole models that change the destination wad.</summary>
/// <remarks>The rules of <see cref="WadContentService"/> hold here too.</remarks>
/// <param name="content">Finds the objects of the open wads and records the changes.</param>
public sealed class WadModelService(WadContentService content)
{
    /// <summary>Resizes a moveable or a static of the destination wad as one step of the history.</summary>
    /// <param name="id">The object.</param>
    /// <param name="factors">The factors along X, Y and Z of the original size of the object.</param>
    /// <param name="movement">Whether the speeds, the jumps and the moves of the animations get the factors too.</param>
    /// <exception cref="InvalidOperationException">No destination wad is open.</exception>
    /// <exception cref="ArgumentException">The object is missing or a sprite sequence, or a factor is not valid for it.</exception>
    internal void Resize(IWadObjectId id, Vector3 factors, bool movement)
    {
        var wad = content.RequireWad(WadArea.Destination);
        var wadObject = content.RequireObject(WadArea.Destination, id);

        if (WadModelResize.Resize(wad, wadObject, factors, movement, ofOriginal: true) is { } replacement)
            content.Commit("StepResizeModel", wad, replacement);
    }
}
