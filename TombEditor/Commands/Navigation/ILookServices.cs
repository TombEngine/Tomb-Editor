#nullable enable

namespace TombEditor.Commands.Navigation;

/// <summary>
/// The core of <c>view.look</c>: a picture of the level drawn offscreen with a camera of its own. It reads the level and changes nothing, neither the level nor the view and the selection of the user.
/// </summary>
public interface ILookServices
{
    /// <summary>Draws a look at the level.</summary>
    /// <param name="arguments">The camera, the size of the picture and what is drawn.</param>
    /// <returns>The answer and the picture.</returns>
    /// <exception cref="Nickelony.Toolkit.Commands.CommandInvalidArgumentsException">The arguments name no camera or more than one, something that does not exist, or a value out of its range.</exception>
    /// <exception cref="CommandRefusedException">The graphics device of the editor is not available.</exception>
    LookAnswer Look(LookArguments arguments);
}
