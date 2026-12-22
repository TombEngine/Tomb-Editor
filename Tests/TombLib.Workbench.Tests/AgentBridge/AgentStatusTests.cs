using System.IO;
using System.IO.Pipes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Nickelony.Toolkit.UserPipes;
using TestSupport;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Tests.Infrastructure;
using TombLib.Workbench.Wpf.AgentBridge;

namespace TombLib.Workbench.Tests.AgentBridge;

/// <summary>
/// The status of a connected agent as every tool registers and shows it: its texts follow the bridge, its Stop ends the session, and it fits any status bar.
/// </summary>
[TestClass]
public class AgentStatusTests
{
    private string _folder = string.Empty;

    [TestInitialize]
    public void CreateFolder()
    {
        _folder = Path.Combine(Path.GetTempPath(), "agent-status-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_folder);
    }

    [TestCleanup]
    public void DeleteFolder()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [TestMethod]
    public void TheStatusFollowsTheAgent_NamesWhatItWorksOnWhenAsked_AndStopDisconnectsIt() => WpfTestHost.Run(() =>
    {
        using ServiceProvider tool = AgentStatusChecks.CreateTool(_folder);
        var controller = tool.GetRequiredService<AgentToolController>();
        var status = tool.GetRequiredService<AgentStatusViewModel>();

        _ = controller.Settings.Update(controller.Tool.Id, static current => current with { Enabled = true });
        controller.Start();
        WpfTestHost.Await(controller.WhenIdle);

        Assert.IsTrue(controller.Bridge.IsRunning);
        Assert.IsFalse(status.IsVisible, "The bridge listens and no agent is there.");

        using NamedPipeClientStream pipe = UserPipeOperations.CreateClient(UserPipeOperations.PipeName("nmcp", controller.Bridge.Name ?? string.Empty));

        WpfTestHost.Await(pipe.ConnectAsync(5000));

        McpClient client = WpfTestHost.Await(Task.Run(() => McpClient.CreateAsync(new StreamClientTransport(pipe, pipe))));

        WpfTestHost.WaitUntil(() => status.IsVisible, "the status shows the agent");

        Assert.AreEqual("AI agent connected (Auto)", status.Text);
        StringAssert.StartsWith(status.ToolTipText, status.Text + Environment.NewLine + "Auto:", "The bar trims a long text; the tooltip has all of it and what the mode means.");

        status.Source = "Projects";

        Assert.AreEqual("Projects: AI agent connected (Auto)", status.Text);
        StringAssert.StartsWith(status.ToolTipText, status.Text);

        WpfTestHost.Await(status.StopCommand.ExecuteAsync(null));
        WpfTestHost.WaitUntil(() => !status.IsVisible, "the agent is gone");

        Assert.AreEqual(AgentMode.AskBeforeEveryEdit, controller.Settings.Get(controller.Tool.Id).Mode);

        WpfTestHost.Await(Task.Run(async () => await client.DisposeAsync()));
        WpfTestHost.Await(controller.StopAsync());
    });

    [TestMethod]
    public void TheStatusFitsAStatusBar_NextToAnotherItem_AndInANarrowWindow() => WpfTestHost.Run(() =>
    {
        using ServiceProvider tool = AgentStatusChecks.CreateTool(_folder);
        var status = tool.GetRequiredService<AgentStatusViewModel>();

        foreach (double width in new[] { 1000.0, 200.0 })
        {
            var indicator = new AgentStatusIndicator { DataContext = status };
            var bar = new StatusBar { Items = { indicator, new TextBlock { Text = "Ready" } } };
            var window = new DockPanel { Children = { bar, new Border() } };

            DockPanel.SetDock(indicator, Dock.Right);
            DockPanel.SetDock(bar, Dock.Bottom);

            AgentStatusChecks.FitTheBar(window, bar, width, status);
        }
    });

    [TestMethod]
    public void TheStop_IsAButtonWithAName_AndTheIndicatorWithoutAStatusStaysHidden() => WpfTestHost.Run(() =>
    {
        using ServiceProvider tool = AgentStatusChecks.CreateTool(_folder);
        var status = tool.GetRequiredService<AgentStatusViewModel>();
        var indicator = new AgentStatusIndicator();

        WpfTestHost.Flush();

        Assert.AreEqual(Visibility.Collapsed, indicator.Visibility);

        status.IsVisible = true;
        indicator.DataContext = status;
        WpfTestHost.Flush();

        Assert.AreEqual(Visibility.Visible, indicator.Visibility);

        indicator.Measure(new Size(600.0, 22.0));
        indicator.Arrange(new Rect(0.0, 0.0, 600.0, 22.0));

        Button stop = AgentStatusChecks.Descendants<Button>(indicator).Single();

        Assert.AreEqual("Stop", System.Windows.Automation.AutomationProperties.GetName(stop), "A screen reader reads the word, not the icon.");
        Assert.IsTrue(stop is { Focusable: true, IsTabStop: true }, "The keyboard reaches it.");
        Assert.AreSame(status.StopCommand, stop.Command);
        Assert.AreEqual(status.StopToolTip, stop.ToolTip);
        Assert.AreEqual(status.ToolTipText, indicator.ToolTip);
    });
}
