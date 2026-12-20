using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using Nickelony.Toolkit.Commands;

namespace TombLib.Workbench.AgentBridge;

/// <summary>
/// The commands of one tool that an agent can ever reach, each with its recommended state: the list that the Options window shows, and the source of the rule that the bridge
/// reads.
/// </summary>
/// <remarks>
/// <para>
/// The set is the outer bound. The rule of the tool (its explicit list of ids) decides what is in the set at all; the settings of the user decide which of those are on
/// (<see cref="CreateRule"/>). A command that the user made no choice about follows its recommendation: every query is recommended, and so is every action except the ones
/// that the tool names as off by default, which are the commands that write files or cannot be undone.
/// </para>
/// <para>
/// The set is immutable and is built once the command catalog of the tool is complete, because the titles and the kinds come from the catalog.
/// </para>
/// </remarks>
public sealed class AgentPermissionSet
{
    private readonly FrozenDictionary<string, AgentPermission> _byId;

    /// <summary>
    /// Initializes a new instance of the <see cref="AgentPermissionSet"/> class.
    /// </summary>
    /// <param name="permissions">The permissions, in the order the Options window lists them.</param>
    /// <exception cref="ArgumentException">Two permissions name one command, or a permission names a command that controls the bridge.</exception>
    public AgentPermissionSet(IEnumerable<AgentPermission> permissions)
    {
        Permissions = [.. permissions];

        // The rule refuses an id of the bridge itself and an invalid id; building it once here reports such a list where it is made.
        _ = new AgentAllowRule(Permissions.Select(static permission => permission.CommandId));

        _byId = Permissions.ToFrozenDictionary(static permission => permission.CommandId, StringComparer.Ordinal);
    }

    /// <summary>Gets the set that allows nothing.</summary>
    public static AgentPermissionSet Empty { get; } = new([]);

    /// <summary>Gets the permissions, in the order the Options window lists them.</summary>
    public IReadOnlyList<AgentPermission> Permissions { get; }

    /// <summary>
    /// Builds the set from the catalog of a tool.
    /// </summary>
    /// <param name="catalog">The commands of the tool, once every contributor has registered.</param>
    /// <param name="commandIds">The ids that the rule of the tool lists, in order. An id that the catalog does not hold, or that names an interactive command or a preset, is left out.</param>
    /// <param name="offByDefault">The ids of the listed actions that write files or cannot be undone, so they start off.</param>
    /// <returns>The set.</returns>
    public static AgentPermissionSet FromCatalog(IEnumerable<CommandDescriptor> catalog, IEnumerable<string> commandIds, IEnumerable<string> offByDefault)
    {
        Dictionary<string, CommandDescriptor> descriptors = [];

        foreach (CommandDescriptor descriptor in catalog)
            descriptors.TryAdd(descriptor.Id, descriptor);

        FrozenSet<string> startsOff = offByDefault.ToFrozenSet(StringComparer.Ordinal);
        List<AgentPermission> permissions = [];
        HashSet<string> seen = new(StringComparer.Ordinal);

        foreach (string id in commandIds)
        {
            if (!seen.Add(id) || !descriptors.TryGetValue(id, out CommandDescriptor? descriptor))
                continue;

            if (descriptor.Kind is CommandKind.Interactive || descriptor.IsPreset)
                continue;

            bool recommended = descriptor.Kind is CommandKind.Query || !startsOff.Contains(id);

            permissions.Add(new AgentPermission(id, descriptor.Kind, descriptor.Title ?? id, descriptor.Description, recommended));
        }

        return new AgentPermissionSet(permissions);
    }

    /// <summary>
    /// Finds the permission of a command.
    /// </summary>
    /// <param name="commandId">The id of the command.</param>
    /// <returns>The permission, or <see langword="null"/> when the set does not hold the command.</returns>
    public AgentPermission? Find(string commandId)
        => _byId.GetValueOrDefault(commandId);

    /// <summary>
    /// Tells whether the settings of a tool allow a command.
    /// </summary>
    /// <param name="settings">The settings of the tool.</param>
    /// <param name="permission">The permission of the command.</param>
    /// <returns>The choice of the user when there is one; otherwise, the recommendation.</returns>
    public static bool IsAllowed(AgentToolSettings settings, AgentPermission permission)
        => settings.CommandChoices.TryGetValue(permission.CommandId, out bool allowed) ? allowed : permission.IsRecommended;

    /// <summary>
    /// Builds the rule that the bridge reads from the settings of the tool.
    /// </summary>
    /// <param name="settings">The settings of the tool.</param>
    /// <returns>The rule; it allows only commands of this set, whatever the settings file names.</returns>
    public AgentAllowRule CreateRule(AgentToolSettings settings)
        => new(Permissions.Where(permission => IsAllowed(settings, permission)).Select(static permission => permission.CommandId));
}
