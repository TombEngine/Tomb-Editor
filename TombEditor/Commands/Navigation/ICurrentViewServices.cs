#nullable enable

namespace TombEditor.Commands.Navigation;

/// <summary>The core of <c>view.current</c>: what the user sees in the 3D view.</summary>
public interface ICurrentViewServices
{
    /// <summary>Reads the camera of the 3D view, what is in its middle, under the pointer and at the asked places, and the faces that fill it. It changes nothing.</summary>
    /// <param name="arguments">The places to ask about and whether to draw a picture.</param>
    /// <returns>The answer with its picture.</returns>
    /// <exception cref="Nickelony.Toolkit.Commands.CommandRefusedException">No 3D view is showing, or the picture cannot be drawn.</exception>
    /// <exception cref="Nickelony.Toolkit.Commands.CommandInvalidArgumentsException">A place is outside the view, or a number is out of its range.</exception>
    CurrentViewAnswer Read(CurrentViewArguments arguments);
}
