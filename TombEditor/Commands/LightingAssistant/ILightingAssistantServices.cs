#nullable enable

namespace TombEditor.Commands.LightingAssistant;

/// <summary>
/// The Queries of the lighting assistant: the estimated light of a room per sector (<c>lights.levels</c>) and the rooms that are too dark or flat (<c>lights.check</c>). Both estimate
/// the light with the baking of the editor and the compilers, change nothing (the colors that the editor shows stay as they are) and answer a fingerprint of their values.
/// </summary>
/// <remarks>
/// A slot that names no room, an area outside the room or a page out of range throws <see cref="Nickelony.Toolkit.Commands.CommandInvalidArgumentsException"/>. The answers are bounded:
/// the grids of a room show at most 32 by 32 sectors, and a check answers at most 200 rooms per page, each with an entry of fixed size.
/// </remarks>
public interface ILightingAssistantServices
{
    /// <summary>Estimates the light of a room per sector.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The light levels.</returns>
    RoomLightLevelsResult Levels(RoomLightLevelsArguments arguments);

    /// <summary>Reports the rooms that are too dark or flat.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The report.</returns>
    LightingCheckResult Check(LightingCheckArguments arguments);
}
