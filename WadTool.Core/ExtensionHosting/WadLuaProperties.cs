using System.Collections.Generic;
using System.Linq;
using TombLib.Extensions;
using TombLib.LevelData;
using TombLib.LuaProperties;
using TombLib.Wad;
using TombLib.Wad.Catalog;
using WadTool.Extensions;

namespace WadTool.ExtensionHosting;

/// <summary>
/// The Lua properties of the objects of a wad, as the window for them shows them.
/// </summary>
internal static class WadLuaProperties
{
    /// <summary>Gets what the catalog of an engine knows about an object.</summary>
    /// <param name="wadObject">The object.</param>
    /// <param name="version">The game version of the wad.</param>
    /// <returns>The definitions, or none for an object that has no properties.</returns>
    public static IReadOnlyList<LuaPropertyDefinition> GetDefinitions(IWadObject wadObject, TRVersion.Game version) => wadObject switch
    {
        WadMoveable moveable => LuaPropertyCatalog.GetDefinitions(ObjectKind.Moveable, moveable.Id.TypeId, version).FindAll(static definition => definition.IsValid),
        WadStatic wadStatic => LuaPropertyCatalog.GetDefinitions(ObjectKind.Static, wadStatic.Id.TypeId, version).FindAll(static definition => definition.IsValid),
        _ => []
    };

    /// <summary>Gets the values that an object has.</summary>
    /// <param name="wadObject">The object.</param>
    /// <returns>The values, or <see langword="null"/> for an object that cannot have any.</returns>
    public static LuaPropertyContainer? GetValues(IWadObject wadObject) => wadObject switch
    {
        WadMoveable moveable => moveable.LuaProperties,
        WadStatic wadStatic => wadStatic.LuaProperties,
        _ => null
    };

    /// <summary>Reads the properties of an object.</summary>
    /// <param name="wadObject">The object.</param>
    /// <param name="version">The game version of the wad.</param>
    /// <returns>The copies.</returns>
    public static IReadOnlyList<WadLuaProperty> Read(IWadObject wadObject, TRVersion.Game version)
        =>
        [
            .. GetDefinitions(wadObject, version).Select(definition => new WadLuaProperty(
                new LuaPropertyInfo(definition.InternalName, definition.DisplayName, definition.Type.ToString(), definition.GetEffectiveDefault(null))
                {
                    Description = definition.Description,
                    Choices = [.. definition.EnumValues]
                },
                GetValues(wadObject)?.GetValue(definition.InternalName)))
        ];
}
