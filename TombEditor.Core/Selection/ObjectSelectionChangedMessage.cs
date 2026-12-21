using TombLib.LevelData;

namespace TombEditor.Selection;

/// <summary>
/// Sent on the messenger of the editor after the selected object of the current level session changed. It is sent once per change and never when the same object is selected again.
/// </summary>
/// <param name="Previous">The object before the change, or <see langword="null"/> for none.</param>
/// <param name="Current">
/// The object after the change, or <see langword="null"/> for none. A recipient that needs the latest value reads <see cref="ISelectionService.Object"/>: another recipient may have
/// changed it again.
/// </param>
public sealed record ObjectSelectionChangedMessage(ObjectInstance? Previous, ObjectInstance? Current);
