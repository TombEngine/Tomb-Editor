using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using Nickelony.Toolkit.Commands;

namespace TombLib.Workbench.AgentBridge;

/// <summary>
/// The commands of one tool that an agent can reach, each with its recommendation for Auto: the rule of the bridge, the list that "Customize what Auto allows" shows, and
/// the answer to whether a call runs without asking the user.
/// </summary>
/// <remarks>
/// <para>
/// The rule of the tool (its explicit list of ids) decides what is in the set at all, and an agent reaches every command of the set while the switch is on
/// (<see cref="Rule"/>), apart from the commands that only Full control reaches (<see cref="IsReachable"/>). The mode of the tool decides which calls ask the user first
/// (<see cref="RunsWithoutAsking"/>): a query never asks; Full control asks about nothing; Ask before every edit asks about every action; Auto runs the actions it allows and
/// asks about the others. A command that the user made no choice about follows its recommendation in Auto: every action is recommended except the ones that the tool names as
/// off by default, which are the commands that write files or cannot be undone.
/// </para>
/// <para>
/// A tool can also name commands that only Full control reaches, such as undo and redo of any step, which would take back the user's own work. In the other modes they are
/// out of reach, not merely asked about: an agent does not see them and cannot run them, no choice of the user in Auto lets them run, and "Customize what Auto allows" does
/// not list them.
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

        // The rule refuses an id of the bridge itself and an invalid id, so such a list is reported where it is made.
        Rule = new AgentAllowRule(Permissions.Select(static permission => permission.CommandId));

        _byId = Permissions.ToFrozenDictionary(static permission => permission.CommandId, StringComparer.Ordinal);
    }

    /// <summary>Gets the set that holds no command.</summary>
    public static AgentPermissionSet Empty { get; } = new([]);

    /// <summary>Gets the permissions, in the order the Options window lists them.</summary>
    public IReadOnlyList<AgentPermission> Permissions { get; }

    /// <summary>Gets the rule that the bridge reads: every command of the set, and nothing else, whatever the settings file names.</summary>
    public AgentAllowRule Rule { get; }

    /// <summary>
    /// Builds the set from the catalog of a tool.
    /// </summary>
    /// <param name="catalog">The commands of the tool, once every contributor has registered.</param>
    /// <param name="commandIds">The ids that the rule of the tool lists, in order. An id that the catalog does not hold, or that names an interactive command or a preset, is left out.</param>
    /// <param name="offByDefault">The ids of the listed actions that write files or cannot be undone, so Auto asks about them until the user chooses otherwise.</param>
    /// <param name="fullControlOnly">
    /// The ids of the commands that only Full control reaches, such as undo and redo of the user's own steps, or <see langword="null"/> for none. They are not in
    /// <paramref name="commandIds"/>; the set holds them after the listed commands. An id that the catalog does not hold, or that names an interactive command or a preset, is
    /// left out.
    /// </param>
    /// <returns>The set.</returns>
    /// <exception cref="ArgumentException">An id is both listed and named as reached only in Full control.</exception>
    public static AgentPermissionSet FromCatalog(
        IEnumerable<CommandDescriptor> catalog,
        IEnumerable<string> commandIds,
        IEnumerable<string> offByDefault,
        IEnumerable<string>? fullControlOnly = null)
    {
        Dictionary<string, CommandDescriptor> descriptors = [];

        foreach (CommandDescriptor descriptor in catalog)
            descriptors.TryAdd(descriptor.Id, descriptor);

        FrozenSet<string> startsOff = offByDefault.ToFrozenSet(StringComparer.Ordinal);
        FrozenSet<string> listed = commandIds.ToFrozenSet(StringComparer.Ordinal);
        List<AgentPermission> permissions = [];
        HashSet<string> seen = new(StringComparer.Ordinal);

        foreach (string id in commandIds)
        {
            if (!seen.Add(id) || FindAgentCommand(descriptors, id) is not { } descriptor)
                continue;

            bool recommended = descriptor.Kind is CommandKind.Query || !startsOff.Contains(id);

            permissions.Add(new AgentPermission(id, descriptor.Kind, descriptor.Title ?? id, descriptor.Description, recommended));
        }

        foreach (string id in fullControlOnly ?? [])
        {
            if (listed.Contains(id))
                throw new ArgumentException($"The command '{id}' is both listed and reached only in Full control.", nameof(fullControlOnly));

            if (seen.Add(id) && FindAgentCommand(descriptors, id) is { } descriptor)
                permissions.Add(new AgentPermission(id, descriptor.Kind, descriptor.Title ?? id, descriptor.Description, IsRecommended: false, IsFullControlOnly: true));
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
    /// Tells whether Auto runs a command without asking the user.
    /// </summary>
    /// <param name="settings">The settings of the tool.</param>
    /// <param name="permission">The permission of the command.</param>
    /// <returns>
    /// <see langword="false"/> for a command that only Full control reaches, whatever the settings file holds; otherwise the choice of the user when there is one, and the
    /// recommendation when there is none.
    /// </returns>
    public static bool IsAllowedInAuto(AgentToolSettings settings, AgentPermission permission)
    {
        if (permission.IsFullControlOnly)
            return false;

        return settings.AutoChoices.TryGetValue(permission.CommandId, out bool allowed) ? allowed : permission.IsRecommended;
    }

    /// <summary>
    /// Tells whether an agent may see and call a command, as the switch and the mode of the tool say. Whether the call then asks the user is
    /// <see cref="RunsWithoutAsking"/>.
    /// </summary>
    /// <param name="settings">The settings of the tool.</param>
    /// <param name="commandId">The id of the command.</param>
    /// <returns>
    /// <see langword="false"/> while the switch is off, for a command that the set does not hold, and for a command that only Full control reaches while the mode is another;
    /// otherwise <see langword="true"/>.
    /// </returns>
    public bool IsReachable(AgentToolSettings settings, string commandId)
    {
        if (!settings.Enabled || Find(commandId) is not { } permission)
            return false;

        return !permission.IsFullControlOnly || settings.Mode is AgentMode.FullControl;
    }

    /// <summary>
    /// Tells whether a call of an agent runs without asking the user, as the switch and the mode of the tool say.
    /// </summary>
    /// <param name="settings">The settings of the tool.</param>
    /// <param name="commandId">The id of the command.</param>
    /// <returns>
    /// <see langword="false"/> for a command that is out of reach (<see cref="IsReachable"/>); otherwise <see langword="true"/> for a query, for every command in Full control,
    /// and in Auto for a command that Auto allows.
    /// </returns>
    public bool RunsWithoutAsking(AgentToolSettings settings, string commandId)
    {
        if (!IsReachable(settings, commandId) || Find(commandId) is not { } permission)
            return false;

        if (permission.Kind is CommandKind.Query)
            return true;

        return settings.Mode switch
        {
            AgentMode.FullControl => true,
            AgentMode.Auto => IsAllowedInAuto(settings, permission),
            _ => false
        };
    }

    // The descriptor of a command that an agent can be given: one of the catalog that is neither interactive nor a preset.
    private static CommandDescriptor? FindAgentCommand(Dictionary<string, CommandDescriptor> descriptors, string id)
    {
        if (!descriptors.TryGetValue(id, out CommandDescriptor? descriptor) || descriptor.Kind is CommandKind.Interactive || descriptor.IsPreset)
            return null;

        return descriptor;
    }
}
