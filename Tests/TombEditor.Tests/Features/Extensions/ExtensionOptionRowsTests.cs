using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Features.Dialogs.Options;
using TombEditor.Features.Extensions;

namespace TombEditor.Tests.Features.Extensions;

/// <summary>
/// The options of the extensions in the options window: one group for each extension, and the values that the rows show and store.
/// </summary>
[TestClass]
public sealed class ExtensionOptionRowsTests
{
    [TestMethod]
    public void EachExtensionWithOptionsHasAGroup_WhoseRowsShowAndStoreTheValues()
    {
        var rows = new ExtensionOptionRows(
        [
            Extension("A"),
            Extension("B",
                new SwitchOption("switch", "Switch"),
                new NumberOption("number", "Number", Default: 5, Minimum: 1, Maximum: 9) { Unit = "seconds" },
                new TextOption("text", "Text", "Default"),
                new ChoiceOption("choice", "Choice", "a", [new("a", "First"), new("b", "Second")]))
        ]);

        OptionGroup group = rows.Groups.Single();
        rows.Show(new Dictionary<string, string> { ["Test.B/number"] = "7" });

        Assert.AreEqual("B", group.Header);
        CollectionAssert.AreEqual(new[] { OptionKind.Bool, OptionKind.Number, OptionKind.Text, OptionKind.Combo }, group.Items.Select(static item => item.Kind).ToArray());
        CollectionAssert.AreEqual(new object[] { false, 7.0, "Default" }, group.Items.Take(3).Select(static item => item.Value).ToArray());
        Assert.AreEqual("First", group.Items[3].Value?.ToString());

        group.Items[0].Value = true;
        group.Items[1].Value = 5.0;
        group.Items[3].Value = group.Items[3].Items![1];

        CollectionAssert.AreEquivalent(
            new Dictionary<string, string> { ["Test.B/switch"] = "True", ["Test.B/choice"] = "b", ["Test.Other/text"] = "Kept" },
            rows.Collect(new Dictionary<string, string> { ["Test.B/number"] = "7", ["Test.Other/text"] = "Kept" }).ToDictionary());

        rows.Show(new Dictionary<string, string>());

        Assert.AreEqual("First", group.Items[3].Value?.ToString(), "Without stored values the rows show the defaults.");
    }

    private static RunningExtension Extension(string name, params ExtensionOption[] options)
        => new(new("Test." + name, name, "1.0", "Someone", string.Empty, name + ".dll"), string.Empty, [], options);
}
