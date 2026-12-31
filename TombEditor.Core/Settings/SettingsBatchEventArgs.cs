using System;
using System.Collections.Generic;

namespace TombEditor.Settings;

/// <summary>
/// Describes one change of the settings: every setting that one write, one batch or one reload changed.
/// </summary>
/// <param name="ids">The flat ids of the settings that changed, in the order of their notices.</param>
public sealed class SettingsBatchEventArgs(IReadOnlyList<string> ids) : EventArgs
{
    /// <summary>
    /// Gets the flat ids of the settings that changed.
    /// </summary>
    public IReadOnlyList<string> Ids { get; } = ids;
}
