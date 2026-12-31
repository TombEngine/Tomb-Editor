using System.Numerics;
using System.Windows.Media;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.WPF.Services.Abstract;
using TombLib.Workbench.Wpf.Extensions;

namespace TombLib.Workbench.Tests.Extensions;

/// <summary>
/// The options of the extensions on their page: one group for each extension, and the values that the rows show and store.
/// </summary>
[TestClass]
public sealed class ExtensionOptionsViewModelTests
{
    private static readonly SwitchOption s_switch = new("switch", "Switch");
    private static readonly NumberOption s_number = new("number", "Number", Default: 1, Minimum: 0, Maximum: 10);
    private static readonly TextOption s_text = new("text", "Text");
    private static readonly CheckListOption s_list = new("list", "List", [new CheckListEntry("a", "A"), new CheckListEntry("b", "B")]);

    [TestMethod]
    public void EachExtensionWithOptionsHasAGroup_WhoseRowsShowAndStoreTheValues()
    {
        var options = new ExtensionOptionsViewModel(
        [
            Extension("A"),
            Extension("B",
                new SwitchOption("switch", "Switch"),
                new NumberOption("number", "Number", Default: 5, Minimum: 1, Maximum: 9) { Unit = "seconds" },
                new TextOption("text", "Text", "Default"),
                new ChoiceOption("choice", "Choice", "a", [new("a", "First"), new("b", "Second")]))
        ]);

        ExtensionOptionGroup group = options.Groups.Single();
        var isOn = (SwitchOptionRow)group.Rows[0];
        var number = (NumberOptionRow)group.Rows[1];
        var text = (TextOptionRow)group.Rows[2];
        var choice = (ChoiceOptionRow)group.Rows[3];

        options.Show(new Dictionary<string, string> { ["Test.B/number"] = "7" });

        Assert.AreEqual("B", group.Extension.Manifest.Name);
        Assert.AreEqual((false, 7.0, "Default", "First"), (isOn.IsOn, number.Number, text.Text, choice.Selected.Title));

        isOn.IsOn = true;
        number.Number = 5.0;
        choice.Selected = choice.Choices[1];

        CollectionAssert.AreEquivalent(
            new Dictionary<string, string> { ["Test.B/switch"] = "True", ["Test.B/choice"] = "b", ["Test.Other/text"] = "Kept" },
            options.Collect(new Dictionary<string, string> { ["Test.B/number"] = "7", ["Test.Other/text"] = "Kept" }).ToDictionary());

        options.Show(new Dictionary<string, string>());
        Assert.AreEqual("Second", choice.Selected.Title, "The user has not stored it yet.");

        options.Show(new Dictionary<string, string> { ["Test.B/choice"] = "b" });
        options.Show(new Dictionary<string, string>());
        Assert.AreEqual("First", choice.Selected.Title, "Without stored values the rows show the defaults.");
    }

    [TestMethod]
    public void NewValuesAreShown_AndTheChangesOfTheUserStay()
    {
        ExtensionOptionsViewModel page = CreatePage();
        page.Show(Store((s_switch, true), (s_text, "Old")));
        CollectionAssert.AreEqual(new object[] { true, 1.0, "Old", CheckListValue.Default }, GetValues(page));

        page.Groups[0].Rows[2].Value = "Mine";

        IReadOnlyDictionary<string, string> stored = Store((s_number, 5.0), (s_text, "New"));
        page.Show(stored);

        CollectionAssert.AreEqual(new object[] { false, 5.0, "Mine", CheckListValue.Default }, GetValues(page));
        CollectionAssert.AreEqual(new[] { "text" }, page.GetChanges().Select(static item => item.Option.Name).ToArray());

        // The extension sets a value after the page showed the values and before the user stores them.
        CollectionAssert.AreEquivalent(Store((s_number, 7.0), (s_text, "Mine")).ToDictionary(), page.Collect(Store((s_number, 7.0), (s_text, "New"))).ToDictionary());

        page.Show(Store((s_text, "Mine")));
        Assert.AreEqual(0, page.GetChanges().Count, "The user has stored it.");
        page.Show(Store((s_text, "Newer")));
        Assert.AreEqual("Newer", page.Groups[0].Rows[2].Value);
    }

    [TestMethod]
    public void TheDefaults_CountWhenTheyAreStored()
    {
        ExtensionOptionsViewModel page = CreatePage();
        IReadOnlyDictionary<string, string> stored = Store((s_switch, true), (s_number, 5.0));
        page.Show(stored);

        page.ShowDefaults();
        page.Show(stored);

        CollectionAssert.AreEqual(new object[] { false, 1.0, string.Empty, CheckListValue.Default }, GetValues(page));
        Assert.AreEqual(0, page.Collect(stored).Count);
    }

    [TestMethod]
    public void AListThatSaysTheSameInAnotherWay_IsNoChangeOfTheUser()
    {
        ExtensionOptionsViewModel page = CreatePage();
        page.Show(Store((s_list, new CheckListValue(new Dictionary<string, bool> { ["a"] = true, ["b"] = false }))));

        page.LoadEntries();
        Assert.AreEqual(0, page.GetChanges().Count, "The first one is checked by default.");

        page.Show(Store((s_list, new CheckListValue(new Dictionary<string, bool> { ["a"] = false }))));
        CollectionAssert.AreEqual(new[] { false, true }, ((CheckListOptionRow)page.Groups[0].Rows[3]).Entries.Select(static row => row.IsChecked).ToArray());
    }

    [TestMethod]
    public void AnOptionIsGrayWhileItsSwitchIsOff_OrGrayItself()
    {
        var afterSave = new SwitchOption("afterSave", "Export after each save");
        var compress = new SwitchOption("compress", "Compress the files", Default: true) { EnabledBy = afterSave };
        var form = new ExtensionOptionForm([afterSave, compress, new NumberOption("level", "Level", 5, 1, 9) { EnabledBy = compress }]);
        var heard = new List<bool>();

        form.Rows[2].PropertyChanged += (sender, e) =>
        {
            if (e.PropertyName == nameof(ExtensionOptionRow.IsEnabled))
                heard.Add(((ExtensionOptionRow)sender!).IsEnabled);
        };

        CollectionAssert.AreEqual(new[] { true, false, false }, form.Rows.Select(static row => row.IsEnabled).ToArray());

        ((SwitchOptionRow)form.Rows[0]).IsOn = true;
        CollectionAssert.AreEqual(new[] { true, true, true }, form.Rows.Select(static row => row.IsEnabled).ToArray());

        ((SwitchOptionRow)form.Rows[1]).IsOn = false;
        CollectionAssert.AreEqual(new[] { true, false }, heard, "The view hears of the switch of the switch too.");
        Assert.AreEqual(5.0, form.Rows[2].Value, "A gray option keeps its value.");
    }

    [TestMethod]
    public void AnOptionThatASwitchReplaces_IsGrayWhileTheSwitchIsOn()
    {
        var hasFolder = new SwitchOption("hasFolder", "Export", Default: true);
        var isLevelFolder = new SwitchOption("isLevelFolder", "Use the folder of the level", Default: true) { EnabledBy = hasFolder };
        var form = new ExtensionOptionForm([hasFolder, isLevelFolder, new TextOption("folder", "Folder", "C:") { DisabledBy = isLevelFolder }]);
        ExtensionOptionRow folder = form.Rows[2];

        Assert.AreEqual((false, true), (folder.IsEnabled, folder.HasSwitch));
        ((SwitchOptionRow)form.Rows[1]).IsOn = false;
        Assert.IsTrue(folder.IsEnabled);
        ((SwitchOptionRow)form.Rows[0]).IsOn = false;
        Assert.AreEqual((false, "C:"), (folder.IsEnabled, folder.Value), "The switch has no effect itself.");
    }

    [TestMethod]
    public void TheOptionsOfASectionAreTogether_WhereItsFirstOneIs()
    {
        var form = new ExtensionOptionForm(
        [
            new TextOption("a", "A"),
            new TextOption("b", "B") { Section = new("Advanced") },
            new TextOption("c", "C"),
            new TextOption("d", "D"),
            new TextOption("e", "E") { Section = new("Advanced") },
            new TextOption("f", "F") { Section = new("Files") { IsFolded = false } }
        ]);

        CollectionAssert.AreEqual(
            new[] { (string.Empty, "A", true), ("Advanced", "BE", false), (string.Empty, "CD", true), ("Files", "F", true) },
            form.Sections.Select(static section => (section.Title, string.Concat(section.Rows.Select(static row => row.Title)), section.IsOpen)).ToArray());
    }

    [TestMethod]
    public void RadioButtonsAndAList_AreTheSameValue()
    {
        var choice = new ChoiceOption("existing", "When the file exists", "ask", [new("ask", "Ask"), new("keep", "Keep it"), new("replace", "Replace it")]) { Style = ChoiceStyle.Buttons };
        var row = (ChoiceButtonsRow)ExtensionOptionRow.Create(choice);
        var heard = new HashSet<ChoiceButton>();

        foreach (ChoiceButton button in row.Buttons)
            button.PropertyChanged += (sender, _) => heard.Add((ChoiceButton)sender!);

        row.Value = "replace";
        CollectionAssert.AreEqual(new[] { false, false, true }, row.Buttons.Select(static button => button.IsSelected).ToArray());
        CollectionAssert.IsSubsetOf(new[] { row.Buttons[0], row.Buttons[2] }, heard.ToArray());

        // A radio button that loses its mark tells that before the other one gets it.
        row.Buttons[2].IsSelected = false;
        Assert.AreEqual("replace", row.Value);

        row.Buttons[1].IsSelected = true;
        Assert.AreEqual("keep", row.Value);
    }

    [TestMethod]
    public void AnOptionThatIsNotOnThePage_HasNoRow_AndItsValueStays()
    {
        SwitchOption hidden = s_switch with { IsOnPage = false };
        ExtensionOptionGroup group = new ExtensionOptionsViewModel([Extension("A", hidden, s_text), Extension("B", hidden)]).Groups.Single();
        Assert.AreEqual("text", group.Rows.Single().Option.Name, "The other extension has no group.");

        ExtensionOptionsViewModel page = new([Extension("A", hidden, s_text)]);
        IReadOnlyDictionary<string, string> stored = Store((hidden, true));
        page.Show(stored);
        page.ShowDefaults();

        CollectionAssert.AreEquivalent(stored.ToDictionary(), page.Collect(stored).ToDictionary());
    }

    [TestMethod]
    public void AColorIsPickedInTheColorPickerOfTheProgram()
    {
        var option = new ColorOption("color", "Color", new Vector3(1.0f, 0.0f, 0.0f));
        var picker = new Picker();
        var page = new ExtensionOptionsViewModel([Extension("A", option)], picker);
        var row = (ColorOptionRow)page.Groups[0].Rows[0];

        page.Show(new Dictionary<string, string>());
        row.PickCommand.Execute(null);
        Assert.AreEqual((option.Default, 0), (row.Color, page.GetChanges().Count), "The user cancelled it.");

        picker.Answer = new Vector3(0.0f, 1.0f, 0.0f);
        row.PickCommand.Execute(null);

        Assert.AreEqual(Color.FromRgb(0, 255, 0), row.Shown);
        Assert.AreEqual("#00FF00", page.Collect(new Dictionary<string, string>())["Test.A/color"]);
        CollectionAssert.AreEqual(new[] { option.Default, option.Default }, picker.Begun, "It begins with the color that the page shows.");
    }

    private static ExtensionOptionsViewModel CreatePage()
        => new([Extension("A", s_switch, s_number, s_text, s_list)]);

    private static object[] GetValues(ExtensionOptionsViewModel page)
        => [.. page.Groups[0].Rows.Select(static row => row.Value)];

    private static IReadOnlyDictionary<string, string> Store(params (ExtensionOption Option, object Value)[] values)
        => ExtensionOptionValues.Write(new Dictionary<string, string>(), values.Select(static item => ("Test.A", item.Option, item.Value)));

    private static RunningExtension Extension(string name, params ExtensionOption[] options)
        => new(new("Test." + name, name, "1.0", "Someone", string.Empty, name + ".dll"), string.Empty, [], options);

    private sealed class Picker : IColorPickerService
    {
        public Vector3? Answer { get; set; }

        public List<Vector3> Begun { get; } = [];

        public Vector3? PickColor(Vector3 initialColor, Action<Vector3>? onColorChanged = null)
        {
            Begun.Add(initialColor);

            return Answer;
        }
    }
}
