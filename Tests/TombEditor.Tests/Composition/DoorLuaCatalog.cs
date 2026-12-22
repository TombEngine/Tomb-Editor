using TombLib.LevelData;
using TombLib.LuaProperties;
using TombLib.Wad.Catalog;

namespace TombEditor.Tests.Composition;

/// <summary>
/// Gives the door of the fixture (moveable 10, which the property catalog of Tomb Engine leaves without properties) Lua properties for a while, so the Lua property cores have something
/// to set. The catalog is shared by the process, so every use puts back what was there.
/// </summary>
internal static class DoorLuaCatalog
{
    private static readonly LuaPropertyObjectKey s_key = new(ObjectKind.Moveable, 10);

    /// <summary>Gets a whole-number property from 0 to 10 with the default 5.</summary>
    public static LuaPropertyDefinition Speed
        => new() { InternalName = "Speed", DisplayName = "Speed", Type = LuaPropertyType.Int, DefaultValue = "5", MinValue = 0, MaxValue = 10 };

    /// <summary>Puts definitions in the catalog for the door until the scope is disposed.</summary>
    /// <param name="definitions">The definitions.</param>
    /// <returns>The scope, which restores the catalog.</returns>
    public static IDisposable Use(params LuaPropertyDefinition[] definitions)
    {
        Dictionary<LuaPropertyObjectKey, List<LuaPropertyDefinition>> catalog = LuaPropertyCatalog.GetCatalog(TRVersion.Game.TombEngine);
        bool had = catalog.TryGetValue(s_key, out List<LuaPropertyDefinition>? original);

        catalog[s_key] = [.. definitions];

        return new Restore(() =>
        {
            if (had)
                catalog[s_key] = original!;
            else
                catalog.Remove(s_key);
        });
    }

    private sealed class Restore(Action restore) : IDisposable
    {
        private Action? _restore = restore;

        public void Dispose()
        {
            _restore?.Invoke();
            _restore = null;
        }
    }
}
