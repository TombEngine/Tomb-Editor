#nullable enable

using SoundTool.Commands;
using System.Collections.Generic;
using System.Linq;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Commands;

namespace SoundTool.Agent;

/// <summary>
/// What SoundTool tells an agent, and which of the commands that the rule lets through Auto asks about until the user chooses otherwise.
/// </summary>
public static class SoundToolAgentDefinition
{
    /// <summary>The text that tells an agent what the tools cannot say: what the program is and how to change the catalog.</summary>
    public const string Instructions =
        "This is SoundTool, the editor of the sound catalog (SAMPLE INFOS) of Tomb Raider levels. Call catalog.list to see the sounds of the open catalog: id, name, number of samples and whether the sound is included for MAIN.SFX. "
        + "Create a sound with sound.create (id, optional name and .wav sample files by full path) and show it with sound.select; sample.addFiles adds .wav files as samples of a sound, and sound.setSamples sets them by file name. Every change you make to the catalog is an undo step of the user, who can take it back with Undo; you cannot undo yourself. "
        + "Files take full paths: catalog.new and catalog.open replace the catalog (they refuse while it has unsaved changes unless you say to drop them, so ask the user first), catalog.save writes "
        + "it to its XML file and catalog.saveAs to another one. reference.open loads the Tomb Editor project whose sound folders hold the samples. sfx.build writes the MAIN.SFX file of TR2 or TR3 "
        + "from the included sounds, and sfx.extract unpacks one that was built from the open catalog into its samples. Files are written at once and are not undone. "
        + "file.clearRecent, reference.open and reference.unload change the setup of SoundTool, not the catalog, and are not undone; sound.select, sound.play and sound.stop do not change the catalog. "
        + "Commands that open a dialog are not available to you. Depending on the mode the user chose, an edit may first ask the user, who can refuse it.";

    /// <summary>
    /// Gets the ids of the actions that change what Undo cannot take back, so neither a batch nor a preview can hold one (<see cref="CommandHostOptions.CannotBeUndone"/>): replacing the catalog
    /// (which ends its history), saving it (to its own file or to another one), writing MAIN.SFX or samples, clearing the list of recent files, and loading or unloading the reference project.
    /// </summary>
    public static IReadOnlyList<string> CannotBeUndone { get; } =
    [
        SoundToolCommandIds.FileClearRecent,
        SoundToolCommandIds.CatalogNew,
        SoundToolCommandIds.CatalogOpen,
        SoundToolCommandIds.CatalogSave,
        SoundToolCommandIds.CatalogSaveAs,
        SoundToolCommandIds.ReferenceOpen,
        SoundToolCommandIds.ReferenceUnload,
        SoundToolCommandIds.SfxBuild,
        SoundToolCommandIds.SfxExtract
    ];

    /// <summary>Gets the ids of the actions that Auto asks about: those that cannot be undone. Every other command that the rule lets through is recommended.</summary>
    public static IReadOnlyList<string> OffByDefault => CannotBeUndone;

    /// <summary>
    /// Builds the commands an agent can reach, with their recommendations, from the catalog of the program, in the order of the catalog.
    /// </summary>
    /// <param name="host">The command host, once every contributor has registered.</param>
    /// <returns>The permissions.</returns>
    public static AgentPermissionSet CreatePermissions(CommandHost host)
    {
        IReadOnlyCollection<string> allowed = SoundToolAgentRules.Create(host).CommandIds;
        var ids = host.Catalog.Descriptors.Select(static descriptor => descriptor.Id).Where(allowed.Contains);

        return AgentPermissionSet.FromCatalog(host.Catalog.Descriptors, ids, OffByDefault);
    }
}
