#nullable enable

namespace WadTool.Commands;

/// <summary>The ids of the commands of WadTool, which the menus, the keys and the agents name.</summary>
public static class WadToolCommandIds
{
    // File.
    public const string FileNew = "file.new";
    public const string FileOpenDestination = "file.openDestination";
    public const string FileOpenSource = "file.openSource";
    public const string FileSave = "file.save";
    public const string FileSaveAs = "file.saveAs";
    public const string FileClearRecent = "file.clearRecent";
    public const string FileExit = "file.exit";

    // The reference level.
    public const string ReferenceLoad = "reference.load";
    public const string ReferenceUnload = "reference.unload";

    // Objects that the user works on in the trees.
    public const string ObjectNewMoveable = "object.newMoveable";
    public const string ObjectNewStatic = "object.newStatic";
    public const string ObjectNewSpriteSequence = "object.newSpriteSequence";
    public const string ObjectEdit = "object.edit";
    public const string ObjectEditSkeleton = "object.editSkeleton";
    public const string ObjectEditProperties = "object.editProperties";
    public const string ObjectExportModel = "object.exportModel";
    public const string ObjectResizeModel = "object.resizeModel";
    public const string ObjectChangeSlot = "object.changeSlot";
    public const string ObjectDelete = "object.delete";
    public const string ObjectCopyFromSource = "object.copyFromSource";
    public const string ObjectCopyFromSourceToSlot = "object.copyFromSourceToSlot";

    // The same changes with ids, for agents.
    public const string ObjectRemove = "object.remove";
    public const string ObjectAssignId = "object.assignId";
    public const string LightingToVertexColors = "lighting.toVertexColors";
    public const string LightingToNormals = "lighting.toNormals";
    public const string UvToTiled = "uv.toTiled";
    public const string UvToUvMapped = "uv.toUvMapped";
    public const string TexturesConsolidate = "textures.consolidate";

    // Reads, for agents.
    public const string WadInfo = "wad.info";
    public const string ObjectsList = "objects.list";
    public const string ObjectGet = "object.get";
    public const string TexturesList = "textures.list";
    public const string AnimationsList = "animations.list";
    public const string AnimationGet = "animation.get";
    public const string SpritesList = "sprites.list";
    public const string WadValidate = "wad.validate";

    // Wads without a dialog, for agents.
    public const string WadNew = "wad.new";
    public const string WadOpen = "wad.open";
    public const string WadSave = "wad.save";

    // Objects, meshes and textures without a dialog, for agents.
    public const string ObjectCreate = "object.create";
    public const string ObjectCopy = "object.copy";
    public const string ObjectSetLuaProperties = "object.setLuaProperties";
    public const string StaticImport = "static.import";
    public const string StaticSetProperties = "static.setProperties";
    public const string MeshImport = "mesh.import";
    public const string MeshExport = "mesh.export";
    public const string ModelExport = "model.export";
    public const string ModelResize = "model.resize";
    public const string TextureReplace = "texture.replace";
    public const string TextureExport = "texture.export";

    // Skeletons, the parts of a mesh and the lights of a static without their editors, for agents.
    public const string SkeletonSetBones = "skeleton.setBones";
    public const string SkeletonAddBone = "skeleton.addBone";
    public const string SkeletonRemoveBone = "skeleton.removeBone";
    public const string SkeletonMoveBone = "skeleton.moveBone";
    public const string StaticSetLights = "static.setLights";
    public const string MeshGetFaces = "mesh.getFaces";
    public const string MeshGetVertices = "mesh.getVertices";
    public const string MeshSetFaces = "mesh.setFaces";
    public const string MeshSetVertices = "mesh.setVertices";
    public const string MeshSetProperties = "mesh.setProperties";

    // What belongs to a wad as a whole, without a dialog, for agents.
    public const string WadConvertToTombEngine = "wad.convertToTombEngine";
    public const string AnimatedSetsList = "animatedSets.list";
    public const string AnimatedSetsAdd = "animatedSets.add";
    public const string AnimatedSetsEdit = "animatedSets.edit";
    public const string AnimatedSetsRemove = "animatedSets.remove";
    public const string ReferenceSounds = "reference.sounds";
    public const string ReferenceOpen = "reference.open";

    // Animations without the animation editor, for agents.
    public const string AnimationAdd = "animation.add";
    public const string AnimationDelete = "animation.delete";
    public const string AnimationSetProperties = "animation.setProperties";
    public const string AnimationSetStateChanges = "animation.setStateChanges";
    public const string AnimationSetCommands = "animation.setCommands";

    // Sprites without the sprite editor, for agents.
    public const string SpriteAdd = "sprite.add";
    public const string SpriteReplace = "sprite.replace";
    public const string SpriteRemove = "sprite.remove";
    public const string SpriteAlign = "sprite.align";

    // Key frames and the tools of the animation editor without the editor, for agents.
    public const string AnimationGetFrames = "animation.getFrames";
    public const string AnimationSetFrames = "animation.setFrames";
    public const string AnimationInsertFrames = "animation.insertFrames";
    public const string AnimationDeleteFrames = "animation.deleteFrames";
    public const string AnimationInterpolateFrames = "animation.interpolateFrames";
    public const string AnimationResample = "animation.resample";
    public const string AnimationMirror = "animation.mirror";
    public const string AnimationReverse = "animation.reverse";
    public const string AnimationSplit = "animation.split";
    public const string AnimationFix = "animation.fix";
    public const string AnimationSetBoundingBoxes = "animation.setBoundingBoxes";

    // Animations from files without the animation editor, for agents.
    public const string AnimationFileList = "animationFile.list";
    public const string AnimationImport = "animation.import";
    public const string AnimationImportBatch = "animation.importBatch";
    public const string AnimationExport = "animation.export";

    // Tools and help.
    public const string ToolsAnimatedTextures = "tools.animatedTextures";
    public const string ToolsMeshEditor = "tools.meshEditor";
    public const string ToolsItemProperties = "tools.itemProperties";
    public const string ToolsConvertToTombEngine = "tools.convertToTombEngine";
    public const string ToolsOptions = "tools.options";
    public const string HelpAbout = "help.about";
}
