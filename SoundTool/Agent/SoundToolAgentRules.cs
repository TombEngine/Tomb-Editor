#nullable enable

using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.Undo.Commands;
using SoundTool.Commands;
using System.Linq;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Commands;

namespace SoundTool.Agent;

/// <summary>
/// Decides which commands of SoundTool an AI agent can reach through the agent bridge.
/// </summary>
/// <remarks>
/// <para>
/// An agent reaches the commands of the kinds <see cref="CommandKind.Query"/> and <see cref="CommandKind.Action"/>, which read the catalog or change it without a user. A command of the kind
/// <see cref="CommandKind.Interactive"/> needs the user and is never offered (the library refuses it as well, whatever the rule says). The user is asked before the first run of each
/// command in a session, and every change that an agent makes is an undo step like any other, which the user can take back.
/// </para>
/// <para>
/// Four commands are left out. Copy and Paste of a sound use the clipboard of the user, which belongs to the whole desktop and not to the catalog; an agent creates and changes sounds with
/// <c>sound.create</c>, <c>sound.edit</c> and <c>sound.setSamples</c> instead. Undo and Redo act on the newest step of the history, which can be a step of the user: an agent that undid it would take back the work of the user, and its next
/// change would clear the redo list of the user. The user undoes what an agent did.
/// </para>
/// <para>
/// The rule is by kind because SoundTool has few commands. A tool with hundreds of commands lists the ids of the agent commands and pins the list with a test.
/// </para>
/// </remarks>
public static class SoundToolAgentRules
{
    /// <summary>The name of the bridge, which the pipe and the relay of an agent derive from.</summary>
    public const string BridgeName = AgentTools.SoundToolId;

    private static readonly string[] s_withheld =
    [
        SoundToolCommandIds.SoundCopy,
        SoundToolCommandIds.SoundPaste,
        UndoCommandSet.UndoCommandId,
        UndoCommandSet.RedoCommandId
    ];

    /// <summary>Creates the rule from the commands that the host holds.</summary>
    /// <param name="host">The command host, once every contributor has registered.</param>
    /// <returns>The rule.</returns>
    public static AgentAllowRule Create(CommandHost host)
    {
        var ids = host.Catalog.Descriptors
            .Where(static descriptor => descriptor.Kind is CommandKind.Query or CommandKind.Action && !s_withheld.Contains(descriptor.Id))
            .Select(static descriptor => descriptor.Id);

        return new AgentAllowRule(ids);
    }
}
