#nullable enable

using System.Linq;
using TombEditor.ExtensionHosting;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Features.Extensions;

/// <summary>
/// Starts the extensions with the editor, and tells the user about those that failed.
/// </summary>
/// <param name="extensions">The extensions of the editor.</param>
/// <param name="text">The language service.</param>
/// <param name="messages">Shows the message.</param>
internal sealed class ExtensionStartup(ExtensionHost extensions, ILocalizationService text, IMessageService messages)
{
    /// <summary>The argument that starts the editor without its extensions, for an extension that keeps it from starting. They stay turned on.</summary>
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

    /// <summary>Tells the user which extensions failed in <see cref="Start"/> and are turned off since. It shows nothing when all of them run.</summary>
    public void ShowFailures()
    {
        if (extensions.Failures.Count > 0)
            messages.ShowError(string.Join("\n\n", extensions.Failures.Select(failure => text.Format("~TombEditor.Extensions.StartFailed", failure.Extension.Name, failure.Reason))), "Tomb Editor");
    }
}
