#nullable enable

using System.Collections.Generic;
using WadTool.Commands;

namespace WadTool.Agent;

/// <summary>
/// Decides which commands of WadTool an agent can reach through the agent bridge: an explicit list of ids, pinned by a test, so a new command never becomes reachable by accident.
/// </summary>
/// <remarks>
/// <para>
/// The reads describe the open wads, one object in full, its textures, the faces and vertices of a mesh, the animations of a moveable and those of an animation file, the animated texture
/// sets and the sounds of the reference level, and check a wad against its game version. The actions name every object by kind and slot, and an animation, a texture, a bone, a face or a
/// vertex by its index with the fingerprint of the read that gave the index; they never read what the user has selected: an action that the user starts from a menu is run with
/// the selected objects as its argument, and a run without ids is invalid. Every change of the destination wad is one undo step of the user,
/// except what replaces the whole wad.
/// </para>
/// <para>
/// The wad files are reached through the commands that take a full path and never ask: <c>wad.new</c>, <c>wad.open</c> and <c>wad.convertToTombEngine</c> refuse while the destination has unsaved changes unless the agent
/// says to drop them, and <c>wad.save</c>, <c>mesh.export</c>, <c>model.export</c> and <c>texture.export</c> replace an existing file only when the agent says so. The mode of WadTool decides which of them ask the
/// user first; Auto asks about the commands that write files, replace the wad or change a setting (<see cref="WadToolAgentDefinition.OffByDefault"/>).
/// </para>
/// <para>
/// Left out, with the reason: every Interactive command (the library refuses them as well: they open dialogs, and the agent would wait for a person), which includes New, Open and Save of the
/// menus, the editors and <c>reference.load</c>, which asks for a file (<c>reference.open</c> takes it); <c>file.clearRecent</c> and <c>reference.unload</c> (they only take away what the
/// user set up); the moving of vertices, which <c>mesh.import</c> does with a whole mesh; and
/// Undo and Redo, because an agent that undid the newest step would take back the work of the user, and its next change would clear the redo list of the user. The user undoes what an agent
/// did: every step of an agent is labeled with the name of the command and the word Agent.
/// </para>
/// </remarks>
public static class WadToolAgentRules
{
    /// <summary>Gets the ids of the commands that an agent can reach: the reads first, then the changes by family.</summary>
    public static IReadOnlyList<string> CommandIds { get; } =
    [
        WadToolCommandIds.WadInfo,
        WadToolCommandIds.ObjectsList,
        WadToolCommandIds.ObjectGet,
        WadToolCommandIds.TexturesList,
        WadToolCommandIds.AnimationsList,
        WadToolCommandIds.AnimationGet,
        WadToolCommandIds.AnimationGetFrames,
        WadToolCommandIds.SpritesList,
        WadToolCommandIds.WadValidate,
        WadToolCommandIds.AnimationFileList,
        WadToolCommandIds.MeshGetFaces,
        WadToolCommandIds.MeshGetVertices,
        WadToolCommandIds.AnimatedSetsList,
        WadToolCommandIds.ReferenceSounds,
        WadToolCommandIds.WadNew,
        WadToolCommandIds.WadOpen,
        WadToolCommandIds.WadSave,
        WadToolCommandIds.WadConvertToTombEngine,
        WadToolCommandIds.ReferenceOpen,
        WadToolCommandIds.ObjectCreate,
        WadToolCommandIds.ObjectCopy,
        WadToolCommandIds.ObjectRemove,
        WadToolCommandIds.ObjectAssignId,
        WadToolCommandIds.ObjectSetLuaProperties,
        WadToolCommandIds.StaticImport,
        WadToolCommandIds.StaticSetProperties,
        WadToolCommandIds.StaticSetLights,
        WadToolCommandIds.SkeletonSetBones,
        WadToolCommandIds.SkeletonAddBone,
        WadToolCommandIds.SkeletonRemoveBone,
        WadToolCommandIds.SkeletonMoveBone,
        WadToolCommandIds.MeshImport,
        WadToolCommandIds.MeshExport,
        WadToolCommandIds.ModelExport,
        WadToolCommandIds.ModelResize,
        WadToolCommandIds.MeshSetFaces,
        WadToolCommandIds.MeshSetVertices,
        WadToolCommandIds.MeshSetProperties,
        WadToolCommandIds.LightingToVertexColors,
        WadToolCommandIds.LightingToNormals,
        WadToolCommandIds.UvToTiled,
        WadToolCommandIds.UvToUvMapped,
        WadToolCommandIds.TexturesConsolidate,
        WadToolCommandIds.TextureReplace,
        WadToolCommandIds.TextureExport,
        WadToolCommandIds.AnimatedSetsAdd,
        WadToolCommandIds.AnimatedSetsEdit,
        WadToolCommandIds.AnimatedSetsRemove,
        WadToolCommandIds.SpriteAdd,
        WadToolCommandIds.SpriteReplace,
        WadToolCommandIds.SpriteRemove,
        WadToolCommandIds.SpriteAlign,
        WadToolCommandIds.AnimationAdd,
        WadToolCommandIds.AnimationDelete,
        WadToolCommandIds.AnimationSetProperties,
        WadToolCommandIds.AnimationSetStateChanges,
        WadToolCommandIds.AnimationSetCommands,
        WadToolCommandIds.AnimationSetFrames,
        WadToolCommandIds.AnimationInsertFrames,
        WadToolCommandIds.AnimationDeleteFrames,
        WadToolCommandIds.AnimationInterpolateFrames,
        WadToolCommandIds.AnimationResample,
        WadToolCommandIds.AnimationMirror,
        WadToolCommandIds.AnimationReverse,
        WadToolCommandIds.AnimationSplit,
        WadToolCommandIds.AnimationFix,
        WadToolCommandIds.AnimationSetBoundingBoxes,
        WadToolCommandIds.AnimationImport,
        WadToolCommandIds.AnimationImportBatch,
        WadToolCommandIds.AnimationExport
    ];
}
