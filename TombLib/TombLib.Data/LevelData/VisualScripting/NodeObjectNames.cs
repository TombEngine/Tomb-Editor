#nullable enable

using System;
using TombLib.Utils;
using TombLib.Wad.Catalog;

namespace TombLib.LevelData.VisualScripting;

/// <summary>The objects that the arguments of the nodes name, for example <c>TEN.Objects.ObjID.LARA</c>.</summary>
public static class NodeObjectNames
{
    /// <summary>Gets the value of an argument with the name that Tomb Engine uses now for the object. The catalog keeps the former names of a slot, which the engine does not know.</summary>
    /// <param name="value">The value of an argument of any kind.</param>
    /// <returns>The value with the current name; the same value when it names no object, or one that the catalog does not know.</returns>
    public static string WithCurrentName(string value)
    {
        const string prefix = LuaSyntax.ObjectIDPrefix + LuaSyntax.Splitter;

        if (!value.StartsWith(prefix, StringComparison.Ordinal))
            return value;

        uint? id = TrCatalog.GetItemIndex(TRVersion.Game.TombEngine, value[prefix.Length..], out bool isMoveable);

        return id is null || !isMoveable ? value : prefix + TrCatalog.GetMoveableName(TRVersion.Game.TombEngine, id.Value);
    }
}
