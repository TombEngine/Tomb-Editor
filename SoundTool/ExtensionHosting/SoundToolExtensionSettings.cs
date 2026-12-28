#nullable enable

using SoundTool.Settings;
using System.Collections.Generic;
using System.Threading.Tasks;
using TombLib.Extensions.Hosting;

namespace SoundTool.ExtensionHosting;

/// <summary>
/// Keeps what the user chose about the extensions in the settings of SoundTool.
/// </summary>
/// <param name="settings">The settings.</param>
public sealed class SoundToolExtensionSettings(ISoundToolSettingsStore settings) : IExtensionSettings
{
    /// <inheritdoc />
    public IReadOnlyList<string> TurnedOn => settings.Current.ExtensionsTurnedOn;

    /// <inheritdoc />
    public IReadOnlyDictionary<string, string> Options => settings.Current.ExtensionOptions;

    /// <inheritdoc />
    public Task SetTurnedOnAsync(IReadOnlyList<string> ids)
    {
        settings.Update(current => current with { ExtensionsTurnedOn = ids });

        return Task.CompletedTask;
    }
}
