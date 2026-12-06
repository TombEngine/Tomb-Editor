using System;
using System.Collections.Concurrent;
using System.IO;
using System.Reflection;
using System.Text;
using DarkUI.WPF.Theming.VsCode;

namespace DarkUI.WPF.Theming;

/// <summary>
/// One of the built-in themes of DarkUI.WPF, as a VS Code colour theme file that is embedded in the assembly. A theme that has a <see cref="Palette"/>
/// is applied from the embedded token table, which holds the same colours as its file; a theme without one is resolved from its file.
/// </summary>
/// <param name="Id">The stable id of the theme, which a host stores as the choice of the user (for example <c>darkui.dark</c>).</param>
/// <param name="Name">The name of the theme as a user reads it.</param>
/// <param name="Kind">The VS Code theme type of the theme.</param>
/// <param name="Palette">The built-in palette that applies the theme, or <see langword="null"/> when the theme exists only as its file.</param>
/// <param name="FileName">The name of the embedded theme file.</param>
public sealed record BuiltInTheme(string Id, string Name, VsCodeThemeKind Kind, Theme? Palette, string FileName)
{
    private const string ResourcePrefix = "DarkUI.WPF.Themes.";

    private static readonly ConcurrentDictionary<string, ThemeDefinition> s_resolved = new(StringComparer.Ordinal);

    /// <summary>Reads the text of the embedded theme file.</summary>
    /// <returns>The text of the file, without a byte order mark.</returns>
    /// <exception cref="InvalidDataException">The file is not embedded.</exception>
    public string ReadText()
    {
        var assembly = typeof(BuiltInTheme).Assembly;

        using var stream = assembly.GetManifestResourceStream(ResourcePrefix + FileName)
            ?? throw new InvalidDataException($"The theme file '{FileName}' is not embedded in {assembly.GetName().Name}.");

        using var reader = new StreamReader(stream, Encoding.UTF8, true);

        return reader.ReadToEnd();
    }

    /// <summary>
    /// Gets the definition of the theme. A theme with a <see cref="Palette"/> gives <see cref="ThemeDefinition.FromBuiltIn(Theme)"/>; any other theme
    /// is resolved from its file on the first call and kept.
    /// </summary>
    public ThemeDefinition GetDefinition()
        => Palette is { } palette ? ThemeDefinition.FromBuiltIn(palette) : s_resolved.GetOrAdd(Id, static (_, theme) => theme.Resolve(), this);

    private ThemeDefinition Resolve()
    {
        string text = ReadText();

        return ThemeResolver.Resolve(Name, Kind, DarkUiSectionReader.ReadWorkbenchColors(text), DarkUiSectionReader.Read(text));
    }
}
