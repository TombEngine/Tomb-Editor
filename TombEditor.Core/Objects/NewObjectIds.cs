using System.Collections.Generic;
using TombLib.LevelData;

namespace TombEditor.Objects;

/// <summary>Gives new objects the script id or the Lua name that the engine of the level wants every object to have.</summary>
public static class NewObjectIds
{
    /// <summary>Gives the objects that have none a script id or a Lua name. The members of a group get theirs too.</summary>
    /// <param name="level">The level, whose names are taken.</param>
    /// <param name="instances">The objects, which are in rooms of the level.</param>
    public static void Give(Level level, IEnumerable<PositionBasedObjectInstance> instances)
    {
        // The names are read once, and only when an object needs one.
        HashSet<string>? names = null;

        Give(level, instances, ref names);
    }

    private static void Give(Level level, IEnumerable<PositionBasedObjectInstance> instances, ref HashSet<string>? names)
    {
        foreach (PositionBasedObjectInstance instance in instances)
        {
            if (instance is IHasScriptID scripted && level.Settings.Engine.Objects.GivesNewObjectsScriptIds)
            {
                if (scripted.ScriptId is null)
                    scripted.AllocateNewScriptId();
            }
            else if (instance is PositionAndScriptBasedObjectInstance named && named.SupportsLuaName() && string.IsNullOrEmpty(named.LuaName))
            {
                named.AllocateNewLuaName(names ??= level.GetAllLuaNames());
            }

            if (instance is ObjectGroup group)
                Give(level, group, ref names);
        }
    }
}
