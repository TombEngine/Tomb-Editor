using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace SoundTool.Extensions;

/// <summary>
/// Tells which sounds the user selected in the list of SoundTool. It can be used on any thread.
/// Only SoundTool implements it, and a later version can add members.
/// </summary>
/// <remarks>The event is raised on the UI thread, shortly after the change. Several changes in a row can be one notice.</remarks>
public interface ISoundSelection
{
    /// <summary>Raised after other sounds were selected, or the search hid or showed selected ones.</summary>
    event Func<SoundSelectionNotice, Task> Changed;

    /// <summary>
    /// Gets the selected sounds that the list shows, as the Delete button under the list takes them. One that the search hides is not among them, because the user cannot see what would be done to it.
    /// </summary>
    /// <returns>The ids, the sound whose values the window shows first. The list is empty when nothing is selected, and also while the search hides the sound whose values the window shows.</returns>
    IReadOnlyList<int> Get();
}

/// <summary>
/// Tells which sounds are selected now.
/// </summary>
/// <param name="Sounds">The ids, as <see cref="ISoundSelection.Get"/> gives them.</param>
public sealed record SoundSelectionNotice(IReadOnlyList<int> Sounds);
