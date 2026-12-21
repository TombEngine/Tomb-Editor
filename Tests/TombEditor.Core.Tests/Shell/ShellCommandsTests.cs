using Microsoft.Extensions.DependencyInjection;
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
        var window = new RecordingWindow();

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
        }

        shell.Quit();

        CollectionAssert.AreEqual(
            new[] { "tool window TexturePanel", "layout -1", "default control ItemBrowser", "palette", "suspend", "resume", "texture" },
            window.Requests);
    }

    private sealed class RecordingWindow : IShellCommands
    {
        public List<string> Requests { get; } = [];

        public void Quit()
            => Requests.Add("quit");

        public void ToggleToolWindow(string name)
            => Requests.Add("tool window " + name);

        public void SwitchLayout(int layoutIndex)
            => Requests.Add("layout " + layoutIndex);

        public void ActivateDefaultControl(string containerName)
            => Requests.Add("default control " + containerName);

        public void ShowCommandPalette()
            => Requests.Add("palette");

        public void SuspendRendering()
            => Requests.Add("suspend");

        public void ResumeRendering()
            => Requests.Add("resume");

        public void ShowTexture(TextureArea texture)
            => Requests.Add("texture");
    }
}
