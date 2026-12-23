#nullable enable

namespace TombEditor.Features.Dialogs.ToolBarLayout;

/// <summary>One row of the lists of the toolbar layout. Rows are told apart by the row itself, because a toolbar holds several separators.</summary>
/// <param name="name">The name of the button, or the caption of a separator.</param>
/// <param name="isSeparator">Whether the row is a separator.</param>
public sealed class ToolBarLayoutEntry(string name, bool isSeparator = false)
{
    /// <summary>Gets the name of the button, or the caption of a separator.</summary>
    public string Name { get; } = name;

    /// <summary>Gets whether the row is a separator.</summary>
    public bool IsSeparator { get; } = isSeparator;

    /// <inheritdoc/>
    public override string ToString() => Name;
}
