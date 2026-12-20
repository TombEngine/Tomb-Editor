#nullable enable

namespace TombEditor.Commands.Navigation;

/// <summary>
/// The ids of the commands of the view: the focus that moves the view of the editor, so the user can follow what an agent is doing, and the look that shows the agent the level.
/// </summary>
public static class NavigationCommandIds
{
    /// <summary>Selects a room, an area of its sectors or an object, and moves the camera of the 3D view to it (<see cref="FocusArguments"/>, answering <see cref="FocusResult"/>).</summary>
    public const string Focus = "view.focus";

    /// <summary>Draws a picture of the level offscreen with a camera of its own and attaches it to the answer (<see cref="LookArguments"/>, answering <see cref="LookResult"/>).</summary>
    public const string Look = "view.look";
}
