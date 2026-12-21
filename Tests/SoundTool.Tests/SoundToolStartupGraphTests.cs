#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SoundTool.Services;
using System;
using TestSupport;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Wpf.AgentBridge;

namespace SoundTool.Tests;

/// <summary>
/// The composition of SoundTool with its real dialogs, as the program builds it: the dialogs open the agent settings, the agent bridge needs the command host, and the command
/// host's contributors need the dialogs. A cycle through factories is not detected by the container: the start hangs instead of throwing. The host of the test guards the
/// factories (<see cref="FactoryCycleGuard"/>), so such a cycle fails this test with its path at once instead of hanging the run.
/// </summary>
[TestClass]
[DoNotParallelize]
public class SoundToolStartupGraphTests
{
    [TestMethod]
    [Timeout(60000)]
    public void TheMainWindowTheCommandHostAndTheAgentBridgeResolveWithTheRealDialogs_WithoutACycle()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost(realDialogs: true);

            Assert.IsInstanceOfType(host.Provider.GetRequiredService<ISoundToolDialogs>(), typeof(SoundToolDialogs));
            Assert.IsNotNull(host.Provider.GetRequiredService<CommandHost>());

            // What the start resolves: the main window (built, not shown), then the controller of the agent bridge.
            Assert.IsNotNull(host.Provider.GetRequiredService<MainWindow>());

            var controller = host.Provider.GetRequiredService<AgentToolController>();

            Assert.AreSame(controller, host.Provider.GetRequiredService<Func<AgentToolController>>()(), "Options reads the controller of the program when it opens.");
        });
    }
}
