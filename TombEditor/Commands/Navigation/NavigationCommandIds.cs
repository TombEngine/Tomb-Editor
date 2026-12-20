#nullable enable

namespace TombEditor.Commands.Navigation;

/// <summary>
/// The ids of the commands that move the view of the editor, so the user can follow what an agent is doing.
/// </summary>
public static class NavigationCommandIds
{
    /// <summary>Selects a room, an area of its sectors or an object, and moves the camera of the 3D view to it (<see cref="FocusArguments"/>, answering <see cref="FocusResult"/>).</summary>
    public const string Focus = "view.focus";
}
