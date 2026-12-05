using System.IO;
using System.Text;
using System.Text.Json;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The size of every primitive is the same on every theme and never changes by accident (plan, section 1 and 3.3): themes are colours only.
/// One golden file holds one value for each cell, shared by all four themes. A cell whose value differs between themes fails, except
/// for the cells of <see cref="AllowedThemeDifferences"/>, which each name their cause and the plan step that removes them.
/// </summary>
[TestClass]
public class PrimitiveSizeTests
{
    private const string GoldenFile = "primitive-sizes.json";

    private const string ClassicBevelCause =
        "The Classic TextBox and ComboBox templates (ClassicRoomEdit/TextBox.xaml, ComboBox.xaml) draw their sunken bevel as a border of 1,1,0,0 plus an overlay edge of 0,0,1,1, "
        + "so the content host is one pixel wider and taller, and the arrow one pixel further right, than inside the 1 px frame of the shared template. Phase 3a replaces them with "
        + "ControlChrome, which takes the Dark rectangle, and removes these entries.";

    private const string ClassicComboBoxPopupCause =
        "The Classic ComboBox popup is the old template copy (ClassicRoomEdit/ComboBox.xaml, plan section 2.2): it has no MinWidth bound to the box "
        + "and has its own padding. Phase 3a gives Classic the modern popup and removes these entries.";

    private const string ClassicSwatchInsetCause =
        "The Classic ColorPickerButton sets BorderThickness to 3 where every other theme uses 1 (ClassicRoomEdit/ColorPickerButton.xaml:20), so the "
        + "swatch is inset by 3. Decision O10: phase 3b makes the shared value 1 and removes these entries.";

    /// <summary>
    /// The cells whose value is allowed to differ between themes, each with its cause. Their per-theme values are pinned in the golden
    /// file too, so they cannot drift further. An entry that no longer differs fails the test, so the list only shrinks.
    /// </summary>
    /// <remarks>
    /// The key is the cell and the metric, such as <c>ColorPickerButton/Empty.border</c>; the value is the cause. The plan lists the same
    /// causes in section 3.3.
    /// </remarks>
    private static readonly Dictionary<string, string> AllowedThemeDifferences = BuildAllowList(
        (ClassicBevelCause,
        [
            "TextBox/Empty.content", "TextBox/Empty.desired", "TextBox/Text.content", "TextBox/Text.desired",
            "TextBox.FlatDark/Empty.content", "TextBox.FlatDark/Empty.desired", "TextBox.FlatDark/Text.content", "TextBox.FlatDark/Text.desired",
            "AutoCompleteBox/Empty.content", "AutoCompleteBox/Empty.desired", "AutoCompleteBox/Text.content", "AutoCompleteBox/Text.desired",
            "NumericUpDown/Empty.content", "NumericUpDown/Empty.desired",
            "ComboBox/Empty.part-arrow", "ComboBox/Icon.part-arrow", "ComboBox/Rectangle.part-arrow", "ComboBox/Text.part-arrow"
        ]),
        (ClassicComboBoxPopupCause,
        [
            "ComboBox/Empty.popup", "ComboBox/Icon.popup", "ComboBox/Rectangle.popup", "ComboBox/Text.popup"
        ]),
        (ClassicSwatchInsetCause,
        [
            "ColorPickerButton/Empty.border", "ColorPickerButton/Empty.desired"
        ]));

    [TestMethod]
    public void EveryCell_HasOneValueOnAllThemes_ExceptTheAllowList()
    {
        var perTheme = new Dictionary<Theme, SortedDictionary<string, string>>();

        foreach (Theme theme in DarkUiTestHost.Themes)
            DarkUiTestHost.WithTheme(theme, () => perTheme[theme] = SizeSnapshot.Capture());

        WritePerTheme(perTheme);

        SortedDictionary<string, string> reference = perTheme[Theme.Dark];
        var shared = new SortedDictionary<string, string>(StringComparer.Ordinal);
        var themeSpecific = new SortedDictionary<string, SortedDictionary<string, string>>(StringComparer.Ordinal);
        var unexpected = new List<string>();

        foreach (string key in reference.Keys)
        {
            string[] values = [.. DarkUiTestHost.Themes.Select(theme => perTheme[theme].TryGetValue(key, out string? value) ? value : "<missing>")];

            if (values.Distinct(StringComparer.Ordinal).Count() == 1)
            {
                shared[key] = values[0];

                if (AllowedThemeDifferences.ContainsKey(key))
                    unexpected.Add($"{key} is on the allow-list but is the same on every theme now ({values[0]}): remove it from AllowedThemeDifferences.");

                continue;
            }

            var byTheme = new SortedDictionary<string, string>(StringComparer.Ordinal);

            for (int i = 0; i < values.Length; i++)
                byTheme[DarkUiTestHost.Themes[i].ToString()] = values[i];

            if (AllowedThemeDifferences.ContainsKey(key))
                themeSpecific[key] = byTheme;
            else
                unexpected.Add($"{key} differs between themes: " + string.Join(", ", byTheme.Select(pair => $"{pair.Key} {pair.Value}")));
        }

        foreach (Theme theme in DarkUiTestHost.Themes.Skip(1))
        {
            string[] extra = [.. perTheme[theme].Keys.Except(reference.Keys, StringComparer.Ordinal)];

            if (extra.Length > 0)
                unexpected.Add($"{theme} measures cells that Dark does not: {string.Join(", ", extra)}");
        }

        foreach (string key in AllowedThemeDifferences.Keys.Where(key => !reference.ContainsKey(key)))
            unexpected.Add($"{key} is on the allow-list but names no cell.");

        Assert.AreEqual(
            0,
            unexpected.Count,
            "Themes are colours only: the size of a primitive must be the same on every theme (plan, section 1, O10)." + Environment.NewLine
            + string.Join(Environment.NewLine, unexpected));

        GoldenFiles.AssertText(GoldenFile, Serialize(shared, themeSpecific), nameof(PrimitiveSizeTests));
    }

    [TestMethod]
    public void TheCatalog_CoversTheGoldenAndNamesEveryPrimitiveOnce()
    {
        string[] names = [.. PrimitiveCatalog.All.Select(primitive => primitive.Name)];

        Assert.AreEqual(names.Length, names.Distinct(StringComparer.Ordinal).Count(), "A primitive is listed twice.");
        Assert.IsTrue(names.Length >= 40, $"The catalog lists {names.Length} primitives; it covers the Button, ToggleButton, input, range, container, list and menu primitives of DarkUI.");

        foreach (Primitive primitive in PrimitiveCatalog.All)
            Assert.IsTrue(primitive.Contents.Length > 0, primitive.Name + " has no content variant.");
    }

    // What was measured on each theme, for a person to compare when a cell differs.
    private static void WritePerTheme(Dictionary<Theme, SortedDictionary<string, string>> perTheme)
    {
        string folder = Path.Combine(RepoPaths.Artifacts, "size-snapshot");

        Directory.CreateDirectory(folder);

        foreach ((Theme theme, SortedDictionary<string, string> values) in perTheme)
            File.WriteAllLines(Path.Combine(folder, theme + ".txt"), values.Select(pair => $"{pair.Key} = {pair.Value}"));
    }

    private static Dictionary<string, string> BuildAllowList(params (string Cause, string[] Cells)[] groups)
    {
        var allowed = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach ((string cause, string[] cells) in groups)
        {
            foreach (string cell in cells)
                allowed.Add(cell, cause);
        }

        return allowed;
    }

    private static string Serialize(SortedDictionary<string, string> shared, SortedDictionary<string, SortedDictionary<string, string>> themeSpecific)
    {
        using var stream = new MemoryStream();

        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
        {
            writer.WriteStartObject();
            writer.WriteStartObject("shared");

            foreach ((string key, string value) in shared)
                writer.WriteString(key, value);

            writer.WriteEndObject();
            writer.WriteStartObject("themeSpecific");

            foreach ((string key, SortedDictionary<string, string> values) in themeSpecific)
            {
                writer.WriteStartObject(key);

                foreach ((string theme, string value) in values)
                    writer.WriteString(theme, value);

                writer.WriteEndObject();
            }

            writer.WriteEndObject();
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
