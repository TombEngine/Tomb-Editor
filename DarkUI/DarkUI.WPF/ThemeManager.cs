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

    public static event Action<Theme>? ThemeChanged;

    public static void Apply(Theme theme)
    {
        var app = Application.Current
            ?? throw new InvalidOperationException("ThemeManager.Apply requires Application.Current. Call after WPFInitializer.InitializeWPF().");

        var next = Load(theme).ToList();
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

        Defaults.CurrentTheme = theme;
        ThemeChanged?.Invoke(theme);
    }

    private static IEnumerable<ResourceDictionary> Load(Theme theme)
    {
        if (!Enum.IsDefined(theme))
            throw new ArgumentOutOfRangeException(nameof(theme), theme, null);

        yield return ThemeDictionaryBuilder.Build(theme);

        // The classic skin adds its control templates on top of the palette (implicit styles override the modern Generic.xaml ones).
        if (theme == Theme.WinRoomEdit)
            yield return new ResourceDictionary { Source = Pack("ClassicRoomEdit/ClassicRoomEdit.xaml") };
    }

    private static Uri Pack(string relativePath)
        => new($"pack://application:,,,/DarkUI.WPF;component/{relativePath}", UriKind.Absolute);
}
