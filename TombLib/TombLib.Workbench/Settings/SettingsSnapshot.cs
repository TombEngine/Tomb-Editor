using System;
using System.Threading;

namespace TombLib.Workbench.Settings;

/// <summary>
/// A value made from settings (the options of a view, a set of colors) that is made once and made again after a setting changes, so a view that draws many
/// frames reads its settings once for each change instead of once for each frame.
/// </summary>
/// <typeparam name="T">The type of the value.</typeparam>
/// <remarks>
/// The value is made at the first read after a change. A read during a change may give the value from before it; the next read gives the new one.
/// </remarks>
public sealed class SettingsSnapshot<T> : IDisposable where T : class
{
    private readonly ISettings _settings;
    private readonly Func<ISettings, T> _read;
    private T? _value;

    /// <summary>
    /// Initializes a new instance of the <see cref="SettingsSnapshot{T}"/> class.
    /// </summary>
    /// <param name="settings">The settings.</param>
    /// <param name="read">Makes the value from the settings.</param>
    public SettingsSnapshot(ISettings settings, Func<ISettings, T> read)
    {
        _settings = settings;
        _read = read;
        _settings.SettingChanged += OnSettingChanged;
    }

    /// <summary>
    /// Gets the value as the settings make it now.
    /// </summary>
    public T Value
    {
        get
        {
            T? value = Volatile.Read(ref _value);

            if (value is not null)
                return value;

            value = _read(_settings);
            Interlocked.CompareExchange(ref _value, value, null);

            return value;
        }
    }

    /// <summary>
    /// Stops following the changes of the settings.
    /// </summary>
    public void Dispose()
        => _settings.SettingChanged -= OnSettingChanged;

    private void OnSettingChanged(object? sender, SettingChangedEventArgs e)
        => Volatile.Write(ref _value, null);
}
