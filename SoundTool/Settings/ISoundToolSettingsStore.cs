#nullable enable

using System;

namespace SoundTool.Settings;

/// <summary>Holds the settings of SoundTool and writes each change.</summary>
public interface ISoundToolSettingsStore
{
    /// <summary>Gets the settings as they are now.</summary>
    SoundToolSettings Current { get; }

    /// <summary>Changes the settings and writes them.</summary>
    /// <param name="change">Makes the new settings from the current ones.</param>
    /// <remarks>A failed write is logged and does not throw: the change stays in effect until the program ends.</remarks>
    void Update(Func<SoundToolSettings, SoundToolSettings> change);
}
