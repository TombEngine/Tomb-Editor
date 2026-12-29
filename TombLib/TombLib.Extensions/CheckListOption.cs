using System;
using System.Collections.Generic;

namespace TombLib.Extensions;

/// <summary>
/// An option that is a list of entries with a check box each, such as the kinds of objects to export. The program adds buttons that select all or none, and a search box when the list is long.
/// </summary>
/// <param name="Name">The name of the option inside the extension.</param>
/// <param name="Title">The title that the user sees.</param>
/// <param name="GetEntries">
/// Gets the entries, in their order. The program asks on the UI thread each time the user opens the page of the extensions, or the window with the values of a command, so the entries can
/// depend on the open file. It has to be quick. An exception is shown to the user in place of the entries.
/// </param>
/// <example>
/// <code>
/// private static readonly CheckListEntry[] s_kinds = [new("moveables", "Moveables"), new("statics", "Statics"), new("sprites", "Sprites") { IsChecked = false }];
/// private static readonly CheckListOption s_exported = new("exported", "Objects to export", s_kinds);
///
/// // While the exporter runs:
/// CheckListEntry[] chosen = [.. s_kinds.Where(options.Get(s_exported).IsChecked)];
/// </code>
/// </example>
public sealed record CheckListOption(string Name, string Title, Func<IReadOnlyList<CheckListEntry>> GetEntries) : ExtensionOption<CheckListValue>(Name, Title, CheckListValue.Default)
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CheckListOption"/> class with entries that stay the same.
    /// </summary>
    /// <param name="name">The name of the option inside the extension.</param>
    /// <param name="title">The title that the user sees.</param>
    /// <param name="entries">The entries, in their order.</param>
    public CheckListOption(string name, string title, IReadOnlyList<CheckListEntry> entries)
        : this(name, title, () => entries)
    { }
}

/// <summary>
/// One entry of a <see cref="CheckListOption"/>.
/// </summary>
/// <param name="Name">The name of the entry inside the list. Keep it, because the choice of the user is stored under it. Of two entries with the same name, only the first is shown.</param>
/// <param name="Title">The title that the user sees.</param>
public sealed record CheckListEntry(string Name, string Title)
{
    /// <summary>Gets a value indicating whether the entry is checked until the user changes it.</summary>
    public bool IsChecked { get; init; } = true;
}
