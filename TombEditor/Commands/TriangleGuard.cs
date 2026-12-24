#nullable enable

using Nickelony.Toolkit.Commands;
using System.Collections.Generic;
using System.Linq;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEditing;
using TombLib.Utils;

namespace TombEditor.Commands;

/// <summary>
/// Keeps one run of an agent command from making triangles, floors and ceilings that are not square, where the level is without them: the builder wants only square ones
/// (<see cref="LevelSettings.OnlySquareSurfaces"/>), or the engine has no triangles. One argument allows them for the run. The commands of the menu and the keys use <see cref="None"/>.
/// </summary>
internal sealed class TriangleGuard
{
    /// <summary>The description of the argument that allows triangles, one text for every command that has it.</summary>
    public const string AllowDescription =
        "Only for triangles that the user asked for, for example where the player cannot go: true lets this one call make floors and ceilings that are not square, although the level is without "
        + "them (rules.get triangles). The answer then lists the sectors that got them. Never use it to get round a refusal.";

    /// <summary>The description of the list of the sectors that got triangles, one text for every answer that has it.</summary>
    public const string ListDescription =
        "With allowTriangles: the floors and ceilings that were square before this run and are not now, so you can tell the user where they are. Null without allowTriangles.";

    /// <summary>The most surfaces that a refusal names.</summary>
    private const int MaxNamed = 8;

    /// <summary>The guard of a run that may make every shape.</summary>
    public static readonly TriangleGuard None = new(null, false);

    private readonly Level? _level;
    private readonly bool _isAllowed;

    private SquareSurfaces? _before;
    private List<SurfacePlace> _found = [];

    private TriangleGuard(Level? level, bool isAllowed)
    {
        _level = level;
        _isAllowed = isAllowed;
    }

    /// <summary>Gets the surfaces that got triangles, for the answer of the run, or <see langword="null"/> when the run was not told that it may make them.</summary>
    public IReadOnlyList<TriangleSector>? Made
        => _isAllowed && _level is { } level
            ? [.. Found(level)]
            : null;

    private bool IsWatching
        => _level is { } level && (_isAllowed || ReasonAgainst(level) is not null);

    /// <summary>Makes the guard of a run of an agent.</summary>
    /// <param name="level">The level.</param>
    /// <param name="allowTriangles">Whether the agent was told to make triangles.</param>
    /// <returns>The guard, for this run only.</returns>
    public static TriangleGuard Of(Level level, bool allowTriangles)
        => new(level, allowTriangles);

    /// <summary>Remembers the rooms before the run changes them.</summary>
    /// <param name="rooms">The rooms that the run can change.</param>
    public void Watch(IEnumerable<Room> rooms)
        => _before = IsWatching ? new SquareSurfaces(rooms) : null;

    /// <summary>Looks at the remembered rooms after the change.</summary>
    /// <exception cref="CommandRefusedException">The run made triangles that nobody allowed; the caller has to take the change back.</exception>
    public void Check()
    {
        if (_before is not null)
            Accept(_before.FindNewTriangles());
    }

    /// <summary>Looks at one room after the change.</summary>
    /// <param name="room">The room, which may be new.</param>
    /// <param name="offset">How far the sectors of the room moved by the change.</param>
    /// <exception cref="CommandRefusedException">The run made triangles that nobody allowed; the caller has to take the change back.</exception>
    public void Check(Room room, VectorInt2 offset)
    {
        if (_before is not null)
            Accept(_before.FindNewTriangles(room, offset));
    }

    private void Accept(IEnumerable<SurfacePlace> triangles)
    {
        _found = [.. triangles];

        if (_isAllowed || _found.Count == 0 || _level is not { } level || ReasonAgainst(level) is not { } reason)
            return;

        IEnumerable<string> named = Found(level).Take(MaxNamed)
            .Select(static place => $"the {(place.Surface == SectorLayer.Ceiling ? "ceiling" : "floor")} of ({place.X}, {place.Z}) in room {place.Room}");
        string more = _found.Count > MaxNamed ? $" and {_found.Count - MaxNamed} more" : string.Empty;

        throw new CommandRefusedException(
            $"This would make triangles, floors or ceilings that are not square: {string.Join(", ", named)}{more}. {reason} "
            + "Keep the four corners of every floor and ceiling in one plane, without a diagonal step or a diagonal wall. Nothing was changed. "
            + "Pass allowTriangles: true only when the user asked for triangles here, for example where the player cannot go.",
            PopupType.Info);
    }

    private IEnumerable<TriangleSector> Found(Level level)
        => _found.Select(place => new TriangleSector(RoomLookup.GetSlot(level, place.Room), place.X, place.Z, place.IsCeiling ? SectorLayer.Ceiling : SectorLayer.Floor));

    // Why agents make no triangles in the level, or null where they may.
    private static string? ReasonAgainst(Level level)
    {
        if (!level.Settings.Engine.Sectors.HasTriangles)
        {
            return $"{level.Settings.Engine.Name} has no triangles in its collision: the game takes one slope for the whole sector, so Lara would stand above or below what is drawn, "
                + "and a diagonal wall would not stop her.";
        }

        return level.Settings.OnlySquareSurfaces
            ? "The builder ticked the box \"Only square floors and ceilings (no triangles)\" in the level settings."
            : null;
    }
}
