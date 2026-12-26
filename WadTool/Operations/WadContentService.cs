#nullable enable

using Nickelony.Toolkit.Commands;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.AnimationFiles;
using TombLib.Workbench.AgentBridge;
using WadTool.Documents;
using WadTool.History;
using WadTool.Sessions;

namespace WadTool.Operations;

/// <summary>
/// Changes the objects, the meshes, the textures and the animations of the destination wad without a dialog, and reads and exports what the reads need: the operations of the commands with ids.
/// </summary>
/// <remarks>
/// <para>
/// Every change is one recorded step of <see cref="WadHistory"/> and tells the document state of the destination about it. A change checks its arguments before the step begins and throws
/// <see cref="ArgumentException"/> for a bad argument (<see cref="AgentFilePaths"/> throws <see cref="CommandInvalidArgumentsException"/> for a bad path) and
/// <see cref="InvalidOperationException"/> for a state that does not allow it; nothing has changed then. A change that would change
/// nothing records no step and returns <see langword="false"/> or its unchanged result.
/// </para>
/// <para>
/// An object is never changed in place, apart from the polygons of the texture replacement, which the history captures as the conversions do: the change puts a new instance into the slot
/// (see <see cref="WadObjectEdits"/>), so the step can put the old one back.
/// </para>
/// </remarks>
public sealed class WadContentService
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private readonly IWadWorkspace _workspace;
    private readonly Configuration _configuration;
    private readonly TombEngineReferenceWad _referenceWad;

    /// <summary>Initializes a new instance of the <see cref="WadContentService"/> class.</summary>
    /// <param name="workspace">
    /// The open wads that the operations read and change; the undo history of the session of the destination records every change, and its document state is told of it.
    /// </param>
    /// <param name="configuration">The configuration, which gives the presets that were used last and the rules of a copy and of the state changes.</param>
    /// <param name="referenceWad">The reference wad that a copy into a wad of the newer engine converts with.</param>
    public WadContentService(IWadWorkspace workspace, Configuration configuration, TombEngineReferenceWad referenceWad)
    {
        _workspace = workspace;
        _configuration = configuration;
        _referenceWad = referenceWad;
    }

    /// <summary>Gets an open wad.</summary>
    /// <param name="area">The wad.</param>
    /// <returns>The wad.</returns>
    /// <exception cref="InvalidOperationException">The wad is not open.</exception>
    public Wad2 RequireWad(WadArea area)
        => _workspace.Get(area)?.Wad ?? throw new InvalidOperationException(area == WadArea.Source ? "No source wad is open." : "No destination wad is open.");

    /// <summary>Gets an object of an open wad.</summary>
    /// <param name="area">The wad.</param>
    /// <param name="id">The object.</param>
    /// <returns>The object.</returns>
    /// <exception cref="InvalidOperationException">The wad is not open.</exception>
    /// <exception cref="ArgumentException">The wad has no object with the id.</exception>
    public IWadObject RequireObject(WadArea area, IWadObjectId id)
    {
        var wad = RequireWad(area);

        return wad.TryGet(id) ?? throw new ArgumentException("The " + (area == WadArea.Source ? "source" : "destination") + " wad has no object in the slot " + id.ToString(wad.GameVersion) + ".");
    }

    /// <summary>Gets a moveable of an open wad.</summary>
    /// <param name="area">The wad.</param>
    /// <param name="id">The moveable.</param>
    /// <returns>The moveable.</returns>
    /// <exception cref="InvalidOperationException">The wad is not open.</exception>
    /// <exception cref="ArgumentException">The id is not of a moveable, or the wad has no moveable with it.</exception>
    public WadMoveable RequireMoveable(WadArea area, IWadObjectId id)
    {
        if (id is not WadMoveableId)
            throw new ArgumentException("Only a moveable has animations; the object is a " + (id is WadStaticId ? "static" : "sprite sequence") + ".");

        return (WadMoveable)RequireObject(area, id);
    }

    /// <summary>Gets a sprite sequence of an open wad.</summary>
    /// <param name="area">The wad.</param>
    /// <param name="id">The sequence.</param>
    /// <returns>The sequence.</returns>
    /// <exception cref="InvalidOperationException">The wad is not open.</exception>
    /// <exception cref="ArgumentException">The id is not of a sprite sequence, or the wad has no sequence with it.</exception>
    public WadSpriteSequence RequireSpriteSequence(WadArea area, IWadObjectId id)
    {
        if (id is not WadSpriteSequenceId)
            throw new ArgumentException("Only a sprite sequence has sprites; the object is a " + (id is WadStaticId ? "static" : "moveable") + ".");

        return (WadSpriteSequence)RequireObject(area, id);
    }

    /// <summary>Creates an object in a free slot of the destination wad.</summary>
    /// <param name="id">The slot.</param>
    /// <exception cref="InvalidOperationException">No destination wad is open.</exception>
    /// <exception cref="ArgumentException">The slot is occupied.</exception>
    public void CreateObject(IWadObjectId id)
    {
        var wad = RequireWad(WadArea.Destination);

        if (wad.Contains(id))
            throw new ArgumentException("The slot " + id.ToString(wad.GameVersion) + " is already occupied.");

        var wadObject = WadObjectEdits.CreateEmpty(id);

        Record("StepCreateObject", () => WadObjectEdits.Replace(wad, wadObject));
    }

    /// <summary>Copies objects into the destination wad.</summary>
    /// <param name="from">The wad to copy from: the source, or the destination itself.</param>
    /// <param name="requests">The objects and their slots.</param>
    /// <param name="replace">Whether a copy may replace an object of the destination.</param>
    /// <param name="useReferenceLara">Whether Lara of an older game is replaced by the Lara of the reference wad.</param>
    /// <param name="texturesConsolidated">Whether the textures of the copies were packed, which the options ask for.</param>
    /// <returns>The plan that was carried out.</returns>
    /// <exception cref="InvalidOperationException">A wad is not open, or the reference Lara is missing.</exception>
    /// <exception cref="ArgumentException">The plan is not possible (see <see cref="WadObjectCopy.Plan"/>).</exception>
    internal CopyPlan Copy(WadArea from, IReadOnlyList<CopyRequest> requests, bool replace, bool useReferenceLara, out bool texturesConsolidated)
    {
        var plan = PlanCopy(from, requests, replace, useReferenceLara);

        texturesConsolidated = RunCopy(from, plan, useReferenceLara);

        return plan;
    }

    /// <summary>Checks a copy into the destination wad and chooses its slots; nothing changes. The copy of the window plans first and asks about the character object after.</summary>
    /// <param name="from">The wad to copy from: the source, or the destination itself.</param>
    /// <param name="requests">The objects and their slots.</param>
    /// <param name="replace">Whether a copy may replace an object of the destination.</param>
    /// <param name="useReferenceLara">Whether Lara of an older game is to be replaced by the Lara of the reference wad, which the reference wad must then have.</param>
    /// <returns>The plan, with the reference wad of a conversion to the newer engine.</returns>
    /// <exception cref="InvalidOperationException">A wad is not open, or the reference Lara is missing.</exception>
    /// <exception cref="ArgumentException">The plan is not possible (see <see cref="WadObjectCopy.Plan"/>).</exception>
    internal CopyPlan PlanCopy(WadArea from, IReadOnlyList<CopyRequest> requests, bool replace, bool useReferenceLara)
        => WadObjectCopy.Plan(RequireWad(from), RequireWad(WadArea.Destination), requests, replace, useReferenceLara, _referenceWad.Path);

    /// <summary>
    /// Carries out a plan of <see cref="PlanCopy"/> as one recorded step, and packs the textures of the copies when the options ask for it. The trees and the previews are told of the change
    /// also when the copy fails halfway: the objects that were copied before the failure are in the wad, and the step holds them.
    /// </summary>
    /// <param name="from">The wad that the plan reads.</param>
    /// <param name="plan">The plan.</param>
    /// <param name="useReferenceLara">Whether Lara of an older game is replaced by the Lara of the reference wad.</param>
    /// <returns>Whether the textures of the copies were packed.</returns>
    /// <exception cref="InvalidOperationException">A wad is not open.</exception>
    internal bool RunCopy(WadArea from, CopyPlan plan, bool useReferenceLara)
    {
        var source = RequireWad(from);
        var destination = RequireWad(WadArea.Destination);
        bool consolidate = _configuration.Tool_AutoConsolidateTexturesOnCopy;

        if (plan.Items.Count == 0)
            return false;

        return DestinationHistory.RunRecorded("StepCopyObjects", () =>
        {
            bool completed = false;

            try
            {
                WadObjectCopy.Copy(source, destination, plan, useReferenceLara);

                // The copies are new instances, so packing their textures in place is part of the step.
                bool packed = consolidate && WadMesh.ConsolidateTextures(
                    WadObjectOperations.GatherObjectMeshes(destination, plan.Items.Select(static item => item.To), out _),
                    0,
                    WadObjectOperations.ConsolidateTexturePageSize);

                completed = true;

                return packed;
            }
            finally
            {
                try
                {
                    DestinationDocument.NotifyChanged();
                }
                catch (Exception exception) when (!completed)
                {
                    // The copy failed first, and that is the exception that the caller must see.
                    s_logger.Warn(exception, "The trees could not be told of a copy that failed halfway.");
                }
            }
        });
    }

    /// <summary>Sets or removes Lua property values of a moveable or a static of the destination wad.</summary>
    /// <param name="id">The object.</param>
    /// <param name="values">The values by internal name; a <see langword="null"/> value removes the value.</param>
    /// <param name="clearOthers">Whether the values that are not named are removed.</param>
    /// <returns><see langword="true"/> when something changed.</returns>
    /// <exception cref="InvalidOperationException">No destination wad is open.</exception>
    /// <exception cref="ArgumentException">The object is missing, or a name or a value is not valid for it.</exception>
    public bool SetLuaProperties(IWadObjectId id, IReadOnlyList<KeyValuePair<string, string?>> values, bool clearOthers)
    {
        var wad = RequireWad(WadArea.Destination);
        var replacement = WadObjectEdits.WithLuaProperties(wad, RequireObject(WadArea.Destination, id), values, clearOthers);

        return replacement is not null && Commit("StepSetLuaProperties", wad, replacement);
    }

    /// <summary>Changes the properties of a static of the destination wad.</summary>
    /// <param name="id">The static.</param>
    /// <param name="changes">The changes.</param>
    /// <returns><see langword="true"/> when something changed.</returns>
    /// <exception cref="InvalidOperationException">No destination wad is open.</exception>
    /// <exception cref="ArgumentException">The object is missing or not a static, or a value is not valid.</exception>
    public bool SetStaticProperties(IWadObjectId id, StaticChanges changes)
    {
        var wad = RequireWad(WadArea.Destination);

        if (RequireObject(WadArea.Destination, id) is not WadStatic wadStatic)
            throw new ArgumentException("The object " + id.ToString(wad.GameVersion) + " is not a static.");

        var replacement = WadObjectEdits.WithProperties(wadStatic, changes);

        return replacement is not null && Commit("StepSetStaticProperties", wad, replacement);
    }

    /// <summary>Names the axes on which an import changes the sign.</summary>
    /// <param name="preset">The import preset, or <see langword="null"/> for the default.</param>
    /// <returns>The axes of the wad: x, y and z, or fewer.</returns>
    /// <exception cref="ArgumentException">No preset has the name.</exception>
    public IReadOnlyList<string> GetMirroredAxes(string? preset)
        => WadMeshFiles.GetMirroredAxes(WadMeshFiles.GetImportSettings(preset, _configuration.GeometryIO_LastUsedGeometryImportPresetName));

    /// <summary>Imports a 3D file as a new static of the destination wad, with its boxes at the bounds of the mesh.</summary>
    /// <param name="path">The 3D file.</param>
    /// <param name="slot">The slot, or <see langword="null"/> for the first free one.</param>
    /// <param name="preset">The import preset, or <see langword="null"/> for the default.</param>
    /// <param name="scale">World units per unit of the file, or <see langword="null"/> for the scale of the preset.</param>
    /// <returns>The id of the new static.</returns>
    /// <exception cref="InvalidOperationException">No destination wad is open, or the file has no mesh.</exception>
    /// <exception cref="ArgumentException">The file, the slot, the preset or the scale is not valid.</exception>
    public WadStaticId ImportStatic(string? path, uint? slot, string? preset, float? scale = null)
    {
        var wad = RequireWad(WadArea.Destination);
        string fullPath = WadMeshFiles.RequireImportable(path);
        var settings = WadMeshFiles.GetImportSettings(preset, _configuration.GeometryIO_LastUsedGeometryImportPresetName, scale);
        var id = slot is { } typeId ? new WadStaticId(typeId) : wad.GetFirstFreeStaticMesh();

        if (wad.Contains(id))
            throw new ArgumentException("The slot " + id.ToString(wad.GameVersion) + " is already occupied; give a free slot, or replace the mesh of that static with mesh.import.");

        var mesh = WadMeshFiles.Import(wad, fullPath, settings);
        var box = WadObjectEdits.BoxAround(mesh);
        var wadStatic = new WadStatic(id) { Mesh = mesh, VisibilityBox = box, CollisionBox = box };

        Record("StepImportStatic", () => WadObjectEdits.Replace(wad, wadStatic));

        return id;
    }

    /// <summary>Replaces the mesh of a static, or of a bone of a moveable, of the destination wad with the meshes of a 3D file merged into one.</summary>
    /// <param name="id">The object.</param>
    /// <param name="bone">The bone of a moveable, or <see langword="null"/> for a static.</param>
    /// <param name="path">The 3D file.</param>
    /// <param name="preset">The import preset, or <see langword="null"/> for the default.</param>
    /// <param name="fitBoxes">Whether the boxes of a static become the bounds of the new mesh.</param>
    /// <param name="scale">World units per unit of the file, or <see langword="null"/> for the scale of the preset.</param>
    /// <returns>That the boxes of the animations do not fit the new mesh (<see cref="AnimationBoxFit"/>), or <see langword="null"/>.</returns>
    /// <exception cref="InvalidOperationException">No destination wad is open, or the file has no mesh.</exception>
    /// <exception cref="ArgumentException">The object, the bone, the file, the preset or the scale is not valid.</exception>
    public string? ImportMesh(IWadObjectId id, int? bone, string? path, string? preset, bool fitBoxes, float? scale = null)
    {
        var wad = RequireWad(WadArea.Destination);
        var wadObject = RequireObject(WadArea.Destination, id);

        // The bone is checked before the file is read.
        _ = WadObjectEdits.GetMesh(wadObject, bone);

        string fullPath = WadMeshFiles.RequireImportable(path);
        var settings = WadMeshFiles.GetImportSettings(preset, _configuration.GeometryIO_LastUsedGeometryImportPresetName, scale);
        var mesh = WadMeshFiles.Import(wad, fullPath, settings);

        IWadObject changed = WadObjectEdits.WithMesh(wadObject, bone, mesh, fitBoxes);

        Commit("StepImportMesh", wad, changed);

        return wadObject is WadMoveable before && changed is WadMoveable after ? AnimationBoxFit.WarningOf(wad, before, after) : null;
    }

    /// <summary>Writes the mesh of a static, or of a bone of a moveable, to a 3D file.</summary>
    /// <param name="area">The wad of the object.</param>
    /// <param name="id">The object.</param>
    /// <param name="bone">The bone of a moveable, or <see langword="null"/> for a static.</param>
    /// <param name="path">The 3D file.</param>
    /// <param name="preset">The export preset, or <see langword="null"/> for the default.</param>
    /// <param name="overwrite">Whether an existing file may be replaced.</param>
    /// <returns>The file that was written.</returns>
    /// <exception cref="InvalidOperationException">The wad is not open, or the mesh could not be written.</exception>
    /// <exception cref="ArgumentException">The object, the bone, the file or the preset is not valid.</exception>
    public string ExportMesh(WadArea area, IWadObjectId id, int? bone, string? path, string? preset, bool overwrite)
    {
        var mesh = WadObjectEdits.GetMesh(RequireObject(area, id), bone);
        string fullPath = WadMeshFiles.RequireExportable(path, overwrite);
        var settings = WadMeshFiles.GetExportSettings(preset, _configuration.GeometryIO_LastUsedGeometryExportPresetName);

        WadMeshFiles.Export(mesh, fullPath, settings);

        return fullPath;
    }

    /// <summary>Gets a texture of an object by its index in the texture list, after checking the fingerprint of the list.</summary>
    /// <param name="wadObject">The object.</param>
    /// <param name="index">The index.</param>
    /// <param name="fingerprint">The fingerprint of the list, or <see langword="null"/> to skip the check.</param>
    /// <returns>The texture.</returns>
    /// <exception cref="InvalidOperationException">The list changed since the fingerprint was taken.</exception>
    /// <exception cref="ArgumentException">The index is out of range.</exception>
    public static WadTexture RequireTexture(IWadObject wadObject, int index, string? fingerprint)
    {
        var textures = WadObjectEdits.GetTextures(wadObject);

        if (fingerprint is not null && !string.Equals(fingerprint, WadObjectEdits.TextureFingerprint(textures), StringComparison.Ordinal))
            throw new InvalidOperationException("The textures of the object changed since they were listed: list them again with textures.list.");

        if (index < 0 || index >= textures.Count)
            throw new ArgumentException("The object has no texture " + index + "; it has " + textures.Count + ".");

        return textures[index].Texture;
    }

    /// <summary>Replaces a texture in the meshes of a moveable or a static of the destination wad with an image file.</summary>
    /// <param name="id">The object.</param>
    /// <param name="index">The index of the texture in the texture list of the object.</param>
    /// <param name="fingerprint">The fingerprint of the list, or <see langword="null"/> to skip the check.</param>
    /// <param name="path">The image file.</param>
    /// <param name="external">Whether the texture keeps the path of the image.</param>
    /// <returns>The number of polygons that changed.</returns>
    /// <exception cref="InvalidOperationException">No destination wad is open, the list changed, or the image could not be read.</exception>
    /// <exception cref="ArgumentException">The object, the index or the image is not valid.</exception>
    public int ReplaceTexture(IWadObjectId id, int index, string? fingerprint, string? path, bool external)
    {
        var wadObject = RequireObject(WadArea.Destination, id);
        var texture = RequireTexture(wadObject, index, fingerprint);
        var image = WadTextureFiles.Read(path, out string fullPath);

        WadObjectEdits.RequireReplacementFits(wadObject, texture, image);

        var replacement = WadTextureFiles.Create(image, external ? fullPath : null);
        var meshes = WadObjectEdits.GetMeshes(wadObject);

        return DestinationHistory.RunRecorded(
            "StepReplaceTexture",
            () =>
            {
                int changed = WadObjectEdits.ReplaceTexture(wadObject, texture, replacement);

                if (changed > 0)
                    DestinationDocument.NotifyChanged();

                return changed;
            },
            meshes,
            WadMeshParts.Polygons);
    }

    /// <summary>Writes a texture of an object to an image file.</summary>
    /// <param name="area">The wad of the object.</param>
    /// <param name="id">The object.</param>
    /// <param name="index">The index of the texture in the texture list of the object.</param>
    /// <param name="fingerprint">The fingerprint of the list, or <see langword="null"/> to skip the check.</param>
    /// <param name="path">The image file.</param>
    /// <param name="overwrite">Whether an existing file may be replaced.</param>
    /// <returns>The file that was written.</returns>
    /// <exception cref="InvalidOperationException">The wad is not open, the list changed, or the image could not be written.</exception>
    /// <exception cref="ArgumentException">The object, the index or the path is not valid.</exception>
    public string ExportTexture(WadArea area, IWadObjectId id, int index, string? fingerprint, string? path, bool overwrite)
    {
        var texture = RequireTexture(RequireObject(area, id), index, fingerprint);
        string fullPath = AgentFilePaths.RequireWritablePath(path, "image");

        if (!ImageC.SaveFileFileExtensions.Matches(Path.GetExtension(fullPath)))
            throw new ArgumentException("An image is written as .png, .bmp or .jpg; the path \"" + fullPath + "\" has another extension.");

        AgentFilePaths.RequireFreeOrOverwrite(fullPath, overwrite);

        try
        {
            texture.Image.SaveToFile(fullPath);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            throw new InvalidOperationException("The texture could not be written: " + exception.Message, exception);
        }

        return fullPath;
    }

    /// <summary>Adds an animation at the end of the list of a moveable of the destination wad.</summary>
    /// <param name="id">The moveable.</param>
    /// <param name="name">The name, or <see langword="null"/> for the name of the copied animation or a new name.</param>
    /// <param name="copyFrom">The animation to copy, or <see langword="null"/> for one key frame in the rest pose.</param>
    /// <param name="fingerprint">The fingerprint of the animation list, or <see langword="null"/> to skip the check.</param>
    /// <returns>The index of the new animation.</returns>
    /// <exception cref="InvalidOperationException">A wad is not open, or the list changed.</exception>
    /// <exception cref="ArgumentException">The moveable or the animation to copy is not valid, or the skeletons differ.</exception>
    public int AddAnimation(IWadObjectId id, string? name, (WadArea Area, IWadObjectId Id, int Index)? copyFrom, string? fingerprint)
    {
        var wad = RequireWad(WadArea.Destination);
        var moveable = RequireMoveable(WadArea.Destination, id);

        WadAnimationEdits.RequireFingerprint(moveable, fingerprint);

        if (name is not null && string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("The name of an animation must not be empty.");

        WadAnimation animation;

        if (copyFrom is { } source)
        {
            var sourceMoveable = RequireMoveable(source.Area, source.Id);

            WadAnimationEdits.RequireIndex(sourceMoveable, source.Index);
            animation = sourceMoveable.Animations[source.Index].Clone();
            animation.Name = name?.Trim() ?? animation.Name;
        }
        else
        {
            animation = WadAnimationEdits.CreateRestPose(moveable, name?.Trim() ?? "New Animation " + moveable.Animations.Count);
        }

        // The new animation goes to the end of the list: its index is the number of animations before it.
        int index = moveable.Animations.Count;

        Commit("StepAddAnimation", wad, WadAnimationEdits.WithAdded(moveable, animation));

        return index;
    }

    /// <summary>Deletes an animation of a moveable of the destination wad.</summary>
    /// <param name="id">The moveable.</param>
    /// <param name="index">The index of the animation.</param>
    /// <param name="fingerprint">The fingerprint of the animation list, or <see langword="null"/> to skip the check.</param>
    /// <returns>The indices, after the deletion, of the animations that pointed at the deleted animation.</returns>
    /// <exception cref="InvalidOperationException">No destination wad is open, or the list changed.</exception>
    /// <exception cref="ArgumentException">The moveable or the index is not valid.</exception>
    public IReadOnlyList<int> DeleteAnimation(IWadObjectId id, int index, string? fingerprint)
    {
        var wad = RequireWad(WadArea.Destination);
        var moveable = RequireMoveable(WadArea.Destination, id);

        WadAnimationEdits.RequireFingerprint(moveable, fingerprint);

        var replacement = WadAnimationEdits.WithDeleted(moveable, index, out var orphaned);

        Commit("StepDeleteAnimation", wad, replacement);

        return orphaned;
    }

    /// <summary>Changes the parameters of an animation of a moveable of the destination wad.</summary>
    /// <param name="id">The moveable.</param>
    /// <param name="index">The index of the animation.</param>
    /// <param name="fingerprint">The fingerprint of the animation list, or <see langword="null"/> to skip the check.</param>
    /// <param name="changes">The changes.</param>
    /// <returns><see langword="true"/> when something changed.</returns>
    /// <exception cref="InvalidOperationException">No destination wad is open, or the list changed.</exception>
    /// <exception cref="ArgumentException">The moveable, the index or a value is not valid.</exception>
    public bool SetAnimationProperties(IWadObjectId id, int index, string? fingerprint, AnimationChanges changes)
    {
        var wad = RequireWad(WadArea.Destination);
        var moveable = RequireMoveable(WadArea.Destination, id);

        WadAnimationEdits.RequireFingerprint(moveable, fingerprint);

        var replacement = WadAnimationEdits.WithProperties(moveable, index, changes);

        return replacement is not null && Commit("StepSetAnimationProperties", wad, replacement);
    }

    /// <summary>Replaces the state changes of an animation of a moveable of the destination wad, as the state changes editor does.</summary>
    /// <param name="id">The moveable.</param>
    /// <param name="index">The index of the animation.</param>
    /// <param name="fingerprint">The fingerprint of the animation list, or <see langword="null"/> to skip the check.</param>
    /// <param name="rows">The state changes, one row per dispatch.</param>
    /// <returns><see langword="true"/> when something changed.</returns>
    /// <exception cref="InvalidOperationException">No destination wad is open, or the list changed.</exception>
    /// <exception cref="ArgumentException">The moveable, the index or a value is not valid; the limits follow the option to clamp the state change values.</exception>
    public bool SetStateChanges(IWadObjectId id, int index, string? fingerprint, IReadOnlyList<DispatchValues> rows)
    {
        var wad = RequireWad(WadArea.Destination);
        var moveable = RequireMoveable(WadArea.Destination, id);

        WadAnimationEdits.RequireFingerprint(moveable, fingerprint);

        bool hasBlending = EngineSpec.OfOrUnknown(wad.GameVersion).Wads.HasAnimationBlending;
        var replacement = WadStateChangeEdits.WithStateChanges(moveable, index, rows, hasBlending, _configuration.AnimationEditor_ClampStateChangeValues);

        return replacement is not null && Commit("StepSetStateChanges", wad, replacement);
    }

    /// <summary>Replaces the commands (sounds, effects, position and jump references) of an animation of a moveable of the destination wad, as the animation commands editor does.</summary>
    /// <param name="id">The moveable.</param>
    /// <param name="index">The index of the animation.</param>
    /// <param name="fingerprint">The fingerprint of the animation list, or <see langword="null"/> to skip the check.</param>
    /// <param name="commands">The commands, in their order.</param>
    /// <returns><see langword="true"/> when something changed.</returns>
    /// <exception cref="InvalidOperationException">No destination wad is open, or the list changed.</exception>
    /// <exception cref="ArgumentException">The moveable or the index is not valid, or a command is not one that the editor makes for the game version of the wad.</exception>
    public bool SetAnimCommands(IWadObjectId id, int index, string? fingerprint, IReadOnlyList<WadAnimCommand> commands)
    {
        var wad = RequireWad(WadArea.Destination);
        var moveable = RequireMoveable(WadArea.Destination, id);

        WadAnimationEdits.RequireFingerprint(moveable, fingerprint);

        var replacement = WadAnimCommandRules.WithCommands(moveable, index, commands, wad.GameVersion);

        return replacement is not null && Commit("StepSetAnimCommands", wad, replacement);
    }

    /// <summary>Adds sprites from image files at the end of a sprite sequence of the destination wad, as Add of the sprite editor does.</summary>
    /// <param name="id">The sequence.</param>
    /// <param name="paths">The image files, in the order of the new sprites.</param>
    /// <param name="alignment">The alignment of the new sprites; the editor gives <see cref="SpriteAlignment.New"/>.</param>
    /// <param name="fingerprint">The fingerprint of the sprites, or <see langword="null"/> to skip the check.</param>
    /// <exception cref="InvalidOperationException">No destination wad is open, the sprites changed, or an image could not be read; nothing changed then.</exception>
    /// <exception cref="ArgumentException">The sequence or a path is not valid, or no path was given.</exception>
    public void AddSprites(IWadObjectId id, IReadOnlyList<string?> paths, SpriteAlignment alignment, string? fingerprint)
    {
        var wad = RequireWad(WadArea.Destination);
        var sequence = RequireSpriteSequence(WadArea.Destination, id);

        WadSpriteEdits.RequireFingerprint(sequence, fingerprint);

        if (paths.Count == 0)
            throw new ArgumentException("Name at least one image file to add.");

        var sprites = paths.Select(path => LoadSprite(path, alignment)).ToList();

        Commit("StepAddSprites", wad, WadSpriteEdits.WithAdded(sequence, sprites));
    }

    /// <summary>Replaces a sprite of a sprite sequence of the destination wad with an image file, as Replace of the sprite editor does.</summary>
    /// <param name="id">The sequence.</param>
    /// <param name="index">The index of the sprite.</param>
    /// <param name="path">The image file.</param>
    /// <param name="alignment">The alignment of the new sprite; the editor gives <see cref="SpriteAlignment.New"/>.</param>
    /// <param name="fingerprint">The fingerprint of the sprites, or <see langword="null"/> to skip the check.</param>
    /// <exception cref="InvalidOperationException">No destination wad is open, the sprites changed, or the image could not be read.</exception>
    /// <exception cref="ArgumentException">The sequence, the index or the path is not valid.</exception>
    public void ReplaceSprite(IWadObjectId id, int index, string? path, SpriteAlignment alignment, string? fingerprint)
    {
        var wad = RequireWad(WadArea.Destination);
        var sequence = RequireSpriteSequence(WadArea.Destination, id);

        WadSpriteEdits.RequireFingerprint(sequence, fingerprint);

        // The index is checked before the file is read.
        WadSpriteEdits.RequireIndex(sequence, index);

        Commit("StepReplaceSprite", wad, WadSpriteEdits.WithReplaced(sequence, index, LoadSprite(path, alignment)));
    }

    /// <summary>Recalculates the alignment of sprites of a sprite sequence of the destination wad from the sizes of their images, as Recalculate alignment of the sprite editor does.</summary>
    /// <param name="id">The sequence.</param>
    /// <param name="indices">The indices of the sprites.</param>
    /// <param name="alignment">The alignment.</param>
    /// <param name="fingerprint">The fingerprint of the sprites, or <see langword="null"/> to skip the check.</param>
    /// <returns><see langword="true"/> when something changed.</returns>
    /// <exception cref="InvalidOperationException">No destination wad is open, or the sprites changed.</exception>
    /// <exception cref="ArgumentException">The sequence or an index is not valid, or no index was given.</exception>
    public bool AlignSprites(IWadObjectId id, IReadOnlyList<int> indices, SpriteAlignment alignment, string? fingerprint)
    {
        var wad = RequireWad(WadArea.Destination);
        var sequence = RequireSpriteSequence(WadArea.Destination, id);

        WadSpriteEdits.RequireFingerprint(sequence, fingerprint);

        if (indices.Count == 0)
            throw new ArgumentException("Name at least one sprite to align.");

        return WadSpriteEdits.WithAligned(sequence, indices, alignment) is { } replacement && Commit("StepAlignSprites", wad, replacement);
    }

    /// <summary>Removes sprites of a sprite sequence of the destination wad, as Delete of the sprite editor does.</summary>
    /// <param name="id">The sequence.</param>
    /// <param name="indices">The indices of the sprites.</param>
    /// <param name="fingerprint">The fingerprint of the sprites, or <see langword="null"/> to skip the check.</param>
    /// <returns><see langword="true"/> when something changed.</returns>
    /// <exception cref="InvalidOperationException">No destination wad is open, or the sprites changed.</exception>
    /// <exception cref="ArgumentException">The sequence or an index is not valid.</exception>
    public bool RemoveSprites(IWadObjectId id, IReadOnlyList<int> indices, string? fingerprint)
    {
        var wad = RequireWad(WadArea.Destination);
        var sequence = RequireSpriteSequence(WadArea.Destination, id);

        WadSpriteEdits.RequireFingerprint(sequence, fingerprint);

        var replacement = WadSpriteEdits.WithRemoved(sequence, indices);

        return indices.Count > 0 && Commit("StepRemoveSprites", wad, replacement);
    }

    /// <summary>Reads the animations of an animation file.</summary>
    /// <param name="path">The file.</param>
    /// <param name="preset">The animation preset of the 3D importer, or <see langword="null"/> for the default.</param>
    /// <returns>The animations of the file.</returns>
    /// <exception cref="ArgumentException">The path, its format or the preset is not valid.</exception>
    /// <exception cref="InvalidOperationException">The file could not be read, or it has no animation.</exception>
    public AnimationFileContents ReadAnimationFile(string? path, string? preset)
        => WadAnimationFiles.Read(path, preset, _configuration.GeometryIO_LastUsedAnimationPresetName, 0);

    /// <summary>Imports an animation of a file into a moveable of the destination wad, as a new animation at the end of its list or in place of one.</summary>
    /// <param name="id">The moveable.</param>
    /// <param name="request">The file, the animation in it, and where it goes.</param>
    /// <param name="fingerprint">The fingerprint of the animation list, or <see langword="null"/> to skip the check.</param>
    /// <returns>What was imported, and what may need a fix.</returns>
    /// <exception cref="InvalidOperationException">No destination wad is open, the list changed, or the file could not be read.</exception>
    /// <exception cref="ArgumentException">The moveable, the file, the choice of its animation or the index is not valid, or the skeletons differ.</exception>
    public AnimationImportOutcome ImportAnimation(IWadObjectId id, AnimationImportRequest request, string? fingerprint)
    {
        var wad = RequireWad(WadArea.Destination);
        var moveable = RequireMoveable(WadArea.Destination, id);

        WadAnimationEdits.RequireFingerprint(moveable, fingerprint);

        // The index is checked before the file is read.
        if (request.Replace is { } replace)
            WadAnimationEdits.RequireIndex(moveable, replace);

        // The next animations of a TRW file are relative to the index that the animation gets.
        int index = request.Replace ?? moveable.Animations.Count;
        var contents = WadAnimationFiles.Read(request.Path, request.Preset, _configuration.GeometryIO_LastUsedAnimationPresetName, index);
        var source = AnimationFile.Choose(contents, request.FileAnimationIndex, request.FileAnimationName);
        List<string> warnings = [.. contents.Warnings];
        var replacement = WadAnimationImport.With(moveable, source, request.Replace, request.Name, Path.GetFileNameWithoutExtension(request.Path) ?? string.Empty, request.FramesOnly, warnings);

        Commit("StepImportAnimation", wad, replacement);

        return new AnimationImportOutcome(index, contents.Format, source, [.. warnings, .. WadAnimationImport.CheckReferences(replacement, index)]);
    }

    private static WadSprite LoadSprite(string? path, SpriteAlignment alignment)
    {
        string fullPath = AgentFilePaths.RequireExistingFile(path, "image");

        try
        {
            return WadSpriteEdits.Load(fullPath, alignment);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            throw new InvalidOperationException("The image " + fullPath + " could not be read: " + exception.Message, exception);
        }
    }

    /// <summary>Puts a new instance of an object into its slot of the destination wad as one step of the history.</summary>
    /// <param name="step">The key of the name of the step.</param>
    /// <param name="wad">The destination wad.</param>
    /// <param name="replacement">The new instance.</param>
    /// <returns><see langword="true"/>: something changed.</returns>
    internal bool Commit(string step, Wad2 wad, IWadObject replacement)
    {
        Record(step, () => WadObjectEdits.Replace(wad, replacement));

        return true;
    }

    /// <summary>Puts other animated texture sets in place of those of the destination wad as one step of the history.</summary>
    /// <param name="step">The key of the name of the step.</param>
    /// <param name="wad">The destination wad.</param>
    /// <param name="sets">The new sets.</param>
    /// <returns><see langword="true"/> when something changed.</returns>
    internal bool Commit(string step, Wad2 wad, IReadOnlyList<AnimatedTextureSet> sets)
    {
        if (AnimatedTextureSet.AreSame(wad.AnimatedTextureSets, sets))
            return false;

        Record(step, () =>
        {
            wad.AnimatedTextureSets.Clear();
            wad.AnimatedTextureSets.AddRange(sets);
        });

        return true;
    }

    // Every change checks that the destination is open before it begins, so its history and its document state are there.
    private WadSession Destination
        => _workspace.Destination ?? throw new InvalidOperationException("No destination wad is open.");

    private WadHistory DestinationHistory
        => WadHistory.Of(Destination);

    private WadDocumentState DestinationDocument
        => WadDocumentState.Of(Destination);

    private void Record(string step, Action change)
        => Record(step, () =>
        {
            change();

            return true;
        });

    private T Record<T>(string step, Func<T> change)
        => DestinationHistory.RunRecorded(step, () =>
        {
            T result = change();

            DestinationDocument.NotifyChanged();

            return result;
        });
}
