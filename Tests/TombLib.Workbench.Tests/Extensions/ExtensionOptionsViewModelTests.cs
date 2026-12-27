using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.Workbench.Wpf.Extensions;

namespace TombLib.Workbench.Tests.Extensions;

/// <summary>
/// The options of the extensions on their page: one group for each extension, and the values that the rows show and store.
/// </summary>
[TestClass]
public sealed class ExtensionOptionsViewModelTests
{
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

        Assert.AreEqual("B", group.Title);
        Assert.AreEqual((false, 7.0, "Default", "First"), (isOn.IsOn, number.Number, text.Text, choice.Selected.Title));

        isOn.IsOn = true;
        number.Number = 5.0;
        choice.Selected = choice.Choices[1];

        CollectionAssert.AreEquivalent(
            new Dictionary<string, string> { ["Test.B/switch"] = "True", ["Test.B/choice"] = "b", ["Test.Other/text"] = "Kept" },
            options.Collect(new Dictionary<string, string> { ["Test.B/number"] = "7", ["Test.Other/text"] = "Kept" }).ToDictionary());

        options.Show(new Dictionary<string, string>());

        Assert.AreEqual("First", choice.Selected.Title, "Without stored values the rows show the defaults.");
    }

    private static RunningExtension Extension(string name, params ExtensionOption[] options)
        => new(new("Test." + name, name, "1.0", "Someone", string.Empty, name + ".dll"), string.Empty, [], options);
}
