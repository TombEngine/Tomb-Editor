#nullable enable

namespace SoundTool.Commands;

/// <summary>The ids of the commands of SoundTool, which the menus, the keys and the agents name.</summary>
public static class SoundToolCommandIds
{
    // File.
    public const string FileNew = "file.new";
    public const string FileOpen = "file.open";
    public const string FileSave = "file.save";
    public const string FileSaveAs = "file.saveAs";
    public const string FileClearRecent = "file.clearRecent";

    // The catalog files without a dialog, for agents.
    public const string CatalogNew = "catalog.new";
    public const string CatalogOpen = "catalog.open";
    public const string CatalogSave = "catalog.save";
    public const string CatalogSaveAs = "catalog.saveAs";

    // The reference project.
    public const string ReferenceLoad = "reference.load";
    public const string ReferenceUnload = "reference.unload";

    // The reference project without a dialog, for agents.
    public const string ReferenceOpen = "reference.open";

    // The application.
    public const string AppExit = "app.exit";

    // The catalog, for agents.
    public const string CatalogList = "catalog.list";

    // Sounds.
    public const string SoundAdd = "sound.add";
    public const string SoundCreate = "sound.create";
    public const string SoundSelect = "sound.select";
    public const string SoundGet = "sound.get";
    public const string SoundEdit = "sound.edit";
    public const string SoundSetSamples = "sound.setSamples";
    public const string SoundAssignId = "sound.assignId";
    public const string SoundChangeId = "sound.changeId";
    public const string SoundRemove = "sound.remove";
    public const string SoundSetIncluded = "sound.setIncluded";
    public const string SoundDelete = "sound.delete";
    public const string SoundCopy = "sound.copy";
    public const string SoundPaste = "sound.paste";
    public const string SoundReset = "sound.reset";
    public const string SoundPlay = "sound.play";
    public const string SoundStop = "sound.stop";
    public const string SoundFindNext = "sound.findNext";
    public const string SoundIncludeAll = "sound.includeAll";
    public const string SoundExcludeAll = "sound.excludeAll";

    // Samples.
    public const string SampleAdd = "sample.add";
    public const string SampleBrowse = "sample.browse";
    public const string SampleDelete = "sample.delete";

    // Samples from files without a dialog, for agents.
    public const string SampleAddFiles = "sample.addFiles";

    // MAIN.SFX.
    public const string SfxBuildTr2 = "sfx.buildTr2";
    public const string SfxBuildTr3 = "sfx.buildTr3";
    public const string SfxUnpack = "sfx.unpack";

    // MAIN.SFX without a dialog, for agents.
    public const string SfxBuild = "sfx.build";
    public const string SfxExtract = "sfx.extract";

    // Tools and help.
    public const string ToolsOptions = "tools.options";
    public const string HelpAbout = "help.about";
}
