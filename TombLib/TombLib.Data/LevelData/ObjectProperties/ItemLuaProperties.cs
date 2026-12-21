#nullable enable

using System.Collections.Generic;
using TombLib.LuaProperties;
using TombLib.Wad.Catalog;

namespace TombLib.LevelData.ObjectProperties;

/// <summary>
/// The Lua properties of a moveable or a static mesh as the item properties panel shows them: the definitions of the property catalog of its slot, the defaults that its wad gives, and the
/// values that the object holds. An object stores only the values that differ from their defaults.
/// </summary>
public static class ItemLuaProperties
{
    /// <summary>Tells whether the objects of a game version have Lua properties: Tomb Engine and the TRX versions, as the item properties panel shows them.</summary>
    /// <param name="version">The game version.</param>
    /// <returns><see langword="true"/> when the properties count.</returns>
    public static bool IsSupported(TRVersion.Game version)
        => version == TRVersion.Game.TombEngine || version.IsTRX();

    /// <summary>Gets the values that an object holds.</summary>
    /// <param name="item">The object.</param>
    /// <returns>The values of a moveable or a static mesh; <see langword="null"/> for another object.</returns>
    public static LuaPropertyContainer? ValuesOf(ItemInstance item)
        => item switch
        {
            MoveableInstance moveable => moveable.LuaProperties,
            StaticInstance staticMesh => staticMesh.LuaProperties,
            _ => null
        };

    /// <summary>Gets the definitions of the properties of an object from the property catalog of the game version. The TRX versions look up the slot that the moveable stands in for.</summary>
    /// <param name="item">The object.</param>
    /// <param name="settings">The settings of the level, which give the game version.</param>
    /// <returns>The definitions; empty when the catalog defines none for the slot.</returns>
    public static List<LuaPropertyDefinition> Definitions(ItemInstance item, LevelSettings settings)
    {
        TRVersion.Game version = settings.GameVersion;

        return item switch
        {
            MoveableInstance moveable => LuaPropertyCatalog.GetDefinitions(
                ObjectKind.Moveable,
                version == TRVersion.Game.TombEngine ? moveable.WadObjectId.TypeId : TrCatalog.GetSubstituteID(version, moveable.WadObjectId.TypeId),
                version),
            StaticInstance staticMesh => LuaPropertyCatalog.GetDefinitions(ObjectKind.Static, staticMesh.WadObjectId.TypeId, version),
            _ => []
        };
    }

    /// <summary>Gets the defaults that the wad of an object gives its properties, which take the place of the defaults of the catalog.</summary>
    /// <param name="item">The object.</param>
    /// <param name="settings">The settings of the level, which hold the wads.</param>
    /// <returns>The defaults, or <see langword="null"/> when the wads of the level lack the object.</returns>
    public static LuaPropertyContainer? WadDefaults(ItemInstance item, LevelSettings settings)
        => item switch
        {
            MoveableInstance moveable => settings.WadTryGetMoveable(moveable.WadObjectId)?.LuaProperties,
            StaticInstance staticMesh => settings.WadTryGetStatic(staticMesh.WadObjectId)?.LuaProperties,
            _ => null
        };

    /// <summary>Gets the default of a property: the value of the wad when it gives one, otherwise the default of the catalog.</summary>
    /// <param name="definition">The definition of the property.</param>
    /// <param name="wadDefaults">The defaults of the wad (<see cref="WadDefaults"/>).</param>
    /// <returns>The default, as Lua text.</returns>
    public static string DefaultOf(LuaPropertyDefinition definition, LuaPropertyContainer? wadDefaults)
        => wadDefaults?.GetValue(definition.InternalName) ?? definition.DefaultValue ?? LuaValueParser.GetDefaultBoxedValue(definition.Type);

    /// <summary>Gets what an object stores for a value of a property, as the panel stores it: nothing for the default, so the object follows the default if it changes.</summary>
    /// <param name="definition">The definition of the property.</param>
    /// <param name="value">The value as Lua text, or <see langword="null"/> for the default.</param>
    /// <param name="wadDefaults">The defaults of the wad (<see cref="WadDefaults"/>).</param>
    /// <returns>The value to store, or <see langword="null"/> when the object stores none.</returns>
    public static string? StoredValue(LuaPropertyDefinition definition, string? value, LuaPropertyContainer? wadDefaults)
        => value is null || value == DefaultOf(definition, wadDefaults) ? null : value;

    /// <summary>Sets the value of a property of an object, storing it as <see cref="StoredValue"/> says.</summary>
    /// <param name="values">The values of the object.</param>
    /// <param name="definition">The definition of the property.</param>
    /// <param name="value">The value as Lua text, or <see langword="null"/> for the default.</param>
    /// <param name="wadDefaults">The defaults of the wad (<see cref="WadDefaults"/>).</param>
    public static void Set(LuaPropertyContainer values, LuaPropertyDefinition definition, string? value, LuaPropertyContainer? wadDefaults)
    {
        if (StoredValue(definition, value, wadDefaults) is { } stored)
            values.SetValue(definition.InternalName, stored);
        else
            values.Remove(definition.InternalName);
    }
}
