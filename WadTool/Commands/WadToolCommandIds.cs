#nullable enable

namespace WadTool.Commands;

/// <summary>The ids of the commands of WadTool, which the menus and the keys name.</summary>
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

    // The conversions of the objects that are selected.
    public const string LightingToVertexColors = "lighting.toVertexColors";
    public const string LightingToNormals = "lighting.toNormals";
    public const string UvToTiled = "uv.toTiled";
    public const string UvToUvMapped = "uv.toUvMapped";
    public const string TexturesConsolidate = "textures.consolidate";

    // Tools and help.
    public const string ToolsAnimatedTextures = "tools.animatedTextures";
    public const string ToolsMeshEditor = "tools.meshEditor";
    public const string ToolsItemProperties = "tools.itemProperties";
    public const string ToolsConvertToTombEngine = "tools.convertToTombEngine";
    public const string ToolsOptions = "tools.options";
    public const string HelpAbout = "help.about";
}
