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
        using ServiceProvider services = new ServiceCollection().AddTombEditorShell().BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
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
}
