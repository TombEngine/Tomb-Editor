#nullable enable

namespace TombEditor.Commands.Navigation;

/// <summary>
/// The cores of the Navigation commands: what <c>view.focus</c> runs. They change the selection and the view of the user on purpose, and never the level.
/// </summary>
public interface INavigationServices
{
    /// <summary>Selects a room, an area of its sectors or an object, and moves the camera of the 3D view to it.</summary>
    /// <param name="arguments">A room with an optional area, or an object.</param>
    /// <returns>What is selected now and where the camera looks.</returns>
    /// <exception cref="Nickelony.Toolkit.Commands.CommandInvalidArgumentsException">The arguments name no room, both a room and an object, an area without a room, or something that does not exist.</exception>
    FocusResult Focus(FocusArguments arguments);
}
