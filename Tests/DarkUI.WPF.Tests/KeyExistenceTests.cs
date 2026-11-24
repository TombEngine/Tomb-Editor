using System.Text.RegularExpressions;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// Every colour, brush, opacity, flag and metric key that the XAML and the C# of the product refer to exists on every theme (plan,
/// section 3.1). A key that no palette defines resolves to nothing: the brush is null, so a text is drawn in the inherited colour and a
/// border is not drawn (the phantom keys of findings D6 and D7). The scan compares the references with what the four palettes define,
/// plus the keys that a source file defines for itself with <c>x:Key</c>.
/// </summary>
[TestClass]
public class KeyExistenceTests
{
    // The legacy WinForms-era colours that only Dark and Classic define (plan, section 2.2). Their names have no prefix, so they are listed.
    private static readonly string[] s_legacyKeys =
    [
        "ActiveControlColor", "ActiveTabTextColor", "BlueBackgroundColor", "BlueHighlightColor", "BlueSelectionColor", "DarkBackgroundColor",
        "DarkBlueBackgroundColor", "DarkBlueBorderColor", "DarkBorderColor", "DarkGreySelectionColor", "DisabledTextColor", "GreyBackgroundColor",
        "GreyHighlightColor", "GreySelectionColor", "HighlightFillColor", "LightBlueBorderColor", "LightBorderColor", "LighterBackgroundColor",
        "LightestBackgroundColor", "LightTextColor", "MediumBackgroundColor"
    ];

    // The palette files define keys and read them for the dock map. They are what the themes are made of, so the scan reads what the themes
    // define at run time instead (PaletteSnapshot), and leaves these files out of both sides of the comparison. Phase 2b replaces them by
    // generated files: list those here then.
    private static readonly string[] s_paletteFiles =
    [
        "DarkUI/DarkUI.WPF/Dictionaries/DarkColors.xaml",
        "DarkUI/DarkUI.WPF/Dictionaries/BlackColors.xaml",
        "DarkUI/DarkUI.WPF/Dictionaries/LightColors.xaml",
        "DarkUI/DarkUI.WPF/ClassicRoomEdit/ClassicColors.xaml"
    ];

    private static readonly Regex s_reference = new(
        @"(?<![\w.])(?:(?:Brush|Color|Opacity|Flag|Metric|DropShadow)_\w+|" + string.Join('|', s_legacyKeys) + @")\b",
        RegexOptions.Compiled);

    private static readonly Regex s_definition = new(@"x:Key\s*=\s*""(?<key>[^""]+)""", RegexOptions.Compiled);

    private const string TextLow = "Brush_Text_Low is defined by no palette (finding D7); the muted text shows at full strength. Phase 1 maps it to Brush_Text_Muted.";
    private const string SlightlyDark = "Brush_BackgroundSlightlyDark is defined by no palette (finding D7); the header band is invisible. Phase 1 maps it to Brush_Background_Alternative.";
    private const string Highlight = "Brush_Highlight is defined by no palette (finding D7); the selected tile has no border. Phase 1 maps it to Brush_FocusHighlight.";
    private const string Accent = "Brush_Accent is defined by no palette (finding D6); the dot or text is invisible. Phase 1 maps it to Brush_Text_Info.";
    private const string Error = "Brush_Error is defined by no palette (finding D6); the error text takes the normal colour. Phase 1 maps it to Brush_Text_Error.";

    private const string DarkUiPhantom =
        "Found by this test, not by the first audit: a key of DarkUI.WPF itself that no palette defines, so the trigger sets nothing. Fixing it changes a DarkUI "
        + "primitive (the focused border of the ColorPickerButton, the pressed state of a menu scroll button), which is a decision for the owner and a regeneration "
        + "of the pixel goldens on purpose, so it is not part of phase 1.";

    private const string LegacyReader =
        "Reads a legacy WinForms-era colour that only Dark and Classic define (finding D18), so Black and Light use the hard-coded fallback. Phase 1 moves the reader to a token.";

    /// <summary>
    /// The references to keys that exist on no theme or not on every theme, and are not defined by an <c>x:Key</c> of the product, as they are
    /// today: <c>path|key</c> with the number of places in that file. The list may only shrink: a reference that is fixed must leave it, and
    /// a new one fails the test. Every entry names what fixes it.
    /// </summary>
    private static readonly Dictionary<string, (int Count, string Cause)> AllowedPhantoms = new(StringComparer.Ordinal)
    {
        ["DarkUI/DarkUI.WPF/ClassicRoomEdit/ColorPickerButton.xaml|Brush_Border_Focused"] = (1, DarkUiPhantom),
        ["DarkUI/DarkUI.WPF/Styles/ColorPickerButton.xaml|Brush_Border_Focused"] = (1, DarkUiPhantom),
        ["DarkUI/DarkUI.WPF/Styles/Menu.xaml|Brush_Background_Pressed"] = (1, DarkUiPhantom),
        ["DarkUI/DarkUI.WPF/Styles/Menu.xaml|Brush_Border_Focused"] = (1, DarkUiPhantom),
        ["TombEditor/Features/Dialogs/BumpMaps/BumpMapsWindow.xaml|Brush_Text_Low"] = (1, TextLow),
        ["TombEditor/Features/Dialogs/EventSetEditor/NodeEditorView.xaml.cs|DarkBackgroundColor"] = (1, LegacyReader),
        ["TombEditor/Features/Dialogs/ReplaceObject/ReplaceObjectWindow.xaml|Brush_Text_Low"] = (1, TextLow),
        ["TombEditor/Features/Dialogs/TextureRemap/TextureRemapWindow.xaml|Brush_BackgroundSlightlyDark"] = (1, SlightlyDark),
        ["TombEditor/Features/DockableViews/ContentBrowser/ContentBrowserView.xaml|Brush_Highlight"] = (2, Highlight),
        ["TombIDE/TombIDE.ScriptingStudio/Features/FindInFiles/FindInFilesView.xaml|Brush_Accent"] = (1, Accent),
        ["TombIDE/TombIDE.ScriptingStudio/Settings/KeyboardOptionsView.xaml|Brush_Accent"] = (2, Accent),
        ["TombIDE/TombIDE.ScriptingStudio/Settings/ThemeOptionsView.xaml|Brush_Error"] = (1, Error),
        ["TombLib/TombLib.Workbench.Wpf/Options/OptionsWindow.xaml|Brush_Accent"] = (2, Accent),
        ["TombLib/TombLib.Workbench.Wpf/Options/OptionsWindow.xaml|Brush_Error"] = (2, Error),
        ["WadTool/Controls/BezierCurveEditor.cs|DarkGreySelectionColor"] = (1, LegacyReader),
        ["WadTool/Controls/BezierCurveEditor.cs|GreyBackgroundColor"] = (1, LegacyReader),
        ["WadTool/Controls/BezierCurveEditor.cs|GreyHighlightColor"] = (1, LegacyReader),
        ["WadTool/Controls/BezierCurveEditor.cs|LightBorderColor"] = (1, LegacyReader),
        ["WadTool/Controls/BezierCurveEditor.cs|LightestBackgroundColor"] = (1, LegacyReader),
        ["WadTool/Features/Dialogs/AnimationEditor/AnimationEditorWindow.xaml|Brush_BackgroundSlightlyDark"] = (2, SlightlyDark),
        ["WadTool/Features/Dialogs/AnimationEditor/AnimationEditorWindow.xaml|Brush_Text_Low"] = (9, TextLow),
        ["WadTool/Features/Dialogs/MeshEditor/MeshEditorWindow.xaml|Brush_BackgroundSlightlyDark"] = (4, SlightlyDark),
        ["WadTool/Features/Dialogs/MeshEditor/MeshEditorWindow.xaml|Brush_Text_Low"] = (1, TextLow),
        ["WadTool/Features/Dialogs/ReplaceAnimCommands/ReplaceAnimCommandsWindow.xaml|Brush_Text_Low"] = (1, TextLow),
        ["WadTool/Features/Dialogs/SkeletonEditor/SkeletonEditorWindow.xaml|Brush_BackgroundSlightlyDark"] = (1, SlightlyDark)
    };

    [TestMethod]
    public void EveryReferencedKey_ExistsOnEveryTheme_ExceptTheAllowList()
    {
        HashSet<string> everywhere = ReadKeysDefinedOnEveryTheme();
        HashSet<string> defined = ReadKeysDefinedBySources();
        var found = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var lines = new Dictionary<string, List<int>>(StringComparer.Ordinal);

        foreach (SourceFile file in SourceScanner.Files.Where(file => !s_paletteFiles.Contains(file.RelativePath, StringComparer.Ordinal)))
        {
            string code = s_definition.Replace(file.Code, static match => new string(' ', match.Length));

            foreach (Match match in s_reference.Matches(code))
            {
                string key = match.Value;

                if (everywhere.Contains(key) || defined.Contains(key))
                    continue;

                string id = $"{file.RelativePath}|{key}";

                found[id] = found.GetValueOrDefault(id) + 1;

                if (!lines.TryGetValue(id, out List<int>? list))
                    lines[id] = list = [];

                list.Add(file.LineOf(match.Index));
            }
        }

        var problems = new List<string>();

        foreach ((string id, int count) in found)
        {
            if (!AllowedPhantoms.TryGetValue(id, out (int Count, string Cause) allowed))
                problems.Add($"{id} is referenced {count} time(s) (line {string.Join(", ", lines[id])}) but exists on no theme or not on every theme. Use a token that the palettes define, or define the key.");
            else if (allowed.Count != count)
                problems.Add($"{id} is referenced {count} time(s) now and the allow-list says {allowed.Count} (line {string.Join(", ", lines[id])}).");
        }

        foreach (string id in AllowedPhantoms.Keys.Where(id => !found.ContainsKey(id)))
            problems.Add($"{id} is on the allow-list but is no longer a phantom reference: remove it from AllowedPhantoms.");

        Assert.AreEqual(0, problems.Count, "Keys that a theme does not define (the references of a key that is missing resolve to nothing):" + Environment.NewLine + string.Join(Environment.NewLine, problems));
    }

    [TestMethod]
    public void TheScan_FindsTheReferencesItShould()
    {
        // The scan is only as good as its reach: it must see the keys that the product uses most, in XAML and in C#, and it must see the sites
        // of the allow-list. A scan that read no files would pass the test above.
        string[] all = [.. SourceScanner.Files.SelectMany(static file => s_reference.Matches(file.Code).Select(match => match.Value))];

        Assert.IsTrue(SourceScanner.Files.Count(static file => file.IsXaml) > 100, "The scan reads too few XAML files.");
        Assert.IsTrue(all.Count(static key => key == "Brush_Text") > 100, "The scan finds too few references to Brush_Text.");
        Assert.IsTrue(all.Contains("Opacity_DisabledContent"));
        Assert.IsTrue(SourceScanner.Files.Any(static file => !file.IsXaml && s_reference.IsMatch(file.Code)), "The scan finds no key in C#.");

        foreach (string id in AllowedPhantoms.Keys)
            Assert.IsTrue(SourceScanner.Files.Any(file => file.RelativePath == id[..id.IndexOf('|')]), $"The allow-list names a file that the scan does not read: {id}");
    }

    [TestMethod]
    public void ThePalettes_DefineTheSameKeys_SoAKeyIsEitherOnEveryThemeOrNone()
    {
        // The legacy colours are the one known exception: Black and Light lack them (plan, section 2.2). They are deleted in phase 2a.
        HashSet<string> union = ReadKeysDefinedOnAnyTheme();
        HashSet<string> everywhere = ReadKeysDefinedOnEveryTheme();
        string[] partial = [.. union.Except(everywhere).Except(s_legacyKeys).Where(static key => !key.StartsWith("Color_TitleBar", StringComparison.Ordinal)).Order(StringComparer.Ordinal)];

        Assert.AreEqual(0, partial.Length, "Keys that some themes define and others do not: " + string.Join(", ", partial));
    }

    private static HashSet<string> ReadKeysDefinedOnEveryTheme()
    {
        HashSet<string>? keys = null;

        foreach (Theme theme in DarkUiTestHost.Themes)
        {
            HashSet<string> own = [];

            DarkUiTestHost.WithTheme(theme, () => own = [.. PaletteSnapshot.Capture().Keys.Where(static key => !key.StartsWith('['))]);

            keys = keys is null ? own : [.. keys.Intersect(own)];
        }

        return keys!;
    }

    private static HashSet<string> ReadKeysDefinedOnAnyTheme()
    {
        HashSet<string> keys = [];

        foreach (Theme theme in DarkUiTestHost.Themes)
            DarkUiTestHost.WithTheme(theme, () => keys.UnionWith(PaletteSnapshot.Capture().Keys.Where(static key => !key.StartsWith('['))));

        return keys;
    }

    // A key that a source file defines with x:Key (a window that overrides Brush_Selection, a brush of its own) exists for the references of the
    // product, so it is not a phantom. The palette files are left out: what a theme defines is read from the theme itself.
    private static HashSet<string> ReadKeysDefinedBySources()
        => [.. SourceScanner.Files
            .Where(file => file.IsXaml && !s_paletteFiles.Contains(file.RelativePath, StringComparer.Ordinal))
            .SelectMany(static file => s_definition.Matches(file.Code).Select(static match => match.Groups["key"].Value))];
}
