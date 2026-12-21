using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Workbench.Settings;

namespace TombEditor.Settings;

/// <summary>
/// Keeps one configuration object and the settings in step: it fills the object when it starts, applies the settings that change while the program runs (a
/// reload of the files, a write of another part of the program) and saves the object back on request.
/// </summary>
/// <remarks>
/// <para>
/// The object stays the same instance: a change is applied to its properties, so whatever holds it sees the change. The notices of one batch are applied together:
/// the first notice asks <c>post</c> for one later call that applies all of them and raises <see cref="Applied"/> once. The settings raise one notice per setting
/// with nothing that marks the end of a batch, so the batching rests on <c>post</c> running the call only after the notices that are being raised now.
/// </para>
/// <para>
/// A notice is applied only when the value differs from the one that the object and the settings last agreed on. The notices that the program's own save causes
/// carry the values that the object held at the save, so they change nothing, even when the object changed again before they arrive.
/// </para>
/// <para>
/// Everything except the write of <see cref="SaveAsync"/> runs on the thread that the settings raise their notices on, the thread of the user interface.
/// </para>
/// </remarks>
public sealed class ConfigurationSync : IDisposable
{
    private readonly ISettings _settings;
    private readonly ConfigurationForwarder _forwarder;
    private readonly Action<Action> _post;
    private readonly Dictionary<string, SettingDescriptor> _descriptors;
    private readonly Dictionary<string, object?> _agreed = new(StringComparer.Ordinal);
    private readonly HashSet<string> _pending = new(StringComparer.Ordinal);
    private bool _flushPosted;
    private bool _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="ConfigurationSync"/> class and fills the configuration from the settings.
    /// </summary>
    /// <param name="settings">The settings.</param>
    /// <param name="configuration">The configuration object.</param>
    /// <param name="forwarder">The forwarder for the type of the object.</param>
    /// <param name="post">
    /// Runs an action on the thread of the user interface after the notices that are being raised now, even when it is called on that thread; an action that runs at
    /// once applies each notice by itself.
    /// </param>
    public ConfigurationSync(ISettings settings, object configuration, ConfigurationForwarder forwarder, Action<Action> post)
    {
        _settings = settings;
        Configuration = configuration;
        _forwarder = forwarder;
        _post = post;
        _descriptors = forwarder.Descriptors.ToDictionary(static descriptor => descriptor.Id, StringComparer.Ordinal);

        forwarder.Apply(settings, configuration);
        Agree(forwarder.Capture(configuration));

        _settings.SettingChanged += OnSettingChanged;
    }

    /// <summary>
    /// Occurs on the thread of the user interface after changed settings were applied to the configuration, with the settings whose value in it changed.
    /// </summary>
    public event Action<IReadOnlyList<SettingDescriptor>>? Applied;

    /// <summary>
    /// Gets the configuration object.
    /// </summary>
    public object Configuration { get; }

    /// <summary>
    /// Saves the values of the configuration that differ from the settings. The configuration is read on the calling thread; the files are written on a pool thread,
    /// so a caller on the thread of the user interface can wait for the task.
    /// </summary>
    /// <param name="cancellationToken">A token that cancels the write.</param>
    /// <returns>What was written.</returns>
    public Task<ConfigurationSaveResult> SaveAsync(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<SettingValue> values = _forwarder.Capture(Configuration);
        Agree(values);

        return Task.Run(() => ConfigurationForwarder.SaveValuesAsync(_settings, values, cancellationToken), cancellationToken);
    }

    /// <summary>
    /// Applies the notices that wait for the posted call now.
    /// </summary>
    /// <returns>The settings whose value in the configuration changed.</returns>
    public IReadOnlyList<SettingDescriptor> ApplyPending()
    {
        _flushPosted = false;

        if (_disposed || _pending.Count == 0)
            return [];

        List<string> ids = [];

        foreach (string id in _pending)
        {
            object? value = _settings.GetValue(_descriptors[id]);

            if (!_agreed.TryGetValue(id, out object? agreed) || !SettingValueComparer.AreEqual(agreed, value))
                ids.Add(id);
        }

        _pending.Clear();

        if (ids.Count == 0)
            return [];

        IReadOnlyList<SettingDescriptor> changed = _forwarder.Apply(_settings, Configuration, ids);

        foreach (string id in ids)
            _agreed[id] = _settings.GetValue(_descriptors[id]);

        if (changed.Count > 0)
            Applied?.Invoke(changed);

        return changed;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _settings.SettingChanged -= OnSettingChanged;
        _pending.Clear();
    }

    private void Agree(IReadOnlyList<SettingValue> values)
    {
        foreach ((SettingDescriptor descriptor, object? value) in values)
            _agreed[descriptor.Id] = value;
    }

    private void OnSettingChanged(object? sender, SettingChangedEventArgs e)
    {
        if (_disposed || !_descriptors.ContainsKey(e.Id))
            return;

        _pending.Add(e.Id);

        if (_flushPosted)
            return;

        _flushPosted = true;
        _post(() => ApplyPending());
    }
}
