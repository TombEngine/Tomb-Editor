#nullable enable

using System.Collections.Generic;
using TombLib.Graphics;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Commands;
using WadTool.Commands;

namespace WadTool.Agent;

/// <summary>
/// What WadTool tells an agent, and which of the commands that the rule lists Auto asks about until the user chooses otherwise.
/// </summary>
public static class WadToolAgentDefinition
{
    /// <summary>The text that tells an agent what the tools cannot say: what the program is and how to change the wad.</summary>
    public const string Instructions =
        "This is WadTool, the editor of the object wads (moveables, statics and sprite sequences) of levels of the classic games. Call wad.info to see the open wads, objects.list to see the "
        + "objects of one (kind, slot or type id, and name) and object.get for one object in full; textures.list gives the textures of an object and animations.list the animations of a moveable, "
        + "each with a fingerprint. You change the destination wad only, and you name the objects by kind and slot; what the user has selected in the trees is not part of your commands. "
        + "Sizes are in world units, 1024 to a sector of the level. " + MeasuredSize.Guidance + "Lara, the enemies and the vehicles look along +Z, and an object for a wall has its back at +Z. "
        + "Files: wad.new and wad.open replace the destination (they refuse while it has unsaved changes unless you say to drop them, so ask the user first), wad.open also opens the source, and "
        + "wad.save writes the destination as .wad2. Every path is a full path. Objects: object.create, object.copy (from the source wad, or within the destination), object.remove, "
        + "object.assignId (move to a free slot), object.setLuaProperties, static.import, static.setProperties and static.setLights. wad.convertToTombEngine makes a Tomb Engine wad of the destination "
        + "(it refuses unsaved changes as wad.open does). Skeletons: skeleton.setBones writes the names, links and offsets of bones, and skeleton.addBone, skeleton.removeBone and skeleton.moveBone "
        + "change the list of the bones together with the rotations of all animations; pass the bonesFingerprint of object.get. Meshes and textures: mesh.import, mesh.export, texture.replace and texture.export, "
        + "a texture named by its index in textures.list; the conversions of the lighting and of the texture mapping, and textures.consolidate. mesh.getFaces and mesh.getVertices page through one mesh, with filters to choose by; "
        + "mesh.setFaces writes the texture, blend mode, shine and double-sided flag of the faces that you name, mesh.setVertices the shade, glow, move and bone weights of vertices, and "
        + "mesh.setProperties the hidden flag, the bounding sphere and the normals; an index belongs to the fingerprint of its read. animatedSets.list, animatedSets.add, animatedSets.edit and "
        + "animatedSets.remove work on the animated textures of the wad, which only Tomb Engine plays from a wad. Sprites: sprite.add, "
        + "sprite.replace and sprite.remove take image files and the indices of sprites.list, with its fingerprint; sprite.add and sprite.replace take an alignment, and sprite.align recalculates the alignment of sprites. Animations: animation.add, animation.delete, "
        + "animation.setProperties, animation.setStateChanges and animation.setCommands, an animation named by its index in animations.list; pass the fingerprint of that list, so an edit of a "
        + "list that changed is refused instead of changing the wrong animation. animation.get answers the state changes and the commands (sounds, effects, jumps) of one animation in the "
        + "shape that the two set commands take: read, change and send the whole list back. reference.sounds lists the sounds of the reference level (reference.open loads a level project), whose ids a playSound command takes; "
        + "with a reference level the answers warn about a sound that it does not have. animation.import brings an animation in from a .gltf, .fbx or .dae model, the .anim XML of the "
        + "animation editor or a .trw file, as a new animation or in place of one; animationFile.list shows the animations of a file with the number of bones each rotates, which must be the number of bones of the moveable (object.get lists them), so pick "
        + "the animation by its index or name there. animation.export writes .anim files, model.export writes a whole moveable with its bones, meshes and animations to a .gltf, .fbx or .dae file for a 3D program, and animation.importBatch reads a folder of numbered ones back. "
        + "Key frames: animation.getFrames pages through the poses of an animation (the root position and the bounding box in world units, the rotations of the bones in degrees) with a "
        + "framesFingerprint, and animation.setFrames, animation.insertFrames, animation.deleteFrames and animation.interpolateFrames edit them; animation.resample, animation.mirror, "
        + "animation.reverse and animation.split work on a whole animation. Each of them moves the end frame, the animation commands, the state changes and the links of other animations along, "
        + "so do not correct these afterwards. model.resize makes a whole moveable or static larger or smaller, along all axes or some. animation.setBoundingBoxes calculates the collision boxes from the meshes after a pose or a mesh changed, and animation.fix repairs broken links. To bring a rigged model in, copy a moveable with the same skeleton (object.copy), replace the meshes of its bones (mesh.import) and import "
        + "its animations. Before saving, wad.validate checks the wad against its game version and lists what the level compiler would drop or cut (broken animation links and frame ranges, key frames for another skeleton, slots the game does not have, meshes and sprites the compiler fixes up or leaves out). Every change of the destination wad is an undo step of the user, labeled with the word Agent, who can take it back; you cannot undo yourself. Saving and exporting "
        + "write files at once and are not undone. Commands that open a dialog or an editor are not available to you, and while the user runs a command or has a window open your changes are "
        + "refused: try again later. A NotFound for wad.info or objects.list, or a refusal that says the application could not ask for approval, can mean that agent access is off at the "
        + "moment: try again later. Depending on the mode the user chose, an edit may first ask the user, who can refuse it.";

    /// <summary>
    /// Gets the ids of the listed actions whose effect no undo step takes back, so neither a batch nor a preview can hold one (<see cref="CommandHostOptions.CannotBeUndone"/>). A command that
    /// saves, exports or deletes a file belongs here.
    /// </summary>
    /// <remarks>
    /// <c>wad.save</c>, <c>mesh.export</c>, <c>model.export</c>, <c>texture.export</c> and <c>animation.export</c> write the files of the user; <c>wad.new</c>, <c>wad.open</c> and
    /// <c>wad.convertToTombEngine</c> replace the destination wad and end its undo history; <c>reference.open</c> changes the project that the settings remember.
    /// </remarks>
    public static IReadOnlyList<string> CannotBeUndone { get; } =
    [
        WadToolCommandIds.WadNew,
        WadToolCommandIds.WadOpen,
        WadToolCommandIds.WadSave,
        WadToolCommandIds.WadConvertToTombEngine,
        WadToolCommandIds.ReferenceOpen,
        WadToolCommandIds.MeshExport,
        WadToolCommandIds.ModelExport,
        WadToolCommandIds.TextureExport,
        WadToolCommandIds.AnimationExport
    ];

    /// <summary>
    /// Gets the ids of the listed actions that Auto asks about: those that cannot be undone. Every other listed command is recommended: the queries read only, and every other listed action is an
    /// undo step of the user.
    /// </summary>
    public static IReadOnlyList<string> OffByDefault => CannotBeUndone;

    /// <summary>
    /// Builds the commands an agent can reach, with their recommendations, from the catalog of the program.
    /// </summary>
    /// <param name="host">The command host, once every contributor has registered.</param>
    /// <returns>The permissions.</returns>
    public static AgentPermissionSet CreatePermissions(CommandHost host)
        => AgentPermissionSet.FromCatalog(host.Catalog.Descriptors, WadToolAgentRules.CommandIds, OffByDefault);
}
