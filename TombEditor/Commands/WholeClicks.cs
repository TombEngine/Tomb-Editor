#nullable enable

using Nickelony.Toolkit.Commands;
using TombLib.LevelData;
using TombLib.LevelData.Building;
using TombLib.LevelData.Engines;

namespace TombEditor.Commands;

/// <summary>
/// The check that the agent commands share for heights of floors, ceilings and rooms: whole clicks in the engines whose collision holds heights in clicks
/// (<see cref="SectorRules.HeightGrain"/>), unless the agent says that an offset is meant for looks. The commands of the menu and the keys do not call it.
/// </summary>
internal static class WholeClicks
{
    /// <summary>The description of the argument that allows an offset, one text for every command that has it.</summary>
    public const string OffsetDescription =
        "Only for the engines before Tomb Engine, whose collision knows heights in whole clicks (256 units) only: true says that a height off the clicks is wanted for its looks, for example deep "
        + "snow that Lara's feet sink into. The surface is then drawn at that height and collides at a whole click. Without it such a height is refused. Not needed in Tomb Engine.";

    /// <summary>Checks that a height, or a change of one, is a whole number of clicks where the engine of the level needs it.</summary>
    /// <param name="level">The level.</param>
    /// <param name="value">The height or the change, in units.</param>
    /// <param name="what">What the value is, for the message.</param>
    /// <param name="visualOffset">Whether the agent wants the offset for its looks.</param>
    /// <exception cref="CommandInvalidArgumentsException">The value is not a whole number of clicks.</exception>
    public static void Require(Level level, int value, string what, bool visualOffset)
    {
        if (visualOffset || BuildSite.GrainProblem(value, level.Settings.Engine.Sectors.HeightGrain, what) is not { } problem)
            return;

        throw new CommandInvalidArgumentsException(problem + " Pass visualOffset: true only when the offset is wanted for its looks, such as deep snow that Lara's feet sink into.");
    }
}
