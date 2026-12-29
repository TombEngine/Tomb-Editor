#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.Workbench.Settings;

namespace TombEditor.Features.Toolbar;

/// <summary>A menu that a button of the toolbar opens. Each entry switches something of the 3D view on or off.</summary>
/// <param name="Title">The tool tip of the button.</param>
/// <param name="Icon">The path of the icon in <c>TombLib.Icons</c>. The button runs no command, so it has an icon of its own.</param>
/// <param name="Groups">The entries, with a separator between the groups: the command, and the setting that it flips.</param>
internal sealed record ToolbarMenuSpec(string Title, string Icon, IReadOnlyList<IReadOnlyList<(string Command, SettingDescriptor<bool> Flag)>> Groups)
{
    /// <summary>Gets the entries of all groups.</summary>
    public IEnumerable<(string Command, SettingDescriptor<bool> Flag)> Items => Groups.SelectMany(static group => group);
}
