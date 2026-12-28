#nullable enable

using System.Windows.Media;

namespace TombEditor.Features.Dialogs.ToolBarLayout;

/// <summary>One row of the lists of the toolbar layout. Rows are told apart by the row itself, because a toolbar holds several separators.</summary>
/// <param name="name">The name of the button, under which it is stored, or the caption of a separator.</param>
/// <param name="isSeparator">Whether the row is a separator.</param>
/// <param name="title">The text that the row shows, or <see langword="null"/> for the name.</param>
/// <param name="icon">The icon that the row shows, or <see langword="null"/> for the one that the toolbar has for the name.</param>
public sealed class ToolBarLayoutEntry(string name, bool isSeparator = false, string? title = null, ImageSource? icon = null)
{
    /// <summary>Gets the name of the button, or the caption of a separator.</summary>
    public string Name { get; } = name;

    /// <summary>Gets whether the row is a separator.</summary>
    public bool IsSeparator { get; } = isSeparator;

    /// <summary>Gets the text that the row shows.</summary>
    public string Title { get; } = title ?? name;

    /// <summary>Gets the icon that the row shows, or <see langword="null"/> for the one that the toolbar has for the name.</summary>
    public ImageSource? Icon { get; } = icon;

    /// <inheritdoc/>
    public override string ToString() => Title;
}
