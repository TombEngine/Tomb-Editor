using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.Generic;
using TombLib.Extensions;

namespace TombLib.Workbench.Wpf.Extensions;

/// <summary>
/// A part of an <see cref="ExtensionOptionForm"/>: a section that folds, or options without a heading.
/// </summary>
/// <param name="section">The section, or <see langword="null"/> for options that name none.</param>
/// <param name="rows">The rows of its options.</param>
public sealed partial class ExtensionOptionFormSection(OptionSection? section, IReadOnlyList<ExtensionOptionRow> rows) : ObservableObject
{
    [ObservableProperty]
    private bool _isOpen = section is not { IsFolded: true };

    /// <summary>Gets the title of the heading; empty for no heading.</summary>
    public string Title => section?.Title ?? string.Empty;

    /// <summary>Gets a value indicating whether there is a heading, which opens and closes the section.</summary>
    public bool HasHeading => section is not null;

    /// <summary>Gets the rows.</summary>
    public IReadOnlyList<ExtensionOptionRow> Rows => rows;
}
