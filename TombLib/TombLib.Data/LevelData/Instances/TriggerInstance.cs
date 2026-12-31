#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace TombLib.LevelData
{
    public enum TriggerType : ushort
    {
        Trigger = 0,
        Pad = 1,
        Switch = 2,
        Key = 3,
        Pickup = 4,
        Heavy = 5,
        Antipad = 6,
        Combat = 7,
        Dummy = 8,
        Antitrigger = 9,
        HeavySwitch = 10,
        HeavyAntitrigger = 11,
        ConditionNg = 12,
        Skeleton = 13,
        TightRope = 14,
        Crawl = 15,
        Climb = 16,
        Monkey = 17, // Was 12 in original TRLE, relocated to avoid collisions with NGLE condition trigger type
    }

    public enum TriggerTargetType : ushort
    {
        Object = 0,
        Camera = 1,
        Sink = 2,
        FlipMap = 3,
        FlipOn = 4,
        FlipOff = 5,
        Target = 6,
        FinishLevel = 7,
        PlayAudio = 8,
        FlipEffect = 9,
        Secret = 10,
        ActionNg = 11,
        FlyByCamera = 12,
        ParameterNg = 13,
        FmvNg = 14,
        TimerfieldNg = 15,
        VolumeEvent = 16,
        GlobalEvent = 17
    }

    public interface ITriggerParameter : IEquatable<ITriggerParameter>
    { }
    public class TriggerParameterUshort : IEquatable<TriggerParameterUshort>, ITriggerParameter
    {
        public ushort Key { get; }
        private readonly object? _nameObject;

        public TriggerParameterUshort(ushort key, object? nameObject = null)
        {
            Key = key;

            // We need to make sure not to keep the target alive forever even if, maybe, it's no longer needed otherwise
            if (nameObject == null || nameObject is string)
                _nameObject = nameObject;
            else
                _nameObject = new WeakReference(nameObject);
        }
        public object? NameObject => (_nameObject as WeakReference)?.Target ?? _nameObject;
        public string? Name => NameObject?.ToString();
        public override string ToString() => Name ?? Key.ToString();

        public static bool operator ==(TriggerParameterUshort? first, TriggerParameterUshort? second)
        {
            if (ReferenceEquals(first, null))
                return ReferenceEquals(second, null);
            else if (ReferenceEquals(second, null))
                return false;
            // @FIXME: Check name equality ONLY if both parameters has name, because internally editor can
            // compare raw parameters without name reference, which must return true.
            else if ((first.Name != null) && (second.Name != null) && !first.Name.Equals(second.Name))
                return false;
            return first.Key == second.Key;
        }
        public static bool operator !=(TriggerParameterUshort? first, TriggerParameterUshort? second) => !(first == second);
        public override int GetHashCode() => Key;
        public override bool Equals(object? other)
        {
            if (!(other is TriggerParameterUshort))
                return false;
            return this == (TriggerParameterUshort)other;
        }
        public bool Equals(TriggerParameterUshort? other) => this == other;
        bool IEquatable<ITriggerParameter>.Equals(ITriggerParameter? other) => Equals(other);
    }

    public class TriggerParameterString : IEquatable<TriggerParameterString>, ITriggerParameter
    {
        public string Value { get; set; }

        public TriggerParameterString(string value)
        {
            Value = value;
        }

        public override string ToString() => Value;

        public static bool operator ==(TriggerParameterString first, TriggerParameterString second)
        {
            return first.Value == second.Value;
        }
        public static bool operator !=(TriggerParameterString first, TriggerParameterString second) => !(first == second);
        public override int GetHashCode() => base.GetHashCode();
        public override bool Equals(object? other)
        {
            if (!(other is TriggerParameterString))
                return false;
            return this == (TriggerParameterString)other;
        }
        public bool Equals(TriggerParameterString? other) => other is not null && this == other;
        bool IEquatable<ITriggerParameter>.Equals(ITriggerParameter? other) => Equals(other);
    }

    public class TriggerInstance : SectorBasedObjectInstance, ICopyable
    {
        public TriggerType TriggerType { get; set; } = TriggerType.Trigger;
        public TriggerTargetType TargetType { get; set; } = TriggerTargetType.FlipEffect;

        private ITriggerParameter? _plugin = new TriggerParameterUshort(0);
        public ITriggerParameter? Plugin
        {
            get => _plugin;
            set => _plugin = value;
        }

        private ITriggerParameter? _target;
        public ITriggerParameter? Target
        {
            get => _target;
            set => _target = value;
        }

        private ITriggerParameter? _timer;
        public ITriggerParameter? Timer
        {
            get => _timer;
            set => _timer = value;
        }

        private ITriggerParameter? _extra;
        public ITriggerParameter? Extra
        {
            get => _extra;
            set => _extra = value;
        }

        public bool OneShot { get; set; } = false;
        public byte CodeBits { get; set; } = 0x1f; // Only the lower 5 bits are used.

        public TriggerInstance(RectangleInt2 area)
            : base(area)
        { }

        /// <summary>Tells whether the target of the trigger is the number of a flip map.</summary>
        /// <returns><see langword="true"/> for the target types that flip rooms.</returns>
        public bool NamesFlipMap()
            => TargetType is TriggerTargetType.FlipMap or TriggerTargetType.FlipOn or TriggerTargetType.FlipOff;

        public static TriggerInstance Default = new TriggerInstance(RectangleInt2.Zero)
        { OneShot = false, CodeBits = 0x1F, Timer = new TriggerParameterUshort(0) };

        public override string ToString()
        {
            string output = TriggerType + " ";
            output += "[" + TargetType + "] ";

            if (Target == null || Target == this) // FIXME: "Target == this" IS A HACK AGAINST TRTombalization
                output += "<None>";
            else if (Target is TriggerParameterUshort)
                output += "#" + ((TriggerParameterUshort)Target).Key;
            else
            {
                output += "for ";
                var method = Target.GetType().GetMethod("ShortName");
                if (method != null)
                    output += method.Invoke(Target, null);
                else
                    output += Target;
            }

            if (Timer != null) output += " (Timer: " + ((Timer is TriggerParameterUshort) ? BitConverter.ToInt16(BitConverter.GetBytes(((TriggerParameterUshort)Timer).Key), 0).ToString() : Timer.ToString());
            if (Extra != null) output += ", Extra: " + Extra;
            if (Timer != null || Extra != null) output += ")";

            var roomName = Room?.ToString();
            if(!string.IsNullOrEmpty(roomName))
                output += " in '" + roomName + "'";
            return output;
        }

        public override void AddToRoom(Level level, Room room)
        {
            base.AddToRoom(level, room);

            for (int x = Area.X0; x <= Area.X1; x++)
                for (int z = Area.Y0; z <= Area.Y1; z++)
                    room.Sectors[x, z].Triggers.Add(this);
        }

        public override void RemoveFromRoom(Level level, Room room)
        {
            base.RemoveFromRoom(level, room);

            for (int x = Area.X0; x <= Area.X1; x++)
                for (int z = Area.Y0; z <= Area.Y1; z++)
                    room.Sectors[x, z].Triggers.Remove(this);
        }

        public bool IsPointingTo(ITriggerParameter value)
        {
            if (Target != null && Target.Equals(value))
                return true;
            if (Timer != null && Timer.Equals(value))
                return true;
            if (Extra != null && Extra.Equals(value))
                return true;
            return false;
        }

        public override void TransformRoomReferences(Func<Room, Room> transformRoom)
        {
            if (_target is Room)
                _target = transformRoom((Room)_target);
            if (_timer is Room)
                _timer = transformRoom((Room)_timer);
            if (_extra is Room)
                _extra = transformRoom((Room)_extra);
        }

        /// <summary>
        /// Tells whether a trigger of this type is a "special" trigger in TRLE terminology: one which is required to be the first one of a sector
        /// to define course of action for all next triggers. Historically it was key/switch trigger in classic TRLE, but pickup trigger and TRNG's
        /// condition trigger requires the same.
        /// </summary>
        public static bool LeadsSector(TriggerType type)
            => type is TriggerType.ConditionNg or TriggerType.Switch or TriggerType.Key or TriggerType.Pickup || IsHeavy(type);

        /// <summary>Tells whether an object such as an enemy or a pushed block sets off a trigger of this type, wherever Lara is.</summary>
        public static bool IsHeavy(TriggerType type)
            => type is TriggerType.Heavy or TriggerType.HeavyAntitrigger or TriggerType.HeavySwitch;

        public static void SortTriggerList(ref List<TriggerInstance> triggers)
        {
            // First, we search if a setup or "special" trigger exists.

            var found = triggers.FirstOrDefault(t => LeadsSector(t.TriggerType)) ?? triggers.FirstOrDefault();

            // Sort triggers to put special trigger first, and also put all camera triggers to the
            // end of the chain, cause it may result in clashes with TRNG flipeffect triggers with
            // extra uint16.

            triggers = triggers.OrderBy(t => t != found)
                               .ThenBy(t => t.TargetType == TriggerTargetType.Target)
                               .ThenBy(t => t.TargetType == TriggerTargetType.Camera)
                               .ToList();
        }
    }
}
