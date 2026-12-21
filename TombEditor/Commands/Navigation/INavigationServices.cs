#nullable enable

namespace TombEditor.Commands.Navigation;

/// <summary>
/// The cores of the Navigation commands: what <c>view.focus</c> runs, which changes the selection and the view of the user on purpose and never the level, and what
/// <c>view.selection</c> reads, which changes nothing.
/// </summary>
public interface INavigationServices
{
    /// <summary>Selects a room, an area of its sectors or an object, and moves the camera of the 3D view to it.</summary>
    /// <param name="arguments">A room with an optional area, or an object.</param>
    /// <returns>What is selected now and where the camera looks.</returns>
    /// <exception cref="Nickelony.Toolkit.Commands.CommandInvalidArgumentsException">The arguments name no room, both a room and an object, an area without a room, or something that does not exist.</exception>
    FocusResult Focus(FocusArguments arguments);

    /// <summary>Reads what the user has selected now: the selected rooms, the selected sectors of the selected room and the selected object. It changes nothing.</summary>
    /// <returns>The selection, in the shape of the answer of <see cref="Focus"/>.</returns>
    SelectionResult Selection();
}
