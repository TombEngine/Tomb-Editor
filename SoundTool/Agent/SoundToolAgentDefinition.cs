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
        + "Create a sound with sound.create (id, optional name) and show it with sound.select. Every change you make to the catalog is an undo step of the user, who can take it back with Undo; you cannot undo yourself. "
        + "file.clearRecent and reference.unload change the setup of SoundTool, not the catalog, and are not undone; sound.select, sound.play and sound.stop do not change the catalog. "
        + "Commands that open a dialog are not available to you. Depending on the mode the user chose, an edit may first ask the user, who can refuse it.";

    /// <summary>
    /// Gets the ids of the actions that change what Undo cannot take back, so Auto asks about them: clearing the list of recent files, and unloading the reference project. Every
    /// other command that the rule lets through is recommended.
    /// </summary>
    public static IReadOnlyList<string> OffByDefault { get; } = [SoundToolCommandIds.FileClearRecent, SoundToolCommandIds.ReferenceUnload];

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
