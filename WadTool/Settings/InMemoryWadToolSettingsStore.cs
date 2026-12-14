#nullable enable

using System;

namespace WadTool.Settings;

/// <summary>A settings store that keeps its document in memory only: for a session without a file, such as the one of a test or of a tool that never started with one.</summary>
public sealed class InMemoryWadToolSettingsStore : IWadToolSettingsStore
{
    private readonly object _gate = new();
    private WadToolSettings _current;

    /// <summary>Initializes a new instance of the <see cref="InMemoryWadToolSettingsStore"/> class.</summary>
    /// <param name="initial">The settings to start with, or <see langword="null"/> for the defaults.</param>
    public InMemoryWadToolSettingsStore(WadToolSettings? initial = null)
        => _current = initial ?? new WadToolSettings();

    /// <inheritdoc />
    public event EventHandler? Changed;

    /// <inheritdoc />
    public string? FilePath => null;

    /// <inheritdoc />
    public bool HasUnwrittenChanges => false;

    /// <inheritdoc />
    public bool IsReadOnly => false;

    /// <inheritdoc />
    public WadToolSettings Current
    {
        get
        {
            lock (_gate)
                return _current;
        }
    }

    /// <inheritdoc />
    public void Update(Func<WadToolSettings, WadToolSettings> change)
    {
        lock (_gate)
            _current = change(_current);

        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <inheritdoc />
    public PersistedSwitch ReadAgentBridge()
        => Current.AgentBridgeEnabled ? PersistedSwitch.On : PersistedSwitch.Off;

    /// <inheritdoc />
    public void Flush()
    { }
}
