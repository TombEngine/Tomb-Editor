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

    /// <summary>Gets a value indicating whether a change is in <see cref="Current"/> and not in the file, because the write of it failed.</summary>
    bool HasUnwrittenChanges { get; }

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
    /// Reads the settings that the file holds now, with no cache and with the changes of this instance that the file does not hold yet applied: the document that the next write would make. The values
    /// that another instance wrote are in it, and so is only a choice of this instance that its own write has not yet put in the file.
    /// </summary>
    /// <returns>The settings of the file; the current settings for a store that has no file; <see langword="null"/> when the file cannot be read now (it is missing for a moment, in use, damaged or of a newer version).</returns>
    /// <remarks>The agent bridge reads its switch here, so a window in which the user turned it off stops the window that serves (DECISIONS-SUITE G.26).</remarks>
    WadToolSettings? ReadPersisted();

    /// <summary>
    /// Writes the document again when an earlier write failed (the file was locked at the time, for one) and no change has taken it along since. It does nothing when everything is
    /// written, or when the store never writes. It does not throw.
    /// </summary>
    void Flush();
}
