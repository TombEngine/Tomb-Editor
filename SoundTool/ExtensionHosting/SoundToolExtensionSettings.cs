#nullable enable

using SoundTool.Settings;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using TombLib.Extensions.Hosting;

namespace SoundTool.ExtensionHosting;

/// <summary>
/// Keeps what the user chose about the extensions in the settings of SoundTool.
/// </summary>
public sealed class SoundToolExtensionSettings : IExtensionSettings, IExtensionWindowSettings
{
    private readonly ISoundToolSettingsStore _settings;

    /// <summary>
    /// Initializes a new instance of the <see cref="SoundToolExtensionSettings"/> class and starts listening.
    /// </summary>
    /// <param name="settings">The settings.</param>
    public SoundToolExtensionSettings(ISoundToolSettingsStore settings)
    {
        _settings = settings;
        settings.Changed += (_, _) =>
        {
            OptionsChanged?.Invoke();
            HiddenStatusItemsChanged?.Invoke();
        };
    }

    /// <inheritdoc />
    public event Action? OptionsChanged;

    /// <inheritdoc />
    public event Action? HiddenStatusItemsChanged;

    /// <inheritdoc />
    public IReadOnlyList<string> TurnedOn => _settings.Current.ExtensionsTurnedOn;

    /// <inheritdoc />
    public IReadOnlyList<string> HiddenStatusItems => _settings.Current.ExtensionsHiddenInStatusBar;

    /// <inheritdoc />
    public IReadOnlyDictionary<string, string> Options => _settings.Current.ExtensionOptions;

    /// <inheritdoc />
    public IReadOnlyDictionary<string, string> Windows => _settings.Current.ExtensionWindows;

    /// <inheritdoc />
    public Task SetHiddenStatusItemsAsync(IReadOnlyList<string> ids)
    {
        _settings.Update(current => current with { ExtensionsHiddenInStatusBar = ids });

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task SetTurnedOnAsync(IReadOnlyList<string> ids)
    {
        _settings.Update(current => current with { ExtensionsTurnedOn = ids });

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    /// <remarks>Values that cannot be written count until the program ends, as every setting of it.</remarks>
    public Task ChangeOptionsAsync(Func<IReadOnlyDictionary<string, string>, IReadOnlyDictionary<string, string>> change)
    {
        _settings.Update(current => current with { ExtensionOptions = change(current.ExtensionOptions) });

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public void SetWindow(string key, string value)
        => _settings.Update(current => current with { ExtensionWindows = new Dictionary<string, string>(current.ExtensionWindows) { [key] = value } });
}
