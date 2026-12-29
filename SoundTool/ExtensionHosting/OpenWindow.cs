#nullable enable

using System.Windows.Interop;
using TombLib.Extensions.Hosting;
using TombLib.WPF.Services.Abstract;

namespace SoundTool.ExtensionHosting;

/// <summary>
/// Keeps the commands that extensions run out of a command of SoundTool that waits for the user in a window of its own, such as the name of a new sample: they could take the sound away under it.
/// </summary>
/// <param name="text">The texts of SoundTool.</param>
internal sealed class OpenWindow(ILocalizationService text) : IProgramActivity
{
    /// <inheritdoc />
    public string? GetBusyReason()
        => ComponentDispatcher.IsThreadModal ? text["~SoundTool.Commands.WindowOpen"] : null;
}
