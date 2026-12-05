using System.IO;
using System.Text;
using System.Text.Json;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// Pins every key and value of the four palettes (plan, section 3.1 and appendix B), including the colour that each brush reads. The
/// token layer of phase 2 may rename and regroup the palettes, but every old key must keep its value on every theme: this golden is
/// the proof, and it must stay byte-identical until a phase that changes a palette on purpose regenerates it.
/// </summary>
[TestClass]
public class PaletteValueSnapshotTests
{
    private const string GoldenFile = "palette-values.json";

    // Black is sourced from its theme file since R7. Brush_CheckedHighlight read Color_Selection in the old Black palette, but its alias now reads
    // Color_Button_Border_Checked (VS Code's inputOption.activeBorder, #007ACC), which no old colour key reproduces, so the snapshot label is stale.
    private static readonly HashSet<(Theme Theme, string Key)> s_staleLabels = [(Theme.Black, "Brush_CheckedHighlight")];

    [TestMethod]
    public void EveryPalette_KeepsEveryKeyAndValue()
    {
        var palettes = new SortedDictionary<string, SortedDictionary<string, string>>(StringComparer.Ordinal);

        foreach (Theme theme in DarkUiTestHost.Themes)
            DarkUiTestHost.WithTheme(theme, () => palettes[theme.ToString()] = PaletteSnapshot.Capture());

        GoldenFiles.AssertText(GoldenFile, Serialize(palettes), nameof(PaletteValueSnapshotTests));
    }

    [TestMethod]
    public void EveryBrush_ReadsAColourThatTheSamePaletteDefines()
    {
        var failures = new List<string>();

        foreach (Theme theme in DarkUiTestHost.Themes)
        {
            DarkUiTestHost.WithTheme(theme, () =>
            {
                SortedDictionary<string, string> palette = PaletteSnapshot.Capture();

                foreach ((string key, string line) in palette.Where(static pair => pair.Value.StartsWith("brush <- ", StringComparison.Ordinal)))
                {
                    if (s_staleLabels.Contains((theme, key)))
                        continue;

                    string source = line["brush <- ".Length..].Split(' ')[0];

                    if (!palette.TryGetValue(source, out string? colour) || !colour.StartsWith("color ", StringComparison.Ordinal))
                        failures.Add($"{theme}: {key} reads {source}, which the palette does not define as a colour.");
                    else if (!string.Equals(colour["color ".Length..], line["brush <- ".Length..].Split(' ')[1], StringComparison.Ordinal))
                        failures.Add($"{theme}: {key} is {line}, but {source} is {colour}.");
                }
            });
        }

        Assert.AreEqual(0, failures.Count, string.Join(Environment.NewLine, failures));
    }

    [TestMethod]
    public void TheFourPalettes_DefineTheSameBaseKeys()
    {
        // A palette that lacks a Brush_ key that another one has is a phantom-key bug in waiting.
        var keysByTheme = new Dictionary<Theme, HashSet<string>>();

        foreach (Theme theme in DarkUiTestHost.Themes)
            DarkUiTestHost.WithTheme(theme, () => keysByTheme[theme] = [.. PaletteSnapshot.Capture().Keys.Where(static key => key.StartsWith("Brush_", StringComparison.Ordinal))]);

        HashSet<string> union = [.. keysByTheme.Values.SelectMany(static keys => keys)];

        foreach (Theme theme in DarkUiTestHost.Themes)
        {
            string[] missing = [.. union.Where(key => !keysByTheme[theme].Contains(key)).Order(StringComparer.Ordinal)];

            Assert.AreEqual(0, missing.Length, $"{theme} lacks: {string.Join(", ", missing)}");
        }
    }

    private static string Serialize(SortedDictionary<string, SortedDictionary<string, string>> palettes)
    {
        using var stream = new MemoryStream();

        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
        {
            writer.WriteStartObject();

            foreach ((string theme, SortedDictionary<string, string> lines) in palettes)
            {
                writer.WriteStartObject(theme);

                foreach ((string key, string value) in lines)
                    writer.WriteString(key, value);

                writer.WriteEndObject();
            }

            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
