using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace SoundTool.Extensions;

/// <summary>
/// Tells which sounds are selected in the list of SoundTool, and selects others. It can be used on any thread. Selecting does not change the catalog.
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

    /// <summary>
    /// Selects sounds in the list, as clicks do. The window shows the values of the first one. When the search hides one of them, the search is cleared.
    /// </summary>
    /// <param name="sounds">The ids, or an empty list for none.</param>
    /// <exception cref="ArgumentException">The catalog has no sound with one of the ids. The selection stays as it was.</exception>
    /// <exception cref="InvalidOperationException">A window is open over the main window, and it works with the selected sound.</exception>
    /// <example>
    /// Selects the sounds without a sample, so the user can look at them and delete them:
    /// <code>
    /// SoundCatalog content = await catalog.ReadAsync();
    ///
    /// selection.Select([.. content.Sounds.Where(sound =&gt; sound.Samples.Count == 0).Select(sound =&gt; sound.Id)]);
    /// </code>
    /// </example>
    void Select(IReadOnlyList<int> sounds);
}

/// <summary>
/// Tells which sounds are selected now.
/// </summary>
/// <param name="Sounds">The ids, as <see cref="ISoundSelection.Get"/> gives them.</param>
public sealed record SoundSelectionNotice(IReadOnlyList<int> Sounds);
