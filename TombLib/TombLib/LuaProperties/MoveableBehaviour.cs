using System.Collections.Generic;
using TombLib.LevelData;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TombLib.LuaProperties
{
    public sealed class MoveableBehaviour
    {
        private const TRVersion.Game Game = TRVersion.Game.TombEngine;

        public int ID { get; }
        public int WadID { get; }
        public List<LuaPropertyDefinition> Definitions => GetDefinitions(ID);
        public LuaPropertyContainer WadOverrides { get; }
        public LuaPropertyContainer LocalOverrides { get; }

        private MoveableBehaviour(WadMoveable wad, MoveableInstance instance)
        {
            WadID = EffectiveID(wad, null);
            ID = EffectiveID(wad, instance?.BehaviourID);
            WadOverrides = ID == WadID ? wad.LuaProperties : new LuaPropertyContainer();
            LocalOverrides = instance?.LuaProperties ?? new LuaPropertyContainer();

            // Compilation and previews must not mutate the level, even after an external WAD change.
            if (instance != null && IsStale(instance, ID))
            {
                LocalOverrides = LocalOverrides.Clone();
                RemoveOverrides(LocalOverrides, AuthoredID(instance), ID);
            }
        }

        public static MoveableBehaviour Resolve(WadMoveable wad, MoveableInstance instance = null) => new(wad, instance);

        public static int EffectiveID(WadMoveable wad, int? choice)
        {
            int id = choice ?? wad.BehaviourID;
            return id == -1 ? (int)wad.Id.TypeId : id;
        }

        public string GetValue(LuaPropertyDefinition definition) =>
            LocalOverrides[definition.InternalName] ?? WadOverrides[definition.InternalName] ?? definition.DefaultValue;

        public static string DisplayName(WadMoveable wad, TRVersion.Game version, MoveableInstance instance = null, bool includeID = false)
        {
            string name = includeID ? wad.Id.ToString(version) : wad.Id.ShortName(version);
            int id = EffectiveID(wad, instance?.BehaviourID);
            return version == Game && id != wad.Id.TypeId ? $"{name} ({TrCatalog.GetMoveableName(Game, (uint)id)})" : name;
        }

        public static void Assign(WadMoveable wad, int choice)
        {
            int previous = EffectiveID(wad, null);
            wad.BehaviourID = choice;
            RemoveOverrides(wad.LuaProperties, previous, EffectiveID(wad, null));
        }

        public static void Assign(WadMoveable wad, MoveableInstance instance, int? choice)
        {
            int previous = EffectiveID(wad, instance.BehaviourID);
            int current = EffectiveID(wad, choice);
            RemoveOverrides(instance.LuaProperties, previous, current);
            instance.BehaviourID = choice;
            instance.PropertiesBehaviourID = instance.LuaProperties.HasProperties ? current : null;
        }

        public static bool Reconcile(LevelSettings settings, MoveableInstance instance)
        {
            if (!instance.LuaProperties.HasProperties || settings.GameVersion != Game)
                return false;

            // A missing, higher-priority WAD may shadow a matching slot from a later one.
            foreach (var reference in settings.Wads)
            {
                if (reference.Wad == null)
                    return false;
                if (!reference.Wad.Moveables.TryGetValue(instance.WadObjectId, out var wad))
                    continue;

                int id = EffectiveID(wad, instance.BehaviourID);
                if (!IsStale(instance, id))
                    return false;

                RemoveOverrides(instance.LuaProperties, AuthoredID(instance), id);
                instance.PropertiesBehaviourID = instance.LuaProperties.HasProperties ? id : null;
                return true;
            }

            return false;
        }

        private static int AuthoredID(MoveableInstance instance) => instance.PropertiesBehaviourID ?? (int)instance.WadObjectId.TypeId;
        private static bool IsStale(MoveableInstance instance, int id) => instance.LuaProperties.HasProperties && AuthoredID(instance) != id;
        private static List<LuaPropertyDefinition> GetDefinitions(int id) => LuaPropertyCatalog.GetDefinitions(ObjectKind.Moveable, (uint)id, Game);

        private static void RemoveOverrides(LuaPropertyContainer properties, int previous, int current)
        {
            if (previous == current || !properties.HasProperties)
                return;

            // Preserve unrelated script data, including user properties named Behaviour.
            foreach (var definition in GetDefinitions(previous))
                properties.Remove(definition.InternalName);
            foreach (var definition in GetDefinitions(current))
                properties.Remove(definition.InternalName);
        }
    }
}
