using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Nickelony.Toolkit.Settings;
using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using System.Threading;
using System.Threading.Tasks;

namespace TombLib.Workbench.Settings;

/// <summary>
/// The <see cref="ISettingsStore"/> over a <see cref="JsonDocumentStore{T}"/>: a flat JSON object of setting ids and values, versioned for the new format
/// (plan T43, T5).
/// </summary>
/// <remarks>
/// <para>
/// The file is atomic to write and is never overwritten while it is rejected, so a hand edit that broke it survives until the user fixes it
/// (the library rule). Values of ids that nothing declares are kept as they are. The file carries <c>"version": 1</c> from its first write; a later
/// change of the format adds an upgrade step, and nothing from an older program is imported (plan T30).
/// </para>
/// <para>
/// Comments and trailing commas are accepted when reading, because a project file is hand-edited; a write drops the comments, as the library says.
/// </para>
/// </remarks>
public class WorkbenchSettingsStore : ISettingsStore
{
    private static readonly JsonSerializerOptions s_serializerOptions = new()
    {
        WriteIndented = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        TypeInfoResolver = new DefaultJsonTypeInfoResolver()
    };

    private readonly JsonSettingsStore<SettingsDocument> _store;
    private readonly Func<CancellationToken, Task>? _prepareWrite;
    private readonly ILogger _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="WorkbenchSettingsStore"/> class.
    /// </summary>
    /// <param name="filePath">The full path of the JSON file; it need not exist.</param>
    /// <param name="prepareWrite">
    /// Called before every write, or <see langword="null"/>; the project file uses it to let the state service create and mark the <c>.tide</c> folder first (plan T46).
    /// </param>
    /// <param name="logger">The logger, or <see langword="null"/> for none.</param>
    public WorkbenchSettingsStore(string filePath, Func<CancellationToken, Task>? prepareWrite = null, ILogger? logger = null)
    {
        _prepareWrite = prepareWrite;
        _logger = logger ?? NullLogger.Instance;

        var options = new JsonSettingsStoreOptions
        {
            // The first step takes a file written before it carried a version; there is none, so it changes nothing. The count of steps is the
            // current version, which makes every file this store writes carry its version from the start.
            Upgrades = [static _ => { }]
        };

        _store = new JsonSettingsStore<SettingsDocument>(
            filePath,
            (JsonTypeInfo<SettingsDocument>)s_serializerOptions.GetTypeInfo(typeof(SettingsDocument)),
            createDefaults: static () => new SettingsDocument(),
            options: options);

        _store.Changed += (_, _) => Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <inheritdoc/>
    public event EventHandler? Changed;

    /// <inheritdoc/>
    public string FilePath => _store.FilePath;

    /// <inheritdoc/>
    public IReadOnlyDictionary<string, JsonElement> Values => _store.Current.Values;

    /// <inheritdoc/>
    public string? RejectionReason => _store.RejectionReason;

    /// <inheritdoc/>
    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        JsonSettingsLoadResult<SettingsDocument> load = await _store.LoadAsync(cancellationToken).ConfigureAwait(false);

        LogRejection(load);
    }

    /// <inheritdoc/>
    public async Task ReloadAsync(CancellationToken cancellationToken = default)
    {
        JsonSettingsLoadResult<SettingsDocument> load = await _store.ReloadAsync(cancellationToken).ConfigureAwait(false);

        LogRejection(load);
    }

    /// <inheritdoc/>
    public Task<SettingsWriteResult> SetValueAsync(string id, JsonElement? value, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);

        return SetValuesAsync([new KeyValuePair<string, JsonElement?>(id, value)], cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<SettingsWriteResult> SetValuesAsync(IReadOnlyList<KeyValuePair<string, JsonElement?>> values, CancellationToken cancellationToken = default)
    {
        if (_store.RejectionReason is { } rejected)
            return new SettingsWriteResult(SettingsWriteOutcome.Rejected, rejected);

        foreach ((string id, _) in values)
            ArgumentException.ThrowIfNullOrWhiteSpace(id);

        try
        {
            if (_prepareWrite is not null)
                await _prepareWrite(cancellationToken).ConfigureAwait(false);

            // The store builds the document from the current one inside its gate, so two writers of this store never drop each other's change. A conflict means the file was
            // changed by another program and the store has reloaded it; the values are applied to the reloaded document once more.
            JsonSettingsSaveResult save = await _store.UpdateAsync(document => Apply(document, values), cancellationToken).ConfigureAwait(false);

            if (save.Outcome == JsonSettingsSaveOutcome.Conflict)
                save = await _store.UpdateAsync(document => Apply(document, values), cancellationToken).ConfigureAwait(false);

            return save.Outcome switch
            {
                // A merge wrote the values together with the change of the other writer.
                JsonSettingsSaveOutcome.Saved or JsonSettingsSaveOutcome.Merged => new SettingsWriteResult(SettingsWriteOutcome.Saved),
                JsonSettingsSaveOutcome.Rejected => new SettingsWriteResult(SettingsWriteOutcome.Rejected, save.RejectionReason),
                _ => Fail(save)
            };
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "The settings file {File} could not be prepared for writing.", FilePath);

            return new SettingsWriteResult(SettingsWriteOutcome.Failed, exception.Message);
        }
    }

    // Runs inside the gate of the store, so it only changes the copy it is given.
    private static SettingsDocument Apply(SettingsDocument document, IReadOnlyList<KeyValuePair<string, JsonElement?>> values)
    {
        foreach ((string id, JsonElement? value) in values)
        {
            if (value is { } element)
                document.Values[id] = element.Clone();
            else
                document.Values.Remove(id);
        }

        return document;
    }

    private SettingsWriteResult Fail(JsonSettingsSaveResult save)
    {
        _logger.LogWarning(save.Exception, "The settings file {File} was not written: {Outcome} {Reason}", FilePath, save.Outcome, save.RejectionReason);

        return new SettingsWriteResult(SettingsWriteOutcome.Failed, save.RejectionReason ?? save.Exception?.Message ?? save.Outcome.ToString());
    }

    private void LogRejection(JsonSettingsLoadResult<SettingsDocument> load)
    {
        if (load.Outcome is JsonSettingsLoadOutcome.Rejected or JsonSettingsLoadOutcome.Failed)
            _logger.LogWarning(load.Exception, "The settings file {File} is ignored until it is fixed: {Reason}", FilePath, load.RejectionReason);
    }

    /// <summary>
    /// The document of the file: every property is a setting value, by flat id.
    /// </summary>
    internal sealed class SettingsDocument
    {
        [JsonExtensionData]
        public Dictionary<string, JsonElement> Values { get; set; } = new(StringComparer.Ordinal);
    }
}
