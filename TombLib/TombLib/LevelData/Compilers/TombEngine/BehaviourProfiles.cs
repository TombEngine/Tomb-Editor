using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using TombLib.LuaProperties;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TombLib.LevelData.Compilers.TombEngine
{
    public sealed partial class LevelCompilerTombEngine
    {
        private byte[] _behaviourData = Array.Empty<byte>();

        private void BuildMoveableProfiles(KeyValuePair<int, string> script)
        {
            var assets = _level.Settings.Wads.Where(w => w.Wad != null).SelectMany(w => w.Wad.Moveables.Values).DistinctBy(m => m.Id.TypeId);
            var profiles = new BehaviourProfiles(assets.ToDictionary(m => (int)m.Id.TypeId), message => _progressReporter.ReportWarn(message));
            foreach (var entry in _moveablesTable)
                profiles.AddPlacement(entry.Key, entry.Value);

            _behaviourData = profiles.Serialize();
            _luaPropertyScriptBlob = profiles.Combine(script);

            var path = _level.Settings.MakeAbsolute(_level.Settings.GameExecutableFilePath);
            if (File.Exists(path) && File.ReadAllBytes(path).AsSpan().IndexOf(Encoding.ASCII.GetBytes("TEN.BehaviourProfiles.v1")) < 0)
                _progressReporter.ReportWarn("Incompatible target engine: update TombEngine before playing. This version cannot load moveable behaviour profiles.");
        }
    }

    internal sealed class BehaviourProfiles
    {
        private enum Scope
        {
            Wad,
            Catalogue,
            Placement
        }

        private static readonly HashSet<string> SetupKeys = new(StringComparer.OrdinalIgnoreCase)
        {
            "HitPoints", "HitEffect", "DamageType", "Damage", "FlameEnabled", "FlameAttackHitCount",
            "AlarmLightBlinkSpeed", "FallingSpikeForwardVelocity", "SearchRadius"
        };

        private readonly Dictionary<int, WadMoveable> _assets;
        private readonly Action<string> _warn;
        private readonly HashSet<int> _catalogues = new();
        private readonly MemoryStream _records = new();
        private readonly StringBuilder _late = new();
        private int _count;
        private int _lateCount;

        public BehaviourProfiles(Dictionary<int, WadMoveable> assets, Action<string> warn)
        {
            _assets = assets;
            _warn = warn;
            foreach (var (slot, wad) in assets)
            {
                var view = MoveableBehaviour.Resolve(wad);
                Add(Scope.Wad, slot, view.ID, view.Definitions, view.WadOverrides);
            }
        }

        public void AddPlacement(MoveableInstance instance, int index)
        {
            int slot = (int)instance.WadObjectId.TypeId;
            var view = MoveableBehaviour.Resolve(_assets[slot], instance);
            if (view.ID != view.WadID && _catalogues.Add(view.ID))
                Add(Scope.Catalogue, view.ID, view.ID, view.Definitions, new LuaPropertyContainer());

            if (instance.BehaviourID.HasValue || view.LocalOverrides.HasProperties)
                Add(Scope.Placement, index, view.ID, view.Definitions, view.LocalOverrides);

            foreach (var definition in view.Definitions.Where(d => d.Type == LuaPropertyType.ObjectID))
            {
                if (int.TryParse(view.GetValue(definition), out int target) && target != -1 && !_assets.ContainsKey(target))
                    _warn($"Item {index}, slot {slot}, behaviour {view.ID}: {definition.InternalName} requests missing slot {target}.");
            }
        }

        private void Add(Scope scope, int index, int behaviour, List<LuaPropertyDefinition> definitions, LuaPropertyContainer overrides)
        {
            if (behaviour < 0 || behaviour >= 1408)
                throw new InvalidDataException($"Invalid behaviour {behaviour} for {scope} {index}.");

            var values = overrides.Clone();
            if (scope != Scope.Placement)
                foreach (var def in definitions)
                    values[def.InternalName] ??= def.DefaultValue;

            using var writer = new BinaryWriter(_records, Encoding.UTF8, true);
            writer.Write((int)scope);
            writer.Write(index);
            writer.Write(behaviour);
            long start = _records.Position;
            writer.Write(0);
            int count = 0;
            foreach (var (key, value) in values.GetAll())
            {
                var def = definitions.Find(d => d.InternalName.Equals(key, StringComparison.OrdinalIgnoreCase));
                string name = def?.InternalName ?? key;
                if (def?.Type == LuaPropertyType.ObjectID || SetupKeys.Contains(name))
                {
                    WriteValue(writer, name, value, def?.Type);
                    count++;
                }
                else
                {
                    _late.AppendLine($"TEN.Objects._SetCompiledProperty({(int)scope}, {index}, {TextExtensions.Quote(name)}, {value})");
                    _lateCount++;
                }
            }
            _records.Position = start;
            writer.Write(count);
            _records.Position = _records.Length;
            _count++;
        }

        private static void WriteValue(BinaryWriter writer, string name, string value, LuaPropertyType? type)
        {
            var bytes = Encoding.UTF8.GetBytes(name);
            if (bytes.Length is 0 or > 255)
                throw new InvalidDataException($"Invalid setup property name: {name}.");
            writer.Write(bytes.Length);
            writer.Write(bytes);
            bool boolean = bool.TryParse(value, out bool flag);
            writer.Write(boolean ? 1 : type == LuaPropertyType.ObjectID ? 2 : 0);
            float number = boolean ? (flag ? 1.0f : 0.0f) : float.Parse(value, CultureInfo.InvariantCulture);
            if (!float.IsFinite(number) || (type == LuaPropertyType.ObjectID && (number < -1 || number >= 1408 || number != MathF.Truncate(number))))
                throw new InvalidDataException($"Invalid {name}: {value}.");
            writer.Write(number);
        }

        public byte[] Serialize()
        {
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            writer.Write(0x31564842); // BHV1.
            writer.Write(checked((int)_records.Length + 4));
            writer.Write(_count);
            _records.WriteTo(stream);
            return stream.ToArray();
        }

        public KeyValuePair<int, string> Combine(KeyValuePair<int, string> script)
        {
            int count = script.Key + _lateCount;
            return new(count, count == 0 ? string.Empty : _late.ToString() + script.Value);
        }
    }
}
