namespace TombLib.Extensions.Hosting;

/// <summary>
/// Reads the options of one extension from the settings (<see cref="IExtensionSettings.Options"/>).
/// </summary>
/// <param name="settings">The settings.</param>
/// <param name="extensionId">The id of the extension.</param>
internal sealed class ExtensionOptions(IExtensionSettings settings, string extensionId) : IExtensionOptions
{
    /// <inheritdoc />
    public T Get<T>(ExtensionOption<T> option)
        => (T)ExtensionOptionValues.Read(settings.Options, extensionId, option);
}
