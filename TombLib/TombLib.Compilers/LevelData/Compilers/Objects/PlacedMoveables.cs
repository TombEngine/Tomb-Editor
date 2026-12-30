#nullable enable

using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.LevelData.Compilers.Objects;

/// <summary>Tells which placed moveables a level file gets: the ones that a wad of the level has, and one Lara, because several crash the game. It warns about each of the others.</summary>
/// <param name="settings">The level settings.</param>
/// <param name="progressReporter">Takes the warnings.</param>
internal sealed class PlacedMoveables(LevelSettings settings, IProgressReporter progressReporter)
{
    private bool _laraPlaced;

    /// <summary>Finds the moveable of the wads that a placed one shows. It is called once for each, in the order of the level file.</summary>
    /// <param name="instance">The placed moveable.</param>
    /// <returns>The moveable, or <see langword="null"/> when the level file does not get it.</returns>
    public WadMoveable? Take(MoveableInstance instance)
    {
        if (settings.WadTryGetMoveable(instance.WadObjectId) is not { } moveable)
        {
            progressReporter.ReportWarn("Moveable '" + instance + "' was not included in the level because it is missing the *.wad file.");
            return null;
        }

        if (moveable.Id.TypeId != 0)
            return moveable;

        if (_laraPlaced)
        {
            progressReporter.ReportWarn("Extra Lara was found and removed from room " + instance.Room + " to prevent crashes. Please use only one Lara in level.");
            return null;
        }

        _laraPlaced = true;

        return moveable;
    }
}
