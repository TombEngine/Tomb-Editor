using System.Linq;
using TombLib.Wad;

namespace TombEditor.Picks;

/// <summary>
/// Helpers over <see cref="IPickService"/>.
/// </summary>
public static class PickServiceExtensions
{
    /// <summary>Gets the first of the chosen items that is a moveable or a static, which the item browser shows.</summary>
    /// <param name="picks">The picks.</param>
    /// <returns>The object, or <see langword="null"/> when none is chosen.</returns>
    public static IWadObject? GetFirstWadObject(this IPickService picks)
        => picks.ChosenItems.FirstOrDefault(static item => item is WadMoveable or WadStatic);
}
