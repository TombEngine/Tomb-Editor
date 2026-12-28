using System.IO;
using System.Text;
using System.Xml.Linq;
using TombEditor.Settings;
using TombEditor.Tests.Settings.Infrastructure;
using TombLib.Workbench.Settings;

namespace TombEditor.Tests.Settings;

/// <summary>
/// The reader of the old XML configuration against the serializer that wrote and read it in the earlier versions: for a file that the serializer reads, the reader
/// gives each setting the value that the configuration object of the earlier versions held.
/// </summary>
[TestClass]
public sealed class LegacyConfigurationReaderTests
{
    private static readonly ConfigurationShapeReader s_reader = new(typeof(LegacyConfigurationShape));

    [TestMethod]
    public void AFileWithEverySettingChanged_ReadsAsTheEarlierVersionsReadIt()
    {
        string file = SettingsFolder.Fixture("AllChanged.xml");
        LegacyConfigurationContent content = LegacyConfigurationReader.ReadFile(file) ?? throw new AssertFailedException("The file is read.");
        Dictionary<SettingDescriptor, object?> read = content.Values.ToDictionary(static value => value.Descriptor, static value => value.Value);

        Assert.AreEqual(0, content.Problems.Count, string.Join("; ", content.Problems));

        foreach ((SettingDescriptor descriptor, object? expected) in s_reader.Capture(SettingsFolder.Deserialize(file)))
        {
            Assert.IsTrue(read.TryGetValue(descriptor, out object? value), descriptor.Id + " is read.");
            Assert.IsTrue(SettingValueComparer.AreEqual(expected, value), descriptor.Id);
            Assert.IsFalse(SettingValueComparer.AreEqual(descriptor.DefaultValue, value), descriptor.Id + " is changed in the fixture, so the test sees its import.");
        }
    }

    [TestMethod]
    public void EveryElementOfTheFixture_IsASettingOrOneThatIsLeftOutOnPurpose()
    {
        XDocument document = XDocument.Load(SettingsFolder.Fixture("AllChanged.xml"));
        string[] leftOut = ["UI_Hotkeys", "ColorDialog_Position", "GeometryIO_LastUsedAnimationPresetName"];
        string[] structured = ["UI_ColorTheme", "UI_ColorScheme", "UI_ToolbarButtons", "UI_LastGeometryTool", "UI_LastTexturingTool", "UI_LastObjectPlacementTool", "Window_Layout", "Window_CustomLayouts"];

        foreach (XElement element in document.Root!.Elements())
        {
            string name = element.Name.LocalName;
            bool known = LegacyConfigurationMap.Find(name) is not null || leftOut.Contains(name) || structured.Contains(name) || name.StartsWith("Window_Form", StringComparison.Ordinal);

            Assert.IsTrue(known, name + " is read or left out on purpose.");
        }
    }

    [TestMethod]
    public void AFileOfTheOldDefaults_ReadsAsTheDefaults_ButForTheSlowerFlightAndTheToolbar_TheSeparatorOfOneSpaceIncluded()
    {
        string file = SettingsFolder.Fixture("Defaults.xml");
        LegacyConfigurationContent content = LegacyConfigurationReader.ReadFile(file) ?? throw new AssertFailedException("The file is read.");
        Dictionary<SettingDescriptor, object?> read = content.Values.ToDictionary(static value => value.Descriptor, static value => value.Value);

        Assert.AreEqual(0, content.Problems.Count, string.Join("; ", content.Problems));

        foreach ((SettingDescriptor descriptor, object? expected) in s_reader.Capture(SettingsFolder.Deserialize(file)))
        {
            if (read.TryGetValue(descriptor, out object? value))
                Assert.IsTrue(SettingValueComparer.AreEqual(expected, value), descriptor.Id);
        }

        // The default separator is one space, which the serializer writes as an element of white space; the earlier versions read it back as the space.
        SettingDescriptor[] changed = [.. content.Values.Where(static value => !SettingValueComparer.AreEqual(value.Descriptor.DefaultValue, value.Value)).Select(static value => value.Descriptor)];

        CollectionAssert.AreEquivalent(new SettingDescriptor[] { ViewportSettings.FlyModeMoveSpeed, UiStateSettings.ToolbarButtons }, changed, "Changed: " + string.Join(", ", changed.Select(static descriptor => descriptor.Id)));
        Assert.AreEqual(5, read[ViewportSettings.FlyModeMoveSpeed], "The default is faster now, and an old file keeps the speed that it holds.");
        CollectionAssert.DoesNotContain(((IEnumerable<string>)read[UiStateSettings.ToolbarButtons]!).ToArray(), "AnimateTextures", "An old file keeps its own buttons.");
        CollectionAssert.IsSubsetOf(new[] { "DrawExtraBlendingModes", "BilinearFilter", "DrawStaticTint", "DrawObjects" }, ((IEnumerable<string>)read[UiStateSettings.ToolbarButtons]!).ToArray(), "The buttons do not move into a menu either.");
        Assert.AreEqual(" ", read[GeneralSettings.AutoSaveNameSeparator]);
    }

    [TestMethod]
    public void AnOlderFile_KeepsWhatItHas_AndTheRestIsTheDefault()
    {
        List<(string?, string?)> themes = [];
        string? Resolve(string? colorTheme, string? brightness)
        {
            themes.Add((colorTheme, brightness));

            return "darkui.black";
        }

        LegacyConfigurationContent content = LegacyConfigurationReader.ReadFile(SettingsFolder.Fixture("Older.xml"), Resolve) ?? throw new AssertFailedException("The file is read.");
        Dictionary<SettingDescriptor, object?> read = content.Values.ToDictionary(static value => value.Descriptor, static value => value.Value);

        Assert.AreEqual(0, content.Problems.Count, string.Join("; ", content.Problems));
        CollectionAssert.AreEqual(new[] { ((string?)null, (string?)"60") }, themes, "The brightness of the earlier versions goes through the resolver.");
        Assert.AreEqual("darkui.black", read[ThemeSettings.ColorTheme]);
        Assert.AreEqual("Info", read[GeneralSettings.LogMinimumLevel]);
        Assert.AreEqual(50, read[GeneralSettings.UndoDepth]);
        Assert.IsFalse(read.ContainsKey(GeneralSettings.LogArchiveCount), "The 0 that the earlier versions wrote by default is no choice of the user.");
        Assert.AreEqual(true, read[ViewportSettings.ShowFps]);
        Assert.AreEqual(70.0f, read[ViewportSettings.FieldOfView]);
        Assert.IsFalse(read.ContainsKey(GeneralSettings.StepHeight), "A setting that the file does not have keeps its default.");
        Assert.AreEqual("#00FF00", read[ThemeSettings.Selection]);
        Assert.AreEqual(ThemeSettings.Floor.Default, read[ThemeSettings.Floor], "A color that the file does not have is the default, as the old program made it.");

        var layout = (LayoutState)read[UiStateSettings.CurrentLayout]!;
        Assert.AreEqual(LayoutState.Default with { Name = "Default", ToolboxPosition = new PixelPoint(20, 30) }, layout, "The WinForms docking state is left out; the missing parts are the defaults.");

        var placements = (IReadOnlyDictionary<string, WindowPlacement>)read[UiStateSettings.WindowPlacements]!;
        Assert.AreEqual(new WindowPlacement(-8, -8, 1936, 1056, true), placements[UiStateSettings.MainWindow]);
        Assert.AreEqual(UiStateSettings.WindowPlacements.Default["Search"], placements["Search"]);
    }

    [TestMethod]
    public void AMalformedValue_IsLeftOutWithAProblem_AndTheOtherValuesAreRead()
    {
        LegacyConfigurationContent content = LegacyConfigurationReader.ReadFile(SettingsFolder.Fixture("Malformed.xml")) ?? throw new AssertFailedException("The file is read.");
        Dictionary<SettingDescriptor, object?> read = content.Values.ToDictionary(static value => value.Descriptor, static value => value.Value);
        string problems = string.Join("\n", content.Problems);

        foreach (string name in new[] { "Log_MinLevel", "Editor_UndoDepth", "Editor_ReloadFilesAutomaticallyWhenChanged", "Editor_DefaultProjectGameVersion", "Editor_StepHeight",
                     "Rendering3D_FieldOfView", "Rendering3D_FontName", "UI_ColorScheme/ColorSelection", "UI_LastGeometryTool", "Window_FormMain_Size", "Window_FormSearch_Maximized", "Window_Layout" })
            Assert.IsTrue(content.Problems.Any(problem => problem.StartsWith(name + ":", StringComparison.Ordinal)), name + " is reported:\n" + problems);

        Assert.AreEqual(12, content.Problems.Count, problems);

        foreach (SettingDescriptor descriptor in new SettingDescriptor[] { GeneralSettings.LogMinimumLevel, GeneralSettings.UndoDepth, GeneralSettings.ReloadFilesAutomaticallyWhenChanged,
                     GeneralSettings.DefaultGameVersion, GeneralSettings.StepHeight, ViewportSettings.FieldOfView, ViewportSettings.FontName, ThemeSettings.Selection, UiStateSettings.LastGeometryTool, UiStateSettings.CurrentLayout })
            Assert.IsFalse(read.ContainsKey(descriptor), descriptor.Id + " keeps its default.");

        Assert.AreEqual(true, read[GeneralSettings.OpenLastProjectOnStartup], "1 is true in XML.");
        Assert.AreEqual(12, read[GeneralSettings.DefaultNewRoomSize], "The white space around a number is allowed.");
        Assert.AreEqual(2.5f, read[ViewportSettings.LineWidth]);
        Assert.AreEqual(" ", read[GeneralSettings.AutoSaveNameSeparator], "A text of white space is that text, as the earlier versions read it.");
        Assert.AreEqual(ThemeSettings.Portal.Default, read[ThemeSettings.Portal], "A color with no alpha is the default.");
        Assert.AreEqual("#336699", read[ThemeSettings.Floor]);
        Assert.IsFalse(read.ContainsKey(UiStateSettings.GeometryImportPreset), "A nil element is no value.");

        var placements = (IReadOnlyDictionary<string, WindowPlacement>)read[UiStateSettings.WindowPlacements]!;
        Assert.AreEqual(UiStateSettings.WindowPlacements.Default[UiStateSettings.MainWindow] with { X = 40, Y = 0 }, placements[UiStateSettings.MainWindow], "A position with no Y is at Y zero.");
        Assert.AreEqual(UiStateSettings.WindowPlacements.Default["Search"], placements["Search"]);
    }

    [TestMethod]
    public void AFileThatIsNotTheConfiguration_IsNotRead()
    {
        Assert.IsNull(LegacyConfigurationReader.ReadFile(SettingsFolder.Fixture("NotXml.xml")));
        Assert.IsNull(LegacyConfigurationReader.Read(XDocument.Parse("<Settings><Editor_UndoDepth>5</Editor_UndoDepth></Settings>")), "Another root is another file.");
    }

    [TestMethod]
    public void AFileWithAByteOrderMark_IsRead()
    {
        string file = Path.Combine(Path.GetTempPath(), "TombEditorSettingsTests-" + Path.GetRandomFileName() + ".xml");

        try
        {
            File.WriteAllText(file, File.ReadAllText(SettingsFolder.Fixture("Older.xml")), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

            LegacyConfigurationContent? content = LegacyConfigurationReader.ReadFile(file);

            Assert.IsNotNull(content);
            Assert.IsTrue(content.Values.Any(static value => value.Descriptor == GeneralSettings.UndoDepth && Equals(value.Value, 50)));
        }
        finally
        {
            File.Delete(file);
        }
    }

    [TestMethod]
    public void AnElementThatAppearsTwice_CountsWithItsLastValue()
    {
        LegacyConfigurationContent? content = LegacyConfigurationReader.Read(XDocument.Parse("<Configuration><Editor_UndoDepth>5</Editor_UndoDepth><Editor_UndoDepth>7</Editor_UndoDepth></Configuration>"));

        Assert.AreEqual(7, content!.Values.Single(static value => value.Descriptor == GeneralSettings.UndoDepth).Value);
    }

    [TestMethod]
    public void TheEmptyCustomColors_OfANewScheme_AreNoValue()
    {
        LegacyConfigurationContent? content = LegacyConfigurationReader.Read(XDocument.Parse("<Configuration><UI_ColorScheme /></Configuration>"));
        object? customColors = content!.Values.Single(static value => value.Descriptor == UiStateSettings.ColorPickerCustomColors).Value;

        Assert.AreEqual(0, ((IReadOnlyList<string>)customColors!).Count);
    }
}
