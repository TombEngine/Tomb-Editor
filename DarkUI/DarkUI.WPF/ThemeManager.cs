using DarkUI.WPF.Theming;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace DarkUI.WPF;

/// <summary>
/// Swaps the active theme <see cref="ResourceDictionary"/> set in
/// <see cref="Application.Current"/>.Resources at runtime. The palette is built in code
/// by <see cref="ThemeDictionaryBuilder"/> and replaces the previous one in a single step.
/// Control templates reference brushes via <c>DynamicResource</c>, so every control
/// re-resolves the new palette without a reload.
/// </summary>
public static class ThemeManager
{
    private static readonly List<ResourceDictionary> _current = new();

    private static ThemeDefinition? s_definition;

    private static bool s_isBuiltIn = true;

    private static Action<ThemeDefinition, ResourceDictionary>? s_contributor;

    /// <summary>Raised after a theme is applied, with its base built-in theme. It cannot tell two user themes of the same base apart: use <see cref="ThemeDefinitionChanged"/> for that.</summary>
    public static event Action<Theme>? ThemeChanged;

    /// <summary>Raised after a theme is applied, with the definition that was applied, so a user theme keeps its own name and kind.</summary>
    public static event Action<ThemeDefinition>? ThemeDefinitionChanged;

    /// <summary>
    /// Gets the definition of the theme that is applied. For a built-in theme it is <see cref="ThemeDefinition.FromBuiltIn(Theme)"/>, whose name is the
    /// name of the theme; the colours of the Dark brightness option are not part of it. Before any theme is applied it is the definition of <see cref="Defaults.CurrentTheme"/>.
    /// </summary>
    public static ThemeDefinition Current
        => s_definition ??= ThemeDefinition.FromBuiltIn(Defaults.CurrentTheme);

    /// <summary>
    /// Sets the one contributor that every apply calls after the palette is built and before it replaces the previous one, with the definition that is
    /// applied (for a built-in theme, <see cref="ThemeDefinition.FromBuiltIn(Theme)"/>) and the detached dictionary that is swapped in next. The
    /// contributor adds keys to that dictionary, so a theme switch stays one replace. An exception of the contributor leaves the previous theme applied
    /// and propagates to the caller of <c>Apply</c> or <see cref="Reapply"/>. Passing <see langword="null"/> removes the contributor.
    /// </summary>
    /// <param name="contributor">The contributor, or <see langword="null"/>.</param>
    public static void SetContributor(Action<ThemeDefinition, ResourceDictionary>? contributor)
        => s_contributor = contributor;

    /// <summary>Applies a built-in theme: its palette comes from the embedded token table.</summary>
    public static void Apply(Theme theme)
    {
        var next = Load(theme).ToList();
        var definition = ThemeDefinition.FromBuiltIn(theme);

        Contribute(definition, next);
        Swap(next);

        Defaults.CurrentTheme = theme;
        s_definition = definition;
        s_isBuiltIn = true;

        ThemeChanged?.Invoke(theme);
        ThemeDefinitionChanged?.Invoke(s_definition);
    }

    /// <summary>
    /// Applies a built-in theme of <see cref="BuiltInThemes"/>. A theme with a palette goes through <see cref="Apply(Theme)"/>, which builds it from the token table
    /// (and applies the Dark brightness option); the other, <see cref="BuiltInThemes.DarkOriginal"/>, goes through <see cref="Apply(ThemeDefinition)"/> with its resolved file.
    /// </summary>
    /// <param name="theme">The built-in theme.</param>
    public static void Apply(BuiltInTheme theme)
    {
        ArgumentNullException.ThrowIfNull(theme);

        if (theme.Palette is { } palette)
            Apply(palette);
        else
            Apply(theme.GetDefinition());
    }

    /// <summary>
    /// Applies a resolved theme. Its base built-in theme supplies the resources that no token reproduces, and is what <see cref="Defaults.CurrentTheme"/>
    /// and <see cref="ThemeChanged"/> report; <see cref="Current"/> and <see cref="ThemeDefinitionChanged"/> report the definition itself.
    /// </summary>
    public static void Apply(ThemeDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);

        var next = Load(definition).ToList();

        Contribute(definition, next);
        Swap(next);

        Defaults.CurrentTheme = definition.BaseTheme;
        s_definition = definition;
        s_isBuiltIn = false;

        ThemeChanged?.Invoke(definition.BaseTheme);
        ThemeDefinitionChanged?.Invoke(definition);
    }

    /// <summary>
    /// Applies <see cref="Current"/> again, for a host that changed something the palette depends on (the Dark brightness option, a window that
    /// was created later). A built-in theme goes through <see cref="Apply(Theme)"/>, so the Dark brightness option applies; a user theme goes through
    /// <see cref="Apply(ThemeDefinition)"/> and stays the active theme, unlike <c>Apply(Defaults.CurrentTheme)</c>, which would drop it for its base theme.
    /// </summary>
    public static void Reapply()
    {
        if (s_isBuiltIn)
            Apply(Current.BaseTheme);
        else
            Apply(Current);
    }

    private static void Contribute(ThemeDefinition definition, List<ResourceDictionary> next)
    {
        if (s_contributor is null)
            return;

        foreach (var dictionary in next)
            s_contributor(definition, dictionary);
    }

    private static void Swap(List<ResourceDictionary> next)
    {
        var app = Application.Current
            ?? throw new InvalidOperationException("ThemeManager.Apply requires Application.Current. Call after WPFInitializer.InitializeWPF().");

        var merged = app.Resources.MergedDictionaries;

        if (next.Count == _current.Count && _current.All(merged.Contains))
        {
            // One replace per dictionary keeps the position of the palette and invalidates the resources once.
            for (int i = 0; i < next.Count; i++)
                merged[merged.IndexOf(_current[i])] = next[i];
        }
        else
        {
            foreach (var dict in _current)
                merged.Remove(dict);

            foreach (var dict in next)
                merged.Add(dict);
        }

        _current.Clear();
        _current.AddRange(next);
    }

    private static IEnumerable<ResourceDictionary> Load(Theme theme)
    {
        if (!Enum.IsDefined(theme))
            throw new ArgumentOutOfRangeException(nameof(theme), theme, null);

        yield return ThemeDictionaryBuilder.Build(theme);
    }

    private static IEnumerable<ResourceDictionary> Load(ThemeDefinition definition)
    {
        yield return ThemeDictionaryBuilder.Build(definition);
    }
}
