using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using TestSupport;
using TombEditor.Composition;
using TombEditor.Shell;
using TombLib.Utils;

namespace TombEditor.Tests.Shell;

/// <summary>
/// The requests to the main window: a request made on the registered service reaches the window that attached itself, and nothing happens before a window attached or after it
/// closed.
/// </summary>
[TestClass]
public sealed class ShellCommandsTests
{
    [TestMethod]
    public void ARequestReachesTheAttachedWindow_AndNothingHappensWithoutOne()
    {
        using ServiceProvider services = CreateServices();
        var shell = services.GetRequiredService<IShellCommands>();
        var window = new RecordingShellWindow();

        shell.Quit();

        using (services.GetRequiredService<ShellCommands>().Attach(window))
        {
            shell.ToggleToolWindow("TexturePanel");
            shell.SwitchLayout(-1);
            shell.ActivateDefaultControl("ItemBrowser");
            shell.ShowCommandPalette();
            shell.SuspendRendering();
            shell.ResumeRendering();
            shell.ShowTexture(TextureArea.None);
            shell.ResetPalette();
        }

        shell.Quit();

        CollectionAssert.AreEqual(
            new[] { "tool window TexturePanel", "layout -1", "default control ItemBrowser", "palette", "suspend", "resume", "texture", "reset palette" },
            window.Requests);
    }

    [TestMethod]
    public void ThePauseOfThe3DViewIsAnnouncedBeforeTheWindowHearsOfIt_AndAlsoWithoutAWindow()
    {
        using ServiceProvider services = CreateServices();
        var shell = services.GetRequiredService<IShellCommands>();
        var window = new RecordingShellWindow();
        var messenger = services.GetRequiredService<IMessenger>();

        messenger.Register<RecordingShellWindow, RenderingSuspendedMessage>(window, static (recorder, _) => recorder.Requests.Add("suspended"));
        messenger.Register<RecordingShellWindow, RenderingResumedMessage>(window, static (recorder, _) => recorder.Requests.Add("resumed"));

        using (services.GetRequiredService<ShellCommands>().Attach(window))
        {
            shell.SuspendRendering();
            shell.ResumeRendering();
        }

        shell.SuspendRendering();
        shell.ResumeRendering();

        CollectionAssert.AreEqual(new[] { "suspended", "suspend", "resumed", "resume", "suspended", "resumed" }, window.Requests);
    }

    [TestMethod]
    public void ARequestIsAnnouncedBeforeTheWindowHearsOfIt_AndAlsoWithoutAWindow()
    {
        using ServiceProvider services = CreateServices();
        var shell = services.GetRequiredService<IShellCommands>();
        var window = new RecordingShellWindow();
        var messenger = services.GetRequiredService<IMessenger>();

        messenger.Register<RecordingShellWindow, QuitRequestedMessage>(window, static (recorder, _) => recorder.Requests.Add("quit announced"));
        messenger.Register<RecordingShellWindow, ToolWindowToggleRequestedMessage>(window, static (recorder, message) => recorder.Requests.Add(message.Name + " announced"));
        messenger.Register<RecordingShellWindow, LayoutSwitchRequestedMessage>(window, static (recorder, message) => recorder.Requests.Add(message.LayoutIndex + " announced"));
        messenger.Register<RecordingShellWindow, DefaultControlRequestedMessage>(window, static (recorder, message) => recorder.Requests.Add(message.ContainerName + " announced"));
        messenger.Register<RecordingShellWindow, CommandPaletteRequestedMessage>(window, static (recorder, _) => recorder.Requests.Add("palette announced"));
        messenger.Register<RecordingShellWindow, PaletteResetRequestedMessage>(window, static (recorder, _) => recorder.Requests.Add("reset announced"));

        using (services.GetRequiredService<ShellCommands>().Attach(window))
        {
            shell.ToggleToolWindow("TexturePanel");
            shell.SwitchLayout(2);
            shell.ActivateDefaultControl("ItemBrowser");
            shell.ShowCommandPalette();
            shell.ResetPalette();
            shell.Quit();
        }

        shell.Quit();

        CollectionAssert.AreEqual(
            new[]
            {
                "TexturePanel announced", "tool window TexturePanel", "2 announced", "layout 2", "ItemBrowser announced", "default control ItemBrowser",
                "palette announced", "palette", "reset announced", "reset palette", "quit announced", "quit", "quit announced"
            },
            window.Requests);
    }

    private static ServiceProvider CreateServices()
        => new ServiceCollection().AddTombEditorMessenger().AddTombEditorShell().BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
}
