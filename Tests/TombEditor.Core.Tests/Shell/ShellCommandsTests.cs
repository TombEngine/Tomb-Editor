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
    public void AToolWindowAndALayoutAreAnnouncedBeforeTheWindowHearsOfThem_AndAlsoWithoutAWindow()
    {
        using ServiceProvider services = CreateServices();
        var shell = services.GetRequiredService<IShellCommands>();
        var window = new RecordingShellWindow();
        var messenger = services.GetRequiredService<IMessenger>();

        messenger.Register<RecordingShellWindow, ToolWindowToggleRequestedMessage>(window, static (recorder, message) => recorder.Requests.Add(message.Name + " announced"));
        messenger.Register<RecordingShellWindow, LayoutSwitchRequestedMessage>(window, static (recorder, message) => recorder.Requests.Add(message.LayoutIndex + " announced"));

        using (services.GetRequiredService<ShellCommands>().Attach(window))
        {
            shell.ToggleToolWindow("TexturePanel");
            shell.SwitchLayout(2);
        }

        shell.SwitchLayout(3);

        CollectionAssert.AreEqual(
            new[] { "TexturePanel announced", "tool window TexturePanel", "2 announced", "layout 2", "3 announced" },
            window.Requests);
    }

    private static ServiceProvider CreateServices()
        => new ServiceCollection().AddTombEditorMessenger().AddTombEditorShell().BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
}
