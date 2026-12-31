using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Workbench.Threading;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Reads the options of one extension from the settings (<see cref="IExtensionSettings.Options"/>) and writes them there, and tells the extension when they changed.
/// </summary>
internal sealed class ExtensionOptions : IExtensionOptions
{
    private readonly IExtensionSettings _settings;
    private readonly string _extensionId;
    private readonly ExtensionNotices _notices;
    private readonly IUiDispatcher? _dispatcher;

    // The texts that the extension has set and not heard of yet, by the names of the options. A default is null, because it is not stored.
    private readonly Dictionary<string, string?> _own = new(StringComparer.Ordinal);

    private Dictionary<string, string> _told;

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
        _dispatcher = dispatcher;
        _told = GetStored(settings.Options);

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
    public event Func<OptionsNotice, Task>? Changed;

    /// <inheritdoc />
    public T Get<T>(ExtensionOption<T> option)
        => (T)ExtensionOptionValues.Read(_settings.Options, _extensionId, option);

    /// <inheritdoc />
    public Task<OptionsOutcome> SetAsync<T>(ExtensionOption<T> option, T value)
        => SetAsync([OptionValue.Create(option, value)]);

    /// <inheritdoc />
    public Task<OptionsOutcome> SetAsync(IReadOnlyList<OptionValue> values)
    {
        (string, ExtensionOption, object)[] items = [.. values.Select(item => (_extensionId, item.Option, item.Value))];

        if (values.FirstOrDefault(static item => !ExtensionOptionValues.TryParse(item.Option, ExtensionOptionValues.ToText(item.Value), out _)) is { } wrong)
            throw new ArgumentException($"The option {wrong.Option.Name} cannot have the value {ExtensionOptionValues.ToText(wrong.Value)}.", nameof(values));

        return _dispatcher.RunOnUiThreadAsync(() => SetAsync(items), CancellationToken.None).Unwrap();
    }

    private async Task<OptionsOutcome> SetAsync((string, ExtensionOption, object)[] items)
    {
        Dictionary<string, string> before = GetStored(_settings.Options);
        Dictionary<string, string> after = GetStored(ExtensionOptionValues.Write(_settings.Options, items));
        string[] changed = FindChanges(before, after);

        if (changed.Length == 0)
            return new OptionsOutcome(OutcomeKind.Unchanged);

        foreach (string name in changed)
            _own[name] = after.GetValueOrDefault(name);

        try
        {
            await _settings.ChangeOptionsAsync(stored => ExtensionOptionValues.Write(stored, items)).ConfigureAwait(true);

            return new OptionsOutcome(OutcomeKind.Done);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            foreach (string name in changed)
                _own.Remove(name);

            return new OptionsOutcome(OutcomeKind.Refused) { Reason = exception.Message, Refusal = RefusalKind.Failed };
        }
    }

    private void TellChanges()
    {
        Dictionary<string, string> stored = GetStored(_settings.Options);
        string[] changed = FindChanges(_told, stored);

        if (changed.Length == 0)
            return;

        _told = stored;

        // An option that the user changed again before the extension heard of it is not its own.
        bool isOwn = changed.All(name => _own.TryGetValue(name, out string? text) && text == stored.GetValueOrDefault(name));

        foreach (string name in changed)
            _own.Remove(name);

        _notices.Raise(Changed, new OptionsNotice(changed) { IsOwn = isOwn });
    }

    private static string[] FindChanges(Dictionary<string, string> before, Dictionary<string, string> after)
        => [.. after.Except(before).Concat(before.Except(after)).Select(static pair => pair.Key).Distinct()];

    // By the names of the options.
    private Dictionary<string, string> GetStored(IReadOnlyDictionary<string, string> options)
        => ExtensionOptionValues.GetStored(options, _extensionId).ToDictionary(pair => pair.Key[ExtensionOptionValues.GetKey(_extensionId, string.Empty).Length..], static pair => pair.Value);
}
