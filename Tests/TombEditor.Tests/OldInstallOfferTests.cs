#nullable enable

using System.IO;
using TombEditor.Features.Updates;
using TombLib.Updates;
using TombLib.Utils;

namespace TombEditor.Tests;

/// <summary>
/// The offer to remove an old NSIS install, through <see cref="OldInstallActions"/>: it is made only when the settings migration is done for every tool (TombIDE included), because the removal
/// deletes the old <c>Configs</c> folder and with it what was not copied.
/// </summary>
[TestClass]
public class OldInstallOfferTests
{
    private string _scratch = string.Empty;
    private string _old = string.Empty;
    private string _install = string.Empty;
    private string _installRoot = string.Empty;
    private string _userData = string.Empty;
    private string _documents = string.Empty;
    private string? _previousLegacy;

    [TestInitialize]
    public void CreateScratch()
    {
        _scratch = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"OldInstallOffer-{Guid.NewGuid():N}")).FullName;
        _old = Directory.CreateDirectory(Path.Combine(_scratch, "Tomb Editor")).FullName;
        _installRoot = Directory.CreateDirectory(Path.Combine(_scratch, "TombEngine.TombEditor")).FullName;
        _install = Directory.CreateDirectory(Path.Combine(_installRoot, "current")).FullName;
        _userData = Path.Combine(_scratch, "UserData");
        _documents = Directory.CreateDirectory(Path.Combine(_scratch, "Documents")).FullName;

        File.WriteAllText(Path.Combine(_old, "uninstall.exe"), "nsis");
        File.WriteAllText(Path.Combine(_old, "TombEditor.exe"), "old build");
        _ = Directory.CreateDirectory(Path.Combine(_old, "Configs"));
        File.WriteAllText(Path.Combine(_old, "Configs", "TombIDEProjects.xml"), "<ArrayOfString />");
        File.WriteAllText(Path.Combine(_old, "Configs", "TombIDEConfiguration.xml"), "<IDEConfiguration />");

        // The trial run names its own old install, so the test never looks at the one of the machine.
        _previousLegacy = Environment.GetEnvironmentVariable(SuiteDataMigration.LegacyInstallEnvironmentVariable);
        Environment.SetEnvironmentVariable(SuiteDataMigration.LegacyInstallEnvironmentVariable, _old);
    }

    [TestCleanup]
    public void DeleteScratch()
    {
        Environment.SetEnvironmentVariable(SuiteDataMigration.LegacyInstallEnvironmentVariable, _previousLegacy);

        if (Directory.Exists(_scratch))
            Directory.Delete(_scratch, recursive: true);
    }

    private OldInstallRemoval CreateRemoval()
        => new(Path.Combine(_scratch, "State", OldInstallRemoval.StateFileName), _install);

    private Task<OldInstallScan?> FindOfferAsync(OldInstallRemoval removal)
        => OldInstallActions.FindOfferAsync(removal, _userData, _install, _installRoot, _documents);

    [TestMethod]
    public async Task NothingIsOffered_WhileNoToolMigratedItsSettings()
    {
        OldInstallRemoval removal = CreateRemoval();

        Assert.IsNull(await FindOfferAsync(removal));
        Assert.AreEqual(OldInstallStage.None, removal.Stage, "Nothing was recorded: the offer is made later.");
    }

    [TestMethod]
    public async Task NothingIsOffered_WhileOneMigrationFailed_AndTheOfferComesWhenTheNextStartDidItAll()
    {
        OldInstallRemoval removal = CreateRemoval();
        var migration = new SuiteDataMigration(_userData, [_old], null);

        // The projects file of the old TombIDE is locked when the first tool copies: its folder gets no marker.
        using (new FileStream(Path.Combine(_old, "Configs", "TombIDEProjects.xml"), FileMode.Open, FileAccess.Read, FileShare.None))
            migration.MigrateAll(SuiteUserData.TombEditor);

        CollectionAssert.AreEqual(new[] { Path.Combine("TombIDE", "Legacy") }, SuiteDataMigration.FindIncompleteMigrations(_userData).ToArray());
        Assert.IsNull(await FindOfferAsync(removal));

        migration.MigrateAll(SuiteUserData.TombEditor);

        OldInstallScan? scan = await FindOfferAsync(removal);

        Assert.IsNotNull(scan);
        Assert.AreEqual(_old, scan.Folder);
    }

    [TestMethod]
    public async Task OnceTheOfferIsRecorded_ItIsNotMadeAgain()
    {
        OldInstallRemoval removal = CreateRemoval();

        new SuiteDataMigration(_userData, [_old], null).MigrateAll(SuiteUserData.TombEditor);

        Assert.IsNotNull(await FindOfferAsync(removal));
        Assert.IsNull(await FindOfferAsync(removal), "Only one start asks, once.");
    }
}
