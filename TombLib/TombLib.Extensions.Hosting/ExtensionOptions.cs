using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using System.Linq;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Reads the options of one extension from the settings (<see cref="IExtensionSettings.Options"/>), and tells the extension when they changed.
/// </summary>
internal sealed class ExtensionOptions : IExtensionOptions
{
    private readonly IExtensionSettings _settings;
    private readonly string _extensionId;
    private readonly ExtensionNotices _notices;

    private IReadOnlyDictionary<string, string> _told;

    /// <summary>
    /// Initializes a new instance of the <see cref="ExtensionOptions"/> class and starts listening.
    /// </summary>
    /// <param name="settings">The settings.</param>
    /// <param name="extensionId">The id of the extension.</param>
    /// <param name="notices">Calls the extension.</param>
    /// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to tell the extension at once.</param>
    public ExtensionOptions(IExtensionSettings settings, string extensionId, ExtensionNotices notices, IUiDispatcher? dispatcher)
    {
        _settings = settings;
        _extensionId = extensionId;
        _notices = notices;
        _told = GetStored();

        // The settings can tell it in the middle of a write and on any thread, so the extension hears it in a turn of its own.
        settings.OptionsChanged += () =>
        {
            if (dispatcher is null)
                TellChanges();
            else
                dispatcher.Post(TellChanges);
        };
    }

    /// <inheritdoc />
    public event Action? Changed;

    /// <inheritdoc />
    public T Get<T>(ExtensionOption<T> option)
        => (T)ExtensionOptionValues.Read(_settings.Options, _extensionId, option);

    private void TellChanges()
    {
        IReadOnlyDictionary<string, string> stored = GetStored();

        if (stored.Count == _told.Count && !stored.Except(_told).Any())
            return;

        _told = stored;
        _notices.Raise(Changed, static handler => handler());
    }

    private IReadOnlyDictionary<string, string> GetStored()
        => ExtensionOptionValues.GetStored(_settings.Options, _extensionId);
}
