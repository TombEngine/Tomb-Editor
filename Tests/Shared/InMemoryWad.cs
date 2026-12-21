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
    {
        if (settings.WadTryGetMoveable(WadMoveableId.Lara) is not null)
            return;

        var wad = new Wad2 { GameVersion = settings.GameVersion };
        wad.Moveables.Add(WadMoveableId.Lara, new WadMoveable(WadMoveableId.Lara));
        settings.Wads.Add(Create(wad));
    }
}
