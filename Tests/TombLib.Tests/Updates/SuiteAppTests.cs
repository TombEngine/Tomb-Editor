using TombLib.Updates;

namespace TombLib.Test.Updates;

/// <summary>
/// The names that the running tools answer an update under, their taskbar identities and the channel of the install.
/// </summary>
[TestClass]
public class SuiteAppTests
{
    // The longest name that the request to close of the Toolkit accepts.
    private const int MaxCloseNameLength = 24;

    [TestMethod]
    public void EveryInstanceOfATool_AnswersUnderItsOwnName()
    {
        string[] names = [.. SuiteApp.WadTool.GetCloseNames()];

        Assert.AreEqual(SuiteApp.MaxInstances, names.Length);
        Assert.AreEqual("suite-wadtool", names[0]);
        Assert.AreEqual("suite-wadtool-2", names[1]);
        Assert.AreEqual("suite-wadtool-8", names[^1]);
    }

    [TestMethod]
    public void TheNamesOfAllTools_AreDistinctAndShortEnough()
    {
        string[] names = [.. SuiteApp.All.SelectMany(app => app.GetCloseNames())];

        Assert.AreEqual(names.Length, names.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.IsTrue(names.All(name => name.Length <= MaxCloseNameLength), "A name is longer than the Toolkit accepts.");
    }

    [TestMethod]
    public void EveryToolButTheMainOne_HasItsOwnTaskbarIdentity()
    {
        Assert.IsNull(SuiteApp.TombEditor.AppUserModelId, "Tomb Editor keeps the identity that Velopack gives its shortcuts.");

        string?[] identities = [.. SuiteApp.All.Where(app => app != SuiteApp.TombEditor).Select(app => app.AppUserModelId)];

        Assert.IsTrue(identities.All(identity => !string.IsNullOrEmpty(identity)));
        Assert.AreEqual(identities.Length, identities.Distinct().Count());
    }

    [TestMethod]
    public void TheShortcutsOfTheShell_AreTheToolsWithAnIdentity()
    {
        CollectionAssert.AreEquivalent(SuiteApp.All.Where(app => app.AppUserModelId is not null).ToList(), SuiteShellIntegration.ShortcutApps.ToList());
    }

    [TestMethod]
    [DataRow("nightly", SuiteUpdater.NightlyChannel)]
    [DataRow("NIGHTLY", SuiteUpdater.NightlyChannel)]
    [DataRow("stable", SuiteUpdater.StableChannel)]
    [DataRow("win", SuiteUpdater.StableChannel)]
    [DataRow(null, SuiteUpdater.StableChannel)]
    public void TheChannelOfAnInstall_IsNightlyOrStable(string? installed, string expected)
        => Assert.AreEqual(expected, SuiteUpdater.NormalizeChannel(installed));
}
