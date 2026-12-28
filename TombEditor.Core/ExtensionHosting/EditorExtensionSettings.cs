using System.Collections.Generic;
using System.Threading.Tasks;
using TombEditor.Settings;
using TombLib.Extensions.Hosting;
using TombLib.Workbench.Settings;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Keeps what the user chose about the extensions in the settings of the editor (<see cref="ExtensionSettings"/>).
/// </summary>
/// <param name="settings">The settings.</param>
public sealed class EditorExtensionSettings(ISettings settings) : IExtensionSettings
{
    /// <inheritdoc />
    public IReadOnlyList<string> TurnedOn => settings.Get(ExtensionSettings.TurnedOn);

    /// <inheritdoc />
    public IReadOnlyDictionary<string, string> Options => settings.Get(ExtensionSettings.Options);

    /// <inheritdoc />
    public Task SetTurnedOnAsync(IReadOnlyList<string> ids)
        => settings.SetAsync(ExtensionSettings.TurnedOn, ids);
}
