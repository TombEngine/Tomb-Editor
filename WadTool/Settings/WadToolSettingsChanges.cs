#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace WadTool.Settings;

/// <summary>
/// Finds what a session changed in its settings and puts only that onto the settings that the store holds now, which may carry values that another instance wrote.
/// </summary>
/// <remarks>
/// Every property of <see cref="WadToolSettings"/> is compared by value, except <see cref="WadToolSettings.Windows"/>, which is compared entry by entry, and
/// those that have no counterpart in the configuration, which the session never changes this way. Another property that is added to the record takes part without a line here.
/// </remarks>
public static class WadToolSettingsChanges
{
    /// <summary>Gets the names of the properties that have no counterpart in the configuration.</summary>
    public static IReadOnlyList<string> WithoutConfiguration { get; } =
        [nameof(WadToolSettings.RecentFiles), nameof(WadToolSettings.ExtensionsTurnedOn), nameof(WadToolSettings.ExtensionsHiddenInStatusBar), nameof(WadToolSettings.ExtensionOptions),
            nameof(WadToolSettings.ExtensionWindows)];

    private static readonly PropertyInfo[] s_values = [.. typeof(WadToolSettings)
        .GetProperties(BindingFlags.Public | BindingFlags.Instance)
        .Where(static property => property.GetMethod is not null && property.SetMethod is not null)
        .Where(static property => property.Name != nameof(WadToolSettings.Windows) && !WithoutConfiguration.Contains(property.Name))];

    /// <summary>Gets a value indicating whether <paramref name="edited"/> differs from <paramref name="baseline"/> in anything that <see cref="Apply"/> carries over.</summary>
    /// <param name="baseline">The settings as the session last took them from the store.</param>
    /// <param name="edited">The settings that the session has now.</param>
    /// <returns><see langword="true"/> when at least one value or window entry differs.</returns>
    public static bool HasChanges(WadToolSettings baseline, WadToolSettings edited)
    {
        return s_values.Any(property => !Equals(property.GetValue(baseline), property.GetValue(edited))) || ChangedWindows(baseline, edited).Count > 0;
    }

    /// <summary>Puts the values that <paramref name="edited"/> changed against <paramref name="baseline"/> onto <paramref name="current"/>.</summary>
    /// <param name="baseline">The settings as the session last took them from the store.</param>
    /// <param name="edited">The settings that the session has now.</param>
    /// <param name="current">The settings that the store holds now; a value that the session did not change stays as it is.</param>
    /// <returns>The new settings; <paramref name="current"/> itself when nothing changed. The recent files are those of <paramref name="current"/>.</returns>
    public static WadToolSettings Apply(WadToolSettings baseline, WadToolSettings edited, WadToolSettings current)
    {
        // The copy is the only reference to the new settings, so setting its init-only properties by reflection changes nothing that anyone holds.
        var result = current with { };
        bool changed = false;

        foreach (var property in s_values)
        {
            object? value = property.GetValue(edited);

            if (Equals(property.GetValue(baseline), value))
                continue;

            property.SetValue(result, value);
            changed = true;
        }

        var windows = ChangedWindows(baseline, edited);

        if (windows.Count > 0)
        {
            var merged = new Dictionary<string, WadToolWindowPlacement>(current.Windows, StringComparer.Ordinal);

            foreach (var (key, placement) in windows)
                merged[key] = placement;

            result = result with { Windows = merged };
            changed = true;
        }

        return changed ? result : current;
    }

    // An entry that the session added or changed; the session never removes one.
    private static List<KeyValuePair<string, WadToolWindowPlacement>> ChangedWindows(WadToolSettings baseline, WadToolSettings edited)
        => [.. edited.Windows.Where(entry => !baseline.Windows.TryGetValue(entry.Key, out var before) || before != entry.Value)];
}
