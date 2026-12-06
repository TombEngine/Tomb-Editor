using System;
using System.Collections.Generic;
using System.Linq;

namespace TombLib.Theming.Wpf;

/// <summary>
/// The themes that the user can pick from, and the files that could not be used. A catalog never changes; a new read makes a new one.
/// </summary>
public sealed class ThemeCatalog
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ThemeCatalog"/> class.
    /// </summary>
    /// <param name="entries">The themes, in the order that a picker lists them.</param>
    /// <param name="issues">The files that could not be used.</param>
    public ThemeCatalog(IReadOnlyList<ThemeCatalogEntry> entries, IReadOnlyList<ThemeFileIssue> issues)
    {
        Entries = entries;
        Issues = issues;
    }

    /// <summary>
    /// Gets the catalog that has nothing in it.
    /// </summary>
    public static ThemeCatalog Empty { get; } = new([], []);

    /// <summary>
    /// Gets the themes: the built-in ones first, then the bundled ones in the order of the manifest, then the user's, ordered by origin and label.
    /// </summary>
    public IReadOnlyList<ThemeCatalogEntry> Entries { get; }

    /// <summary>
    /// Gets the files that could not be used, each with its place of fault, for a picker to show.
    /// </summary>
    public IReadOnlyList<ThemeFileIssue> Issues { get; }

    /// <summary>
    /// Finds a theme by its identity.
    /// </summary>
    /// <param name="id">The identity, as the settings store it; compared without regard to case.</param>
    /// <returns>The theme, or <see langword="null"/> when the catalog has none with that identity (a theme file that was removed).</returns>
    public ThemeCatalogEntry? Find(string? id)
        => string.IsNullOrEmpty(id) ? null : Entries.FirstOrDefault(entry => string.Equals(entry.Id, id, StringComparison.OrdinalIgnoreCase));
}
