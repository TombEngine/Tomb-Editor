#nullable enable

namespace TombEditor.Events;

/// <summary>
/// Carries an event that no service announces (<see cref="Editor.RaiseEvent"/>) to the subscribers of the events of the editor: the start of the program, the flight of the camera
/// and the requests to the main window. Nobody else hears it.
/// </summary>
/// <param name="Event">The event.</param>
internal sealed record EditorEventMessage(IEditorEvent Event);
