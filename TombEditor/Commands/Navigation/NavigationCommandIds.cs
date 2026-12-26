#nullable enable

namespace TombEditor.Commands.Navigation;

/// <summary>
/// The ids of the commands of the view: the focus that moves the view of the editor, so the user can follow what an agent is doing, the read of what the user has selected, and the look
/// that shows the agent the level, and the read of what the user sees.
/// </summary>
public static class NavigationCommandIds
{
    /// <summary>Selects a room, an area of its sectors or an object, and moves the camera of the 3D view to it (<see cref="FocusArguments"/>, answering <see cref="FocusResult"/>).</summary>
    public const string Focus = "view.focus";

    /// <summary>Reads what the user sees in the 3D view now, with a picture when it is asked for (<see cref="CurrentViewArguments"/>, answering <see cref="CurrentViewResult"/>).</summary>
    public const string Current = "view.current";

    /// <summary>Draws a picture of the level offscreen with a camera of its own and attaches it to the answer (<see cref="LookArguments"/>, answering <see cref="LookResult"/>).</summary>
    public const string Look = "view.look";

    /// <summary>Reads what the user has selected now, without changing it (no arguments, answering <see cref="SelectionResult"/>).</summary>
    public const string Selection = "view.selection";
}
