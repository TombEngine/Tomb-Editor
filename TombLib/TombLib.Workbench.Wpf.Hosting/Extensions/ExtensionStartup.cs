using System.Linq;
using System.Windows;
using TombLib.Extensions.Hosting;
using TombLib.WPF.Services.Abstract;

namespace TombLib.Workbench.Wpf.Extensions;

/// <summary>
/// Starts the extensions with the program, tells them when it is ready and when it ends, and tells the user about those that failed.
/// </summary>
/// <param name="extensions">The extensions of the program.</param>
/// <param name="program">Tells the extensions about the program.</param>
/// <param name="text">The language service.</param>
/// <param name="messages">Shows the message.</param>
public sealed class ExtensionStartup(ExtensionHost extensions, ExtensionProgram program, ILocalizationService text, IMessageService messages)
{
    /// <summary>The argument that starts the program without its extensions, for an extension that keeps it from starting. They stay turned on.</summary>
    public const string NoExtensionsSwitch = "--no-extensions";

    /// <summary>
    /// Starts the extensions that are turned on. This comes before the main window, which makes the menu and the keys of their commands.
    /// </summary>
    /// <param name="args">The arguments of the program.</param>
    public void Start(string[] args)
    {
        extensions.Find();

        if (!args.Contains(NoExtensionsSwitch))
            _ = extensions.StartAsync();
    }

    /// <summary>
    /// Has the extensions hear when the program is ready and when it ends.
    /// </summary>
    /// <param name="mainWindow">The main window, before it is shown. What the program itself does with the shown window comes first, so the file that it starts with is open for the extensions.</param>
    public void Follow(Window mainWindow)
    {
        mainWindow.ContentRendered += (_, _) => program.AnnounceReady();
        mainWindow.Closed += (_, _) => program.AnnounceEnding();
    }

    /// <summary>Tells the user which extensions failed in <see cref="Start"/> and are turned off since, and which others do not start without them. It shows nothing when none failed.</summary>
    public void ShowFailures()
    {
        if (extensions.Failures.Count > 0)
            messages.ShowError(string.Join("\n\n", extensions.Failures.Select(Describe)), program.Name);
    }

    // Those that need the failed one did not start either, and they stay turned on.
    private string Describe(ExtensionFailure failure)
    {
        string reason = text.Format("~TombLib.Extensions.StartFailed", failure.Extension.Name, failure.Reason);
        string users = new ExtensionLinkTexts(text, program.Name).DescribeUsers(failure.Extension, extensions.Links.FindThoseThatNeed(failure.Extension));

        return users.Length > 0 ? $"{reason}\n{users}" : reason;
    }
}
