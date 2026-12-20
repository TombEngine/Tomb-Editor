#nullable enable

using System;

namespace SoundTool.Settings;

/// <summary>Holds the settings of SoundTool and writes each change.</summary>
public interface ISoundToolSettingsStore
{
    /// <summary>Gets the settings as they are now, with every change that was made, whether or not it could be written.</summary>
    SoundToolSettings Current { get; }

    /// <summary>Raised after every change, on the thread that made it, once the new settings are in <see cref="Current"/>.</summary>
    event EventHandler? Changed;

    /// <summary>Changes the settings and writes them.</summary>
    /// <param name="change">Makes the new settings from the current ones.</param>
    /// <remarks>
    /// The change is in <see cref="Current"/> when the call returns, always. A write that fails (the file is locked or unwritable, another instance changed it, or the file
    /// is of a newer version) is logged and does not throw: the change stays in effect until the program ends, and the next change writes the whole document again.
    /// </remarks>
    void Update(Func<SoundToolSettings, SoundToolSettings> change);

    /// <summary>
    /// Reads the switch of the agent bridge that the settings files of earlier versions kept, which now lives in the agent settings of the suite.
    /// </summary>
    /// <returns><see langword="true"/> when the file on the disk says the bridge was on; anything else (missing, unreadable, off) is <see langword="false"/>.</returns>
    bool ReadEarlierAgentSwitch();
}
