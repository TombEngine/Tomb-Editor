#nullable enable

namespace TombEditor.Features.Dialogs.EventSetEditor;

/// <summary>Where a dragged row of the event-set tree goes, seen from the row under the cursor.</summary>
public enum SetDropPlace
{
    /// <summary>Into the folder, or to the end of the top level when there is no row.</summary>
    Into,

    /// <summary>Beside the row, right above it.</summary>
    Before,

    /// <summary>Beside the row, right below it.</summary>
    After
}
