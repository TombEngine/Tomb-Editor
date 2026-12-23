using TombLib.LevelData;
using TombLib.Wad;

namespace TestSupport;

/// <summary>Attaches WAD data without loading a file or invoking the editor resource dialogs.</summary>
internal static class InMemoryWad
{
    public static ReferencedWad Create(Wad2 wad)
    {
        var property = typeof(ReferencedWad).GetProperty(nameof(ReferencedWad.Wad))
            ?? throw new MissingMemberException(nameof(ReferencedWad), nameof(ReferencedWad.Wad));
        var result = new ReferencedWad();
        property.SetValue(result, wad);
        return result;
    }

    /// <summary>Adds a wad that holds Lara (moveable 0) to the level, unless one of its wads has her already.</summary>
    /// <param name="settings">The settings of the level.</param>
    public static void AddLara(LevelSettings settings)
        => AddMoveable(settings, WadMoveableId.Lara);

    /// <summary>Adds a wad that holds an empty moveable to the level, unless one of its wads has it already.</summary>
    /// <param name="settings">The settings of the level.</param>
    /// <param name="id">The moveable.</param>
    public static void AddMoveable(LevelSettings settings, WadMoveableId id)
    {
        if (settings.WadTryGetMoveable(id) is not null)
            return;

        var wad = new Wad2 { GameVersion = settings.GameVersion };
        wad.Moveables.Add(id, new WadMoveable(id));
        settings.Wads.Add(Create(wad));
    }
}
