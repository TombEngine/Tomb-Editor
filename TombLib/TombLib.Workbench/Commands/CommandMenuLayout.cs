using System;
using System.Collections.Generic;
using Nickelony.Toolkit.Commands;

namespace TombLib.Workbench.Commands;

/// <summary>
/// The one table of the menu bar of an application: for each command the menu, the group and the place among the others (a menu table is data, so a change of the menus is one row).
/// </summary>
/// <remarks>
/// <para>
/// The table gives a command its menu placement when the host registers it (<see cref="Place"/>), so the places that declare a command say nothing about the menus. The order of the
/// items is the order of the rows, which the menu surface reads from the order of each placement (a submenu and a menu sort by the lowest order that they hold). A command that no row
/// names has no menu, and one that declares a menu of its own is refused.
/// </para>
/// <para>
/// A group is a run of rows with the same group number in one top-level menu, the rows of its submenus included; the first row of a group after another begins a group, which the surface
/// draws as a divider. When that row is the first of a submenu, the divider stands before the submenu in its parent.
/// </para>
/// </remarks>
public sealed class CommandMenuLayout
{
    private readonly MenuEntry[] _entries;
    private readonly bool[] _beginsGroup;
    private readonly Dictionary<string, int> _exact = new(StringComparer.Ordinal);
    private readonly List<(string Prefix, int Index)> _families = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="CommandMenuLayout"/> class.
    /// </summary>
    /// <param name="entries">The rows, in the order of the menus and of the items.</param>
    /// <exception cref="ArgumentException">A command is named twice, or a row has no id or no menu.</exception>
    public CommandMenuLayout(IEnumerable<MenuEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);

        _entries = [.. entries];
        _beginsGroup = new bool[_entries.Length];

        var lastGroupOfMenu = new Dictionary<string, int>(StringComparer.Ordinal);

        for (int i = 0; i < _entries.Length; i++)
        {
            MenuEntry entry = _entries[i];

            ArgumentException.ThrowIfNullOrWhiteSpace(entry.CommandId, nameof(entries));
            ArgumentException.ThrowIfNullOrWhiteSpace(entry.Path, nameof(entries));

            if (entry.CommandId.EndsWith('*'))
                _families.Add((entry.CommandId[..^1], i));
            else if (!_exact.TryAdd(entry.CommandId, i))
                throw new ArgumentException($"The command {entry.CommandId} is in the menu table twice.", nameof(entries));

            string menu = entry.Path.Split('/')[0];

            _beginsGroup[i] = lastGroupOfMenu.TryGetValue(menu, out int group) && group != entry.Group;
            lastGroupOfMenu[menu] = entry.Group;
        }

        // The longest prefix wins when a family lies inside another.
        _families.Sort(static (left, right) => right.Prefix.Length.CompareTo(left.Prefix.Length));
    }

    /// <summary>
    /// Gets the rows of the table.
    /// </summary>
    public IReadOnlyList<MenuEntry> Entries => _entries;

    /// <summary>
    /// Finds the row of a command.
    /// </summary>
    /// <param name="commandId">The id of the command.</param>
    /// <returns>The row, or <see langword="null"/> when the table has no row for the command.</returns>
    public MenuEntry? Find(string commandId)
        => IndexOf(commandId) is { } index ? _entries[index] : null;

    /// <summary>
    /// Gives a command the menu placement of its row.
    /// </summary>
    /// <param name="descriptor">The command.</param>
    /// <returns>The command with its menu, its place (the order of its row) and its group, or the command itself when the table has no row for it and it declares no menu.</returns>
    /// <exception cref="InvalidOperationException">
    /// The table has no row for the command, and the command declares a menu of its own. The table is the one source of the menus, and a placement cannot be taken off a command, so
    /// the command is refused instead of showing in a menu that the table does not know.
    /// </exception>
    public CommandDescriptor Place(CommandDescriptor descriptor)
    {
        if (IndexOf(descriptor.Id) is { } index)
            return descriptor.WithMenuPlacement(_entries[index].Path, _beginsGroup[index], order: index);

        return descriptor.MenuPlacement is { } own
            ? throw new InvalidOperationException($"The command {descriptor.Id} declares the menu {own.Container}, and the menu table has no row for it: add a row to the table instead.")
            : descriptor;
    }

    private int? IndexOf(string commandId)
    {
        if (_exact.TryGetValue(commandId, out int index))
            return index;

        foreach ((string prefix, int family) in _families)
        {
            if (commandId.StartsWith(prefix, StringComparison.Ordinal))
                return family;
        }

        return null;
    }
}
