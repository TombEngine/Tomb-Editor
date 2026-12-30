using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using TombEditor.Settings;
using TombLib.Extensions.Hosting;
using TombLib.Workbench.Settings;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Keeps what the user chose about the extensions in the settings of the editor (<see cref="ExtensionSettings"/>).
/// </summary>
public sealed class EditorExtensionSettings : IExtensionSettings, IExtensionWindowSettings
{
    private readonly ISettings _settings;

    /// <summary>
    /// Initializes a new instance of the <see cref="EditorExtensionSettings"/> class and starts listening.
    /// </summary>
    /// <param name="settings">The settings.</param>
    public EditorExtensionSettings(ISettings settings)
    {
        _settings = settings;
        _ = settings.Subscribe(ExtensionSettings.Options, _ => OptionsChanged?.Invoke());
        _ = settings.Subscribe(ExtensionSettings.HiddenStatusItems, _ => HiddenStatusItemsChanged?.Invoke());
    }

    /// <inheritdoc />
    public event Action? OptionsChanged;

    /// <inheritdoc />
    public event Action? HiddenStatusItemsChanged;

    /// <inheritdoc />
    public IReadOnlyList<string> TurnedOn => _settings.Get(ExtensionSettings.TurnedOn);

    /// <inheritdoc />
    public IReadOnlyList<string> HiddenStatusItems => _settings.Get(ExtensionSettings.HiddenStatusItems);

    /// <inheritdoc />
    public IReadOnlyDictionary<string, string> Options => _settings.Get(ExtensionSettings.Options);

    /// <inheritdoc />
    public IReadOnlyDictionary<string, string> Windows => _settings.Get(ExtensionSettings.Windows);

    /// <inheritdoc />
    public Task SetHiddenStatusItemsAsync(IReadOnlyList<string> ids)
        => _settings.SetAsync(ExtensionSettings.HiddenStatusItems, ids);

    /// <inheritdoc />
    public Task SetTurnedOnAsync(IReadOnlyList<string> ids)
        => _settings.SetAsync(ExtensionSettings.TurnedOn, ids);

    /// <inheritdoc />
    public async Task ChangeOptionsAsync(Func<IReadOnlyDictionary<string, string>, IReadOnlyDictionary<string, string>> change)
    {
        SettingsWriteResult result = await _settings.SetAsync(ExtensionSettings.Options, change(Options));

        if (!result.Succeeded)
            throw new IOException(result.Reason);
    }

    /// <inheritdoc />
    public void SetWindow(string key, string value)
        => _ = _settings.SetAsync(ExtensionSettings.Windows, new Dictionary<string, string>(Windows) { [key] = value });
}
