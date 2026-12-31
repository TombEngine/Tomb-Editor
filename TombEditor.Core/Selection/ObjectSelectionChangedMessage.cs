using TombLib.LevelData;

namespace TombEditor.Selection;

/// <summary>
/// Sent on the messenger of the program after the selected object of the current level session changed, or the objects that are selected with it (<see cref="ISelectionService.Objects"/>), and
/// then the object before and after can be the same. It is sent once per change and never when the same objects are selected again.
/// </summary>
/// <param name="Previous">The object before the change, or <see langword="null"/> for none.</param>
/// <param name="Current">
/// The object after the change, or <see langword="null"/> for none. A recipient that needs the latest value reads <see cref="ISelectionService.Object"/>: another recipient may have
/// changed it again.
/// </param>
public sealed record ObjectSelectionChangedMessage(ObjectInstance? Previous, ObjectInstance? Current);
