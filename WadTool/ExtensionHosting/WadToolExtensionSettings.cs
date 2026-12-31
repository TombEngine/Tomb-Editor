#nullable enable

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using TombLib.Extensions.Hosting;
using WadTool.Settings;

namespace WadTool.ExtensionHosting;

/// <summary>
/// Keeps what the user chose about the extensions in the settings of WadTool.
/// </summary>
public sealed class WadToolExtensionSettings : IExtensionSettings, IExtensionWindowSettings
{
    private readonly WadToolSettingsSession _settings;

    /// <summary>
    /// Initializes a new instance of the <see cref="WadToolExtensionSettings"/> class and starts listening.
    /// </summary>
    /// <param name="settings">The settings session.</param>
    public WadToolExtensionSettings(WadToolSettingsSession settings)
    {
        _settings = settings;
        settings.Store.Changed += (_, _) =>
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
    public IReadOnlyList<string> TurnedOn => _settings.Store.Current.ExtensionsTurnedOn;

    /// <inheritdoc />
    public IReadOnlyList<string> HiddenStatusItems => _settings.Store.Current.ExtensionsHiddenInStatusBar;

    /// <inheritdoc />
    public IReadOnlyDictionary<string, string> Options => _settings.Store.Current.ExtensionOptions;

    /// <inheritdoc />
    public IReadOnlyDictionary<string, string> Windows => _settings.Store.Current.ExtensionWindows;

    /// <inheritdoc />
    public Task SetHiddenStatusItemsAsync(IReadOnlyList<string> ids)
    {
        _settings.Store.Update(current => current with { ExtensionsHiddenInStatusBar = ids });

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task SetTurnedOnAsync(IReadOnlyList<string> ids)
    {
        _settings.Store.Update(current => current with { ExtensionsTurnedOn = ids });

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    /// <remarks>Values that cannot be written count until the program ends, as every setting of it.</remarks>
    public Task ChangeOptionsAsync(Func<IReadOnlyDictionary<string, string>, IReadOnlyDictionary<string, string>> change)
    {
        _settings.Store.Update(current => current with { ExtensionOptions = change(current.ExtensionOptions) });

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public void SetWindow(string key, string value)
        => _settings.Store.Update(current => current with { ExtensionWindows = new Dictionary<string, string>(current.ExtensionWindows) { [key] = value } });
}
