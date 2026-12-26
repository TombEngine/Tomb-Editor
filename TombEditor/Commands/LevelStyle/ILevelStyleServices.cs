#nullable enable

namespace TombEditor.Commands.LevelStyle;

/// <summary>
/// The Query that measures the proportions of the level (<c>level.style</c>): how large its rooms are, how its floors and ceilings are broken up, its platforms, textures and lights, each
/// beside the range over the sample levels of a design guide. It informs only: it changes nothing and is no check.
/// </summary>
/// <remarks>A style that is no design guide throws <see cref="Nickelony.Toolkit.Commands.CommandInvalidArgumentsException"/>, which names the guides there are.</remarks>
public interface ILevelStyleServices
{
    /// <summary>Measures the level.</summary>
    /// <param name="arguments">The style.</param>
    /// <returns>The numbers.</returns>
    LevelStyleResult Measure(LevelStyleArguments arguments);
}
