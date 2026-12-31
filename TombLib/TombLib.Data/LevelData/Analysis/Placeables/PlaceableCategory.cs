#nullable enable

namespace TombLib.LevelData.Analysis.Placeables;

/// <summary>
/// What an object of the wads is for in a level, as the catalogs tell it (see <see cref="PlaceableCategories"/>).
/// </summary>
public enum PlaceableCategory
{
    /// <summary>Lara herself.</summary>
    Lara,

    /// <summary>A creature that fights Lara: the engine catalog says so, or the property catalog of Tomb Engine gives it enemy parameters.</summary>
    Enemy,

    /// <summary>An item that Lara picks up: a weapon, ammunition, a medipack or another inventory item.</summary>
    Pickup,

    /// <summary>A key that opens a key hole.</summary>
    KeyItem,

    /// <summary>A puzzle item that goes into a puzzle hole.</summary>
    PuzzleItem,

    /// <summary>A key hole, which a key item opens.</summary>
    KeyHole,

    /// <summary>A puzzle hole, empty or done, which takes a puzzle item.</summary>
    PuzzleHole,

    /// <summary>A switch, lever or other object that Lara uses to set off triggers.</summary>
    Switch,

    /// <summary>A door or trapdoor.</summary>
    Door,

    /// <summary>A trap: the engine catalog says so, the property catalog of Tomb Engine gives it trap parameters, or the name of its slot is in a trap family (spikes, blades, darts, rolling balls and boulders, saws, pendulums, hammers).</summary>
    Trap,

    /// <summary>A vehicle: the engine catalog says so, or the property catalog of Tomb Engine gives it vehicle parameters.</summary>
    Vehicle,

    /// <summary>An AI object: an invisible marker that steers the enemies.</summary>
    AiObject,

    /// <summary>A static mesh that Lara can shatter.</summary>
    Shatterable,

    /// <summary>An object that the engine uses internally (animations of Lara, mesh swaps, distant meshes): the catalog hides it, and it is not placed in rooms.</summary>
    Internal,

    /// <summary>Any other object: scenery, a sprite sequence, or an object that the catalogs say nothing about.</summary>
    Other
}
