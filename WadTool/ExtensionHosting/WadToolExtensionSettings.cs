#nullable enable

using System.Collections.Generic;
using System.Threading.Tasks;
using TombLib.Extensions.Hosting;
using WadTool.Settings;

namespace WadTool.ExtensionHosting;

/// <summary>
/// Keeps what the user chose about the extensions in the settings of WadTool.
/// </summary>
/// <param name="settings">The settings session.</param>
public sealed class WadToolExtensionSettings(WadToolSettingsSession settings) : IExtensionSettings
{
    /// <inheritdoc />
    public IReadOnlyList<string> TurnedOn => settings.Store.Current.ExtensionsTurnedOn;

    /// <inheritdoc />
    public IReadOnlyDictionary<string, string> Options => settings.Store.Current.ExtensionOptions;

    /// <inheritdoc />
    public Task SetTurnedOnAsync(IReadOnlyList<string> ids)
    {
        settings.Store.Update(current => current with { ExtensionsTurnedOn = ids });

        return Task.CompletedTask;
    }
}
