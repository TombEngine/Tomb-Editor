#nullable enable

using TombLib.LevelData;

namespace TombEditor.Services;

/// <summary>
/// The level document as the undo history of a level session restores through it: the change notices and the lighting of rooms (<see cref="IEditorChanges"/>), and the apply
/// of level settings. <see cref="Editor"/> implements it, because the document and its notices are still the editor's.
/// </summary>
public interface ILevelDocument : IEditorChanges
{
    /// <summary>Applies new settings to the level and raises the events of what they changed.</summary>
    /// <param name="newSettings">The settings.</param>
    void UpdateLevelSettings(LevelSettings newSettings);
}
