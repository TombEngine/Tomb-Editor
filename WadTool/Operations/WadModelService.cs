#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;
using TombLib.Wad;
using TombLib.Wad.ModelEditing;
using WadTool.Sessions;

namespace WadTool.Operations;

/// <summary>The operations on whole models that the commands of the agents run without a dialog.</summary>
/// <remarks>The rules of <see cref="WadContentService"/> hold here too.</remarks>
/// <param name="content">Finds the objects of the open wads.</param>
/// <param name="configuration">The configuration, which gives the export preset that was used last.</param>
public sealed class WadModelService(WadContentService content, Configuration configuration)
{
    /// <summary>Writes a moveable with its animations to a 3D file.</summary>
    /// <param name="area">The wad of the moveable.</param>
    /// <param name="id">The moveable.</param>
    /// <param name="path">The file.</param>
    /// <param name="indices">The indices of the animations, or <see langword="null"/> for all.</param>
    /// <param name="fingerprint">The fingerprint of the animation list, or <see langword="null"/> to skip the check.</param>
    /// <param name="preset">The export preset, or <see langword="null"/> for the default.</param>
    /// <param name="overwrite">Whether an existing file may be replaced.</param>
    /// <returns>What was written.</returns>
    /// <exception cref="InvalidOperationException">The wad is not open, the list changed, or the file could not be written.</exception>
    /// <exception cref="ArgumentException">The moveable, an index, the file or the preset is not valid.</exception>
    internal ModelExportOutcome Export(WadArea area, IWadObjectId id, string? path, IReadOnlyList<int>? indices, string? fingerprint, string? preset, bool overwrite)
    {
        var moveable = content.RequireMoveable(area, id);

        WadAnimationEdits.RequireFingerprint(moveable, fingerprint);

        List<WadAnimation> animations = [];

        if (indices is null)
        {
            animations.AddRange(moveable.Animations);
        }
        else
        {
            foreach (int index in indices)
            {
                WadAnimationEdits.RequireIndex(moveable, index);
                animations.Add(moveable.Animations[index]);
            }
        }

        string fullPath = WadModelFiles.RequireExportable(path, overwrite);
        var settings = WadMeshFiles.GetExportSettings(preset, configuration.GeometryIO_LastUsedGeometryExportPresetName);

        return WadModelFiles.Prepare(content.RequireWad(area), moveable, animations, fullPath, settings)();
    }

    /// <summary>Resizes a moveable or a static of the destination wad as one step of the history.</summary>
    /// <param name="id">The object.</param>
    /// <param name="factors">The factors along X, Y and Z.</param>
    /// <param name="movement">Whether the speeds, the jumps and the moves of the animations get the factors too.</param>
    /// <param name="ofOriginal">Whether the factors count from the original size of the object instead of its present one.</param>
    /// <returns>Whether something changed, the size of the object in world units after it, what the user should know, and the scale that the object remembers.</returns>
    /// <exception cref="InvalidOperationException">No destination wad is open.</exception>
    /// <exception cref="ArgumentException">The object is missing or a sprite sequence, or a factor is not valid for it.</exception>
    internal (bool Changed, Vector3 Size, IReadOnlyList<string> Notes, WadScaleNote? Scale) Resize(IWadObjectId id, Vector3 factors, bool movement, bool ofOriginal = false)
    {
        var wad = content.RequireWad(WadArea.Destination);
        var wadObject = content.RequireObject(WadArea.Destination, id);
        var replacement = WadModelResize.Resize(wad, wadObject, factors, movement, ofOriginal);

        if (replacement is null)
            return (false, WadModelResize.GetSize(wad, wadObject, Vector3.One), [], ScaleFingerprint.GetNote(wadObject));

        var notes = WadModelResize.Describe(wad, wadObject, factors, ofOriginal);

        content.Commit("StepResizeModel", wad, replacement);

        return (true, WadModelResize.GetSize(wad, replacement, Vector3.One), notes, ScaleFingerprint.GetNote(replacement));
    }
}
