using System.Collections.Generic;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;

namespace TombEditor.Picks;

/// <summary>
/// What the user picked in one level beside the selection: the texture to apply, the items chosen in the item browser, the bookmarked object, the color last used from the
/// palette, and the flyby sequence that the flyby timeline shows. One instance belongs to one level session; it starts with no texture, no items, no bookmark, the default
/// palette color and no flyby sequence.
/// </summary>
/// <remarks>
/// A change is committed first and then announced on the messenger of the program (<see cref="SelectedTextureChangedMessage"/>, <see cref="ChosenItemsChangedMessage"/>,
/// <see cref="BookmarkChangedMessage"/>, <see cref="PaletteColorChangedMessage"/>, <see cref="FlybySequenceChangedMessage"/>), once per change and never for a value equal to the one before. The values can be read on any
/// thread; the changes are made on the UI thread. Once its session ends, the service keeps its last
/// values and ignores every change.
/// </remarks>
public interface IPickService
{
    /// <summary>Gets the texture area that painting applies, or <see cref="TextureArea.None"/>.</summary>
    TextureArea Texture { get; }

    /// <summary>Gets the wad objects and imported geometries that the user chose in the browsers; the list is empty when none is chosen.</summary>
    IReadOnlyList<IWadObject> ChosenItems { get; }

    /// <summary>Gets the bookmarked object, or <see langword="null"/> for none. An object that left the level since it was bookmarked reads as none.</summary>
    ObjectInstance? Bookmark { get; }

    /// <summary>Gets the color that the user last used from the palette, which a new light takes.</summary>
    ColorC PaletteColor { get; }

    /// <summary>Gets the flyby sequence that the flyby timeline shows, which pasted flyby cameras join, or <see langword="null"/> for none.</summary>
    ushort? FlybySequence { get; }

    /// <summary>Sets the texture area that painting applies.</summary>
    /// <param name="texture">The texture area, or <see cref="TextureArea.None"/> for none.</param>
    void SelectTexture(TextureArea texture);

    /// <summary>Sets the chosen items; the same items in the same order again change nothing.</summary>
    /// <param name="items">The items, or <see langword="null"/> or an empty list for none.</param>
    void ChooseItems(IEnumerable<IWadObject>? items);

    /// <summary>Bookmarks an object, in place of the one bookmarked before.</summary>
    /// <param name="instance">The object, or <see langword="null"/> to remove the bookmark.</param>
    void SetBookmark(ObjectInstance? instance);

    /// <summary>Records the color that the user last used from the palette.</summary>
    /// <param name="color">The color.</param>
    void UsePaletteColor(ColorC color);

    /// <summary>Records the flyby sequence that the flyby timeline shows.</summary>
    /// <param name="sequence">The number of the sequence, or <see langword="null"/> for none.</param>
    void SelectFlybySequence(ushort? sequence);

    /// <summary>Announces the texture of the level that the texture panel shows now (<see cref="LevelTextureShownMessage"/>), from which the palette can take its colors.</summary>
    /// <param name="texture">The texture, or <see langword="null"/> when the panel shows none.</param>
    void AnnounceShownTexture(LevelTexture? texture);

    /// <summary>Takes an object that was removed from the level out of the picks: a bookmark on it is removed.</summary>
    /// <param name="removed">The object that was removed.</param>
    void Forget(ObjectInstance removed);
}
