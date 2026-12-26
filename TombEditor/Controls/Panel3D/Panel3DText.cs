#nullable enable

using System;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Controls.Panel3D
{
    public partial class Panel3D
    {

        private string GetObjectTriggerString(ObjectInstance instance)
        {
            string message = "";
            foreach (var room in _editor.Level.ExistingRooms)
                foreach (var trigger in room.Triggers)
                    if (trigger.Target == instance || trigger.Timer == instance || trigger.Extra == instance)
                        message += "\nTriggered in Room " + trigger.Room + " on sectors " + trigger.Area;
            return message;
        }

        private static string GetObjectRotationString(PositionBasedObjectInstance instance)
        {
            string message = string.Empty;

            if (instance is IRotateableY yaw)
                message += "Rotation Y: " + Math.Round(yaw.RotationY);

            if (instance is IRotateableYX pitch && pitch.RotationX != 0.0f)
                message += " Rotation X: " + Math.Round(pitch.RotationX);

            if (instance is IRotateableYXRoll roll && roll.Roll != 0.0f)
                message += " Roll: " + Math.Round(roll.Roll);

            return message;
        }

        private static string GetObjectPositionString(Room room, PositionBasedObjectInstance instance)
        {
            // Get the distance between point and floor in units
            float height = (instance.Position.Y - GetFloorHeight(room, instance.Position)) / Level.FullClickHeight;

            string message = "Pos: [" + (int)instance.WorldPosition.X + ", " + -(int)instance.WorldPosition.Y + ", " + (int)instance.WorldPosition.Z + "]";
            message += "\nSector Pos: [" + instance.SectorPosition.X + ", " + instance.SectorPosition.Y + "], " + height + " clicks";

            return message;
        }
    }
}
