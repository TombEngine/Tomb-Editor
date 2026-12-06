using DarkUI.WPF.Theming;
using Nickelony.CodeKit.ColorThemes;
using Nickelony.Toolkit.ColorSpaces;
using System;
using System.Collections.Generic;
using System.Windows;

namespace TombLib.Theming.Wpf;

/// <summary>
/// What a contributor sees of a theme that is about to be applied: the definition, the dictionary that it may write into, and (when
/// the theme comes from a file) the theme of the file.
/// </summary>
public sealed class ThemeContribution
{
    private readonly Lazy<ColorTheme?> _codeTheme;
    private readonly Lazy<IReadOnlyDictionary<string, ArgbColor>?> _editorColors;

    /// <summary>
    /// Initializes a new instance of the <see cref="ThemeContribution"/> class.
    /// </summary>
    /// <param name="definition">The theme that is applied.</param>
    /// <param name="resources">The detached dictionary that is swapped into the application next.</param>
    /// <param name="entry">The catalog entry of the theme, or <see langword="null"/> when someone applied a theme past the service.</param>
    /// <param name="getCodeTheme">Reads the CodeKit theme of the entry when a contributor asks for it, or <see langword="null"/> for none.</param>
    /// <param name="getEditorColors">Reads the editor colours of the entry when a contributor asks for them, or <see langword="null"/> for none.</param>
    public ThemeContribution(
        ThemeDefinition definition,
        ResourceDictionary resources,
        ThemeCatalogEntry? entry = null,
        Func<ColorTheme?>? getCodeTheme = null,
        Func<IReadOnlyDictionary<string, ArgbColor>?>? getEditorColors = null)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(resources);

        Definition = definition;
        Resources = resources;
        Entry = entry;

        _codeTheme = new Lazy<ColorTheme?>(getCodeTheme ?? (static () => null));
        _editorColors = new Lazy<IReadOnlyDictionary<string, ArgbColor>?>(getEditorColors ?? (static () => null));
    }

    /// <summary>
    /// Gets the theme that is applied.
    /// </summary>
    public ThemeDefinition Definition { get; }

    /// <summary>
    /// Gets the detached dictionary that <c>ThemeManager</c> swaps in next. A contributor writes its keys, or merges its dictionaries, here.
    /// </summary>
    public ResourceDictionary Resources { get; }

    /// <summary>
    /// Gets the catalog entry of the theme, or <see langword="null"/> when someone applied a theme past the service.
    /// </summary>
    public ThemeCatalogEntry? Entry { get; }

    /// <summary>
    /// Gets the CodeKit theme of <see cref="Entry"/> (read on the first ask: a built-in theme is parsed only when a contributor wants it),
    /// or <see langword="null"/> when there is none.
    /// </summary>
    public ColorTheme? CodeTheme
        => _codeTheme.Value;

    /// <summary>
    /// Gets the editor colours of <see cref="Entry"/> by CodeKit key, or <see langword="null"/> when there are none.
    /// </summary>
    public IReadOnlyDictionary<string, ArgbColor>? EditorColors
        => _editorColors.Value;
}
