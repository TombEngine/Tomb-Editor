#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using TestSupport;
using TombLib.Workbench.Commands;
using WadTool.Services;

namespace WadTool.Tests;

/// <summary>
/// The composition of WadTool with its real dialogs, as the program builds it: the main window needs the command host, and the command host's contributors need the
/// dialogs. A cycle through factories is not detected by the container: the start hangs instead of throwing. The host of the test guards the
/// factories (<see cref="FactoryCycleGuard"/>), so such a cycle fails this test with its path at once instead of hanging the run.
/// </summary>
[TestClass]
[DoNotParallelize]
public class WadToolStartupGraphTests
{
    [TestMethod]
    [Timeout(60000)]
    public void TheMainWindowAndTheCommandHostResolveWithTheRealDialogs_WithoutACycle()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost(realDialogs: true);

            Assert.IsInstanceOfType(host.Provider.GetRequiredService<IWadToolDialogs>(), typeof(WadToolDialogs));
            Assert.IsNotNull(host.Provider.GetRequiredService<CommandHost>());

            // What the start resolves: the main window (built, not shown).
            Assert.IsNotNull(host.Provider.GetRequiredService<MainWindow>());
        });
    }

    [TestMethod]
    [Timeout(60000)]
    public void TheMainWindowIsBuiltWhenTheRememberedReferenceProjectIsDamaged()
    {
        StaUiThread.Run(() =>
        {
            string path = Path.Combine(Path.GetTempPath(), "wadtool-reference-" + Guid.NewGuid().ToString("N") + ".prj2");

            try
            {
                File.WriteAllText(path, "This is no project.");

                using var host = new WadToolTestHost();
                host.Session.Configuration.Tool_ReferenceProject = path;

                Assert.IsNotNull(host.Provider.GetRequiredService<MainWindow>());
            }
            finally
            {
                File.Delete(path);
            }
        });
    }
}
