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
}
