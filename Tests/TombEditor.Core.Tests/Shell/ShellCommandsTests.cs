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

    private static ServiceProvider CreateServices()
        => new ServiceCollection().AddTombEditorMessenger().AddTombEditorShell().BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
}
