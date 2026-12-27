using TombEditor.Extensions;
using TombEditor.Settings;
using TombLib.Workbench.Settings;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Reads the options of one extension from the settings (<see cref="ExtensionSettings.Options"/>).
/// </summary>
/// <param name="settings">The settings.</param>
/// <param name="extensionId">The id of the extension.</param>
internal sealed class ExtensionOptions(ISettings settings, string extensionId) : IExtensionOptions
{
    /// <inheritdoc />
    public T Get<T>(ExtensionOption<T> option)
        => (T)ExtensionOptionValues.Read(settings.Get(ExtensionSettings.Options), extensionId, option);
}
