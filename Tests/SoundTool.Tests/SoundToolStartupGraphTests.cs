#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SoundTool.Services;
using TestSupport;
using TombLib.Workbench.Commands;

namespace SoundTool.Tests;

/// <summary>
/// The composition of SoundTool with its real dialogs, as the program builds it: the dialogs open the agent settings, the agent bridge needs the command host, and the command
/// host's contributors need the dialogs. A cycle through factories is not detected by the container: the start hangs instead of throwing.
/// </summary>
[TestClass]
[DoNotParallelize]
public class SoundToolStartupGraphTests
{
    [TestMethod]
    [Timeout(60000)]
    public void TheCommandHostAndTheRealDialogsResolveWithoutACycle()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost(realDialogs: true);

            Assert.IsInstanceOfType(host.Provider.GetRequiredService<ISoundToolDialogs>(), typeof(SoundToolDialogs));
            Assert.IsNotNull(host.Provider.GetRequiredService<CommandHost>());
        });
    }
}
