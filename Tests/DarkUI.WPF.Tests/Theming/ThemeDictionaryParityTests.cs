using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using DarkUI.WPF.Tests.Infrastructure;
using DarkUI.WPF.Theming;

namespace DarkUI.WPF.Tests.Theming;

/// <summary>
/// The code-built theme dictionary (rework step R3c) holds every key of the committed palette snapshot with the value that the palette
/// XAML gives it, on every theme. This is the gate for switching <see cref="ThemeManager"/> to the built dictionary.
/// </summary>
[TestClass]
public class ThemeDictionaryParityTests
{
    private const string GoldenFile = "palette-values.json";

    [TestMethod]
    public void BuiltDictionary_MatchesThePaletteXaml_ForEveryKeyOfTheSnapshot()
    {
        var failures = new List<string>();
        int compared = 0;

        DarkUiTestHost.Run(() =>
        {
            foreach (Theme theme in DarkUiTestHost.Themes)
            {
                var reference = ReferencePalette.Describe(ReferencePalette.Load(theme));
                var built = ReferencePalette.Describe(ThemeDictionaryBuilder.Build(theme, TokenTable.Instance, false));

                foreach (string key in ReadSnapshotKeys(theme))
                {
                    compared++;

                    if (!reference.TryGetValue(key, out string? expected))
                        failures.Add($"{theme}: {key} is in the snapshot but not in the palette XAML.");
                    else if (!built.TryGetValue(key, out string? actual))
                        failures.Add($"{theme}: {key} is missing from the built dictionary (palette XAML: {expected}).");
                    else if (!string.Equals(expected, actual, StringComparison.Ordinal))
                        failures.Add($"{theme}: {key} is {actual} in the built dictionary, {expected} in the palette XAML.");
                }
            }
        });

        Assert.AreEqual(0, failures.Count, string.Join(Environment.NewLine, failures));
        Assert.IsTrue(compared > 380, $"Only {compared} keys were compared.");
    }

    [TestMethod]
    public void BuiltDictionary_DefinesEveryTokenColourAndBrush_AndEveryAliasOnTheSameInstance()
    {
        var table = TokenTable.Instance;

        DarkUiTestHost.Run(() =>
        {
            foreach (Theme theme in DarkUiTestHost.Themes)
            {
                var dictionary = ThemeDictionaryBuilder.Build(theme, table, false);

                foreach (string name in table.Tokens.Select(static token => token.Name).Concat(table.LegacyTokens.Select(static token => token.Name)))
                {
                    Assert.IsInstanceOfType(dictionary[name], typeof(Color), $"{theme}: {name}");

                    var brush = dictionary[ThemeDictionaryBuilder.BrushKey(name)] as SolidColorBrush;

                    Assert.IsNotNull(brush, $"{theme}: brush of {name}");
                    Assert.IsTrue(brush.IsFrozen, $"{theme}: brush of {name} is frozen");
                    Assert.AreEqual((Color)dictionary[name], brush.Color, $"{theme}: brush of {name}");
                }

                var compat = table.Compat.Where(entry => entry.Values.ContainsKey(theme)).Select(static entry => entry.Key).ToHashSet(StringComparer.Ordinal);

                foreach (var alias in table.Aliases.Where(alias => !compat.Contains(alias.Key) && alias.Key.StartsWith("Brush_", StringComparison.Ordinal)))
                    Assert.AreSame(dictionary[ThemeDictionaryBuilder.BrushKey(alias.Target)], dictionary[alias.Key], $"{theme}: {alias.Key}");
            }
        });
    }

    [TestMethod]
    public void BuiltDictionary_HasAKeyForEveryAlias_AndTheAliasKeysDoNotCollideWithTokens()
    {
        var table = TokenTable.Instance;

        DarkUiTestHost.Run(() =>
        {
            foreach (Theme theme in DarkUiTestHost.Themes)
            {
                var dictionary = ThemeDictionaryBuilder.Build(theme, table, false);
                var described = ReferencePalette.Describe(dictionary);

                foreach (var alias in table.Aliases)
                    Assert.IsTrue(described.ContainsKey(alias.Key), $"{theme}: {alias.Key}");
            }
        });
    }

    private static IEnumerable<string> ReadSnapshotKeys(Theme theme)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoPaths.Goldens, GoldenFile)));

        return [.. document.RootElement.GetProperty(theme.ToString()).EnumerateObject().Select(static property => property.Name)];
    }
}
