using System.IO;
using Nickelony.CodeKit.LanguageFeatures.Controllers.DocumentSymbols;
using Nickelony.CodeKit.LanguageFeatures.Controllers.Navigation;
using Nickelony.CodeKit.LanguageFeatures.Controllers.WorkspaceSymbols;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.QuickPick;
using Nickelony.Toolkit.QuickPick.Commands;
using Nickelony.Toolkit.QuickPick.Files;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Palette;

namespace TombLib.Workbench.Tests.Palette;

[TestClass]
public class PaletteModesTests
{
    [TestMethod]
    public void NoTwoModesShareAPrefix()
    {
        string[] prefixes = [.. PaletteModes.All.Select(static mode => mode.Prefix)];
        string[] ids = [.. PaletteModes.All.Select(static mode => mode.Id)];
        string[] commandIds = [.. PaletteModes.All.Select(static mode => mode.CommandId)];

        Assert.AreEqual(prefixes.Length, prefixes.Distinct(StringComparer.Ordinal).Count(), "Two modes share a prefix: " + string.Join(" | ", prefixes));
        Assert.AreEqual(ids.Length, ids.Distinct(StringComparer.Ordinal).Count(), "Two modes share an id.");
        Assert.AreEqual(commandIds.Length, commandIds.Distinct(StringComparer.Ordinal).Count(), "Two modes share a command id.");
    }

    [TestMethod]
    public void TheTableNamesTheT47dPrefixes()
    {
        var expected = new Dictionary<string, string>
        {
            ["files"] = "",
            ["commands"] = ">",
            ["documentSymbols"] = "@",
            ["documentSymbolsByKind"] = "@:",
            ["line"] = ":",
            ["workspaceSymbols"] = "#",
            ["openEditors"] = "edt ",
            ["scriptCatalog"] = "%",
            ["tabSize"] = "tab ",
            ["modes"] = "?"
        };

        CollectionAssert.AreEquivalent(expected.Keys.ToArray(), PaletteModes.All.Select(static mode => mode.Id).ToArray());

        foreach ((string id, string prefix) in expected)
            Assert.AreEqual(prefix, PaletteModes.Find(id)?.Prefix, $"The prefix of '{id}'.");
    }

    [TestMethod]
    public void OnlyTheListOfModesIsReservedAndTakesTheQuestionMark()
    {
        PaletteMode[] reserved = [.. PaletteModes.All.Where(static mode => mode.IsReserved)];

        CollectionAssert.AreEqual(new[] { PaletteModes.Modes }, reserved);
        Assert.AreEqual("?", PaletteModes.Modes.Prefix);

        foreach (PaletteMode mode in PaletteModes.All.Where(static mode => !mode.IsReserved))
            Assert.IsFalse(mode.Prefix.StartsWith('?'), $"{mode.Id} must not start with the prefix that the library reserves.");

        Assert.AreEqual("#", PaletteModes.WorkspaceSymbols.Prefix, "The workspace symbols keep the prefix CodeKit fixes.");
        Assert.AreEqual("%", PaletteModes.ScriptCatalog.Prefix, "The Script Catalog takes neither '#' nor '?'.");
    }

    [TestMethod]
    public void AModeThatStartsWithAnotherIsDeliberate()
    {
        // The longest prefix wins in the library, so "@:" beats "@". The empty prefix is the default mode, not a match.
        (string Shorter, string Longer)[] pairs =
        [
            .. from first in PaletteModes.All
               from second in PaletteModes.All
               where first.Prefix.Length > 0 && first != second && second.Prefix.StartsWith(first.Prefix, StringComparison.Ordinal)
               select (first.Prefix, second.Prefix)
        ];

        CollectionAssert.AreEqual(new[] { ("@", "@:") }, pairs);
    }

    [TestMethod]
    public void EveryCommandIdIsValidAndInThePaletteArea()
    {
        foreach (PaletteMode mode in PaletteModes.All)
        {
            Assert.IsTrue(CommandDescriptor.IsValidId(mode.CommandId), mode.CommandId);
            StringAssert.StartsWith(mode.CommandId, "palette.");
        }
    }

    [TestMethod]
    public void TheLibraryProvidersReportThePrefixesOfTheTable()
    {
        // Drift guard: the host hands the controller the prefix of the table, so a library that moves one of its prefixes must be noticed.
        using var host = new CommandHost();

        Assert.AreEqual(PaletteModes.Commands.Prefix, new CommandQuickPickProvider(host.Runner).Prefix);
        Assert.AreEqual(PaletteModes.OpenEditors.Prefix, new OpenEditorsQuickPickProvider(() => [], _ => { }, new Nickelony.Toolkit.LocalPaths.DocumentIdentityPolicy()).Prefix);
        Assert.AreEqual(PaletteModes.Line.Prefix, new GoToLineQuickPickProvider(static () => null).Prefix);
        Assert.AreEqual(PaletteModes.DocumentSymbols.Prefix, new DocumentSymbolQuickPickProvider(static () => null).Prefix);
        Assert.AreEqual(PaletteModes.DocumentSymbolsByKind.Prefix, new DocumentSymbolQuickPickProvider(static () => null, new DocumentSymbolQuickPickOptions { GroupByKind = true }).Prefix);
        Assert.AreEqual(
            PaletteModes.WorkspaceSymbols.Prefix,
            new WorkspaceSymbolQuickPickProvider(static () => [], static (_, _) => Task.CompletedTask, new Nickelony.Toolkit.LocalPaths.DocumentIdentityPolicy()).Prefix);
        Assert.AreEqual(
            PaletteModes.Files.Prefix,
            new FileQuickPickProvider([Path.GetTempPath()], new Nickelony.Toolkit.LocalPaths.DocumentIdentityPolicy().DefaultPathComparison, static (_, _) => Task.CompletedTask).Prefix);
    }
}
