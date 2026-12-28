using System.Numerics;
using TombLib.LuaProperties;
using TombLib.Wad;

namespace TombLib.LevelData
{
    public class MoveableInstance : ItemInstance, IColorable, IRotateableYXRoll
    {
        // Don't use a reference here because the loaded Wad might not
        // contain each required object. Additionally the loaded Wads
        // can change. It would be unnecesary difficult to update all those references.
        public WadMoveableId WadObjectId { get; set; }

        public bool Invisible { get; set; } = false;
        public bool ClearBody { get; set; } = false;
        public byte CodeBits { get; set; } = 0; // Only the lower 5 bits are used.
        public Vector3 Color { get; set; } = new Vector3(1.0f);
        public override bool CopyToAlternateRooms => false;
        public override ItemType ItemType => new ItemType(WadObjectId, Room?.Level?.Settings);

        public float RotationX
        {
            get { return (Room?.Level?.Settings.Engine.Objects.HasMoveableTilt ?? false) ? _rotationX : 0.0f; }
            set { _rotationX = value; }
        }
        private float _rotationX = 0.0f;

        public float Roll
        {
            get { return (Room?.Level?.Settings.Engine.Objects.HasMoveableTilt ?? false) ? _roll : 0.0f; }
            set { _roll = value; }
        }
        private float _roll = 0.0f;

        /// <summary>Gets the rotation in which the game shows the moveable. It is another one than that of the object only for teeth spikes, which the classic games turn by their OCB.</summary>
        public Matrix4x4 GameRotationMatrix => IsTurnedByOcb ? TeethSpikes.FromOcb(Ocb).GetRotation(this.GetRotationYRadians()) : RotationMatrix;

        /// <summary>Gets the matrix that puts the model of the moveable where the game shows it. See <see cref="GameRotationMatrix"/>.</summary>
        public Matrix4x4 GameObjectMatrix
        {
            get
            {
                if (!IsTurnedByOcb)
                    return ObjectMatrix;

                TeethSpikes spikes = TeethSpikes.FromOcb(Ocb);
                return spikes.GetRotation(this.GetRotationYRadians()) * Matrix4x4.CreateTranslation(spikes.Offset) * WorldPositionMatrix;
            }
        }

        /// <summary>Gets the point for which the game measures how far the lights are. For teeth spikes it is not quite the middle of what the game shows (<see cref="GameObjectMatrix"/>).</summary>
        /// <param name="center">The middle of the model.</param>
        /// <returns>The point in the level.</returns>
        public Vector3 GetGameLightCenter(Vector3 center)
        {
            if (!IsTurnedByOcb)
                return Vector3.Transform(center, ObjectMatrix);

            TeethSpikes spikes = TeethSpikes.FromOcb(Ocb);
            return Vector3.Transform(center, spikes.GetRotationForLight(this.GetRotationYRadians())) + spikes.Offset + WorldPosition;
        }

        private bool IsTurnedByOcb => Room?.Level?.Settings.Engine.Objects.TeethSpikesSlot == WadObjectId.TypeId;

        public LuaPropertyContainer LuaProperties { get; set; } = new LuaPropertyContainer();

        public override ObjectInstance Clone()
        {
            var result = (MoveableInstance)base.Clone();
            result.LuaProperties = LuaProperties.Clone();
            return result;
        }
    }
}
