#nullable enable

using System;

namespace WadTool.Settings;

/// <summary>Holds the settings of WadTool and writes each change.</summary>
public interface IWadToolSettingsStore
{
    /// <summary>Gets the settings as they are now, with every change that was made, whether or not it could be written.</summary>
    WadToolSettings Current { get; }

    /// <summary>Gets the path of the settings file, or <see langword="null"/> for a store that has none.</summary>
    string? FilePath { get; }

    /// <summary>Gets a value indicating whether a change is in <see cref="Current"/> and not in the file, because the write of it failed. It is diagnostic: the agent bridge does not read it.</summary>
    bool HasUnwrittenChanges { get; }

    /// <summary>Gets a value indicating whether the store never writes in this session, because the file is of a newer version or cannot be read.</summary>
    bool IsReadOnly { get; }

    /// <summary>Raised after every change, on the thread that made it, once the new settings are in <see cref="Current"/>.</summary>
    event EventHandler? Changed;

    /// <summary>Changes the settings and writes them.</summary>
    /// <param name="change">Makes the new settings from the current ones.</param>
    /// <remarks>
    /// The change is in <see cref="Current"/> when the call returns, always. A write that fails (the file is locked or unwritable, another instance changed it, or the file
    /// is of a newer version) is logged and does not throw: the change stays in effect until the program ends, and the next change writes the whole document again.
    /// <paramref name="change"/> may run more than once, so it must make its new settings from its argument alone.
    /// </remarks>
    void Update(Func<WadToolSettings, WadToolSettings> change);

    /// <summary>
    /// Reads the switch of the agent bridge from the file as it is on the disk now: fresh, with no cache and without the unwritten changes of this instance.
    /// </summary>
    /// <returns>
    /// <see cref="PersistedSwitch.On"/> or <see cref="PersistedSwitch.Off"/> when the file says so; the current setting for a store that has no file;
    /// <see cref="PersistedSwitch.Unreadable"/> when the file is missing, in use, damaged or of a newer version.
    /// </returns>
    /// <remarks>The agent bridge decides on this before every approval and every run, and goes ahead only on <see cref="PersistedSwitch.On"/> (DECISIONS-SUITE G.32).</remarks>
    PersistedSwitch ReadAgentBridge();

    /// <summary>
    /// Writes the document again when an earlier write failed (the file was locked at the time, for one) and no change has taken it along since. It does nothing when everything is
    /// written, or when the store never writes. It does not throw. A retry that wrote raises <see cref="Changed"/>, because the merge may have brought values of another instance.
    /// </summary>
    void Flush();
}

/// <summary>What the settings file says about the agent bridge, as a fresh read of the disk finds it.</summary>
public enum PersistedSwitch
{
    /// <summary>The file cannot be read now: it is missing, in use, damaged or of a newer version. It is never "on".</summary>
    Unreadable,

    /// <summary>The file says that the bridge is off.</summary>
    Off,

    /// <summary>The file says that the bridge is on.</summary>
    On
}
