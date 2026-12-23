#nullable enable

using System.Globalization;
using System.Text.RegularExpressions;
using TombLib.LevelData.Analysis.Placeables;
using TombLib.Wad.Catalog;

namespace TombLib.LevelData.Analysis.Playability;

/// <summary>Whether a quest object belongs to the keys or to the puzzle items.</summary>
public enum QuestFamily
{
    /// <summary>A key and its key hole.</summary>
    Key,

    /// <summary>A puzzle item and its puzzle hole.</summary>
    Puzzle
}

/// <summary>What a quest object is in its family.</summary>
public enum QuestRole
{
    /// <summary>The item Lara picks up and uses.</summary>
    Item,

    /// <summary>One of two pieces that Lara combines into the item.</summary>
    Piece,

    /// <summary>The hole that takes the item.</summary>
    Hole,

    /// <summary>A hole that holds its item already, so it takes nothing.</summary>
    Done
}

/// <summary>
/// A key or puzzle object read from the slot names of the catalogs: its family, its role and its number, so that a hole is paired with the item it takes (<c>KEY_HOLE2</c> takes
/// <c>KEY_ITEM2</c>, <c>PUZZLE_HOLE3</c> takes <c>PUZZLE_ITEM3</c>, which Lara also gets by combining <c>PUZZLE_ITEM3_COMBO1</c> and <c>PUZZLE_ITEM3_COMBO2</c>).
/// </summary>
/// <remarks>
/// The engines pair a hole with the key of the same number (<c>Object_FindReceptacleKey</c> in TRX <c>game/objects/common.c</c>, which <c>Keyhole_Trigger</c> and the puzzle hole of
/// <c>game/objects/general/puzzle_hole.c</c> use). Every engine is read through the Tomb Engine slot that its catalog maps the object to, as <see cref="PlaceableCategories"/> does, so the
/// numbers are the same in every engine. An object whose catalog maps it to no Tomb Engine slot is read by its own name; when neither name is in the families, the object is no quest object.
/// </remarks>
/// <param name="Family">Key or puzzle.</param>
/// <param name="Role">Item, piece, hole or filled hole.</param>
/// <param name="Number">The number of the item, from 1.</param>
/// <param name="Piece">For a piece, which of the two it is (1 or 2); otherwise 0.</param>
public sealed record QuestItem(QuestFamily Family, QuestRole Role, int Number, int Piece)
{
    private static readonly Regex s_slotName = new(@"^(KEY|PUZZLE)_(ITEM|HOLE|DONE)_?(\d+)(?:_COMBO(\d+))?$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>Gets the item that a hole takes, or that a piece makes, or the item itself.</summary>
    public QuestItem Taken
        => this with { Role = QuestRole.Item, Piece = 0 };

    /// <summary>Reads what a moveable of a game version is as a quest object.</summary>
    /// <param name="version">The game version of the level.</param>
    /// <param name="id">The slot id of the moveable.</param>
    /// <returns>The quest object, or <see langword="null"/> when the moveable is none.</returns>
    public static QuestItem? Of(TRVersion.Game version, uint id)
    {
        string name = PlaceableCategories.TombEngineSlotOf(version, id) ?? TrCatalog.GetMoveableName(version.Native(), id);

        return Parse(name);
    }

    /// <summary>Reads a slot name as a quest object.</summary>
    /// <param name="slotName">The name of the slot, for example <c>KEY_HOLE2</c> or <c>PUZZLE_ITEM1_COMBO2</c>.</param>
    /// <returns>The quest object, or <see langword="null"/> when the name is in neither family.</returns>
    public static QuestItem? Parse(string slotName)
    {
        Match match = s_slotName.Match(slotName.ToUpperInvariant());

        if (!match.Success)
            return null;

        QuestFamily family = match.Groups[1].Value == "KEY" ? QuestFamily.Key : QuestFamily.Puzzle;
        int number = int.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture);
        bool isPiece = match.Groups[4].Success;

        QuestRole role = match.Groups[2].Value switch
        {
            "HOLE" => QuestRole.Hole,
            "DONE" => QuestRole.Done,
            _ => isPiece ? QuestRole.Piece : QuestRole.Item
        };

        if (isPiece && role != QuestRole.Piece)
            return null;

        return new QuestItem(family, role, number, isPiece ? int.Parse(match.Groups[4].Value, CultureInfo.InvariantCulture) : 0);
    }

    /// <summary>Gets the Tomb Engine slot name of the object, for example <c>KEY_ITEM2</c>, <c>PUZZLE_HOLE1</c> or <c>PUZZLE_ITEM3_COMBO1</c>.</summary>
    /// <returns>The name.</returns>
    public override string ToString()
    {
        string family = Family == QuestFamily.Key ? "KEY" : "PUZZLE";

        return Role switch
        {
            QuestRole.Hole => $"{family}_HOLE{Number}",
            QuestRole.Done => $"{family}_DONE{Number}",
            QuestRole.Piece => $"{family}_ITEM{Number}_COMBO{Piece}",
            _ => $"{family}_ITEM{Number}"
        };
    }
}
