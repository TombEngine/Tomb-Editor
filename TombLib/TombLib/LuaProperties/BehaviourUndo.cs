using System;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.LuaProperties
{
    public sealed class BehaviourUndo : UndoRedoInstance
    {
        public BehaviourUndo(WadMoveable wad, MoveableInstance instance, Func<bool> valid, Action changed)
        {
            Valid = valid;
            RedoInstance = () => new BehaviourUndo(wad, instance, valid, changed);

            int? choice = instance == null ? wad.BehaviourID : instance.BehaviourID;
            int? authoredID = instance?.PropertiesBehaviourID;
            var properties = (instance?.LuaProperties ?? wad.LuaProperties).Clone();
            UndoAction = () => {
                if (instance == null)
                {
                    wad.BehaviourID = choice.Value;
                    wad.LuaProperties = properties;
                }
                else
                {
                    instance.BehaviourID = choice;
                    instance.PropertiesBehaviourID = authoredID;
                    instance.LuaProperties = properties;
                }

                changed();
            };
        }
    }
}
