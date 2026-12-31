using TombLib.Extensions;
using TombLib.Workbench.Wpf.Extensions;

namespace TombLib.Workbench.Tests.Extensions;

/// <summary>
/// The list of check boxes of an extension: what it asks the extension for, what it keeps, and what the search and its buttons do.
/// </summary>
[TestClass]
public sealed class CheckListOptionRowTests
{
    [TestMethod]
    public void TheEntriesAreAskedForEachTime_AndTheChoicesOfTheOnesThatAreAwayStay()
    {
        CheckListEntry[] entries = [new("doors", "Doors"), new("traps", "Traps") { IsChecked = false }];
        CheckListOptionRow row = Create(() => entries);

        row.Value = Value(("doors", false), ("gone", true));
        Assert.AreEqual(0, row.Entries.Count, "The extension is asked when the page opens.");
        Assert.AreEqual(Value(("doors", false), ("gone", true)), row.Value);

        row.LoadEntries();
        CollectionAssert.AreEqual(new[] { false, false }, row.Entries.Select(static entry => entry.IsChecked).ToArray());

        row.Entries[0].IsChecked = true;
        row.Entries[1].IsChecked = true;
        Assert.AreEqual(Value(("traps", true), ("gone", true)), row.Value, "An entry with its default is not in the value.");

        entries = [new("traps", "Traps") { IsChecked = false }, new("traps", "Traps again"), new("lights", "Lights")];
        row.LoadEntries();
        CollectionAssert.AreEqual(new[] { ("Traps", true), ("Lights", true) }, row.Entries.Select(static entry => (entry.Entry.Title, entry.IsChecked)).ToArray());

        row.Value = CheckListValue.Default;
        CollectionAssert.AreEqual(new[] { false, true }, row.Entries.Select(static entry => entry.IsChecked).ToArray());
        Assert.AreEqual(CheckListValue.Default, row.Value);
    }

    [TestMethod]
    public void TheSearchLeavesTheMatches_AndTheButtonsCheckOnlyThose()
    {
        CheckListOptionRow row = Create(static () => [.. Enumerable.Range(1, CheckListOptionRow.SearchableCount).Select(static i => new CheckListEntry("room" + i, "Room " + i))]);

        row.LoadEntries();
        Assert.IsTrue(row.HasSearch);

        row.SearchText = " room 1";
        CollectionAssert.AreEqual(new[] { "room1", "room10", "room11", "room12", "room13", "room14", "room15" }, row.ShownEntries.Select(static entry => entry.Entry.Name).ToArray());

        row.SelectNoneCommand.Execute(null);
        Assert.AreEqual(7, ((CheckListValue)row.Value).Changed.Count);

        row.SearchText = "door";
        Assert.IsTrue(row.IsNothingShown);

        row.SearchText = string.Empty;
        Assert.AreEqual(CheckListOptionRow.SearchableCount, row.ShownEntries.Count);

        row.SelectAllCommand.Execute(null);
        Assert.AreEqual(CheckListValue.Default, row.Value);
    }

    [TestMethod]
    public void AFailureOfTheExtension_IsShownInPlaceOfTheEntries_AndKeepsTheValue()
    {
        bool fails = true;
        CheckListOptionRow row = Create(() => fails ? throw new InvalidOperationException("No level.") : [new CheckListEntry("doors", "Doors")]);

        row.Value = Value(("doors", false));
        row.LoadEntries();

        Assert.AreEqual(("No level.", true, false), (row.Problem, row.HasProblem, row.IsNothingShown));
        Assert.AreEqual(Value(("doors", false)), row.Value);

        fails = false;
        row.LoadEntries();

        Assert.IsFalse(row.HasProblem);
        Assert.IsFalse(row.Entries.Single().IsChecked);
    }

    private static CheckListOptionRow Create(Func<IReadOnlyList<CheckListEntry>> getEntries)
        => (CheckListOptionRow)ExtensionOptionRow.Create(new CheckListOption("exported", "Objects to export", getEntries));

    private static CheckListValue Value(params (string Name, bool IsChecked)[] changed)
        => new(changed.ToDictionary(static entry => entry.Name, static entry => entry.IsChecked));
}
