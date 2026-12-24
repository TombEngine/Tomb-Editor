using TombLib.LevelData;

namespace TombEditor.Objects;

/// <summary>Reads and sets the angle of an object around one of its axes.</summary>
public static class ObjectRotation
{
    /// <summary>Gets the angle of an object around an axis.</summary>
    /// <param name="instance">The object.</param>
    /// <param name="axis">The axis.</param>
    /// <returns>The angle in degrees, or <see langword="null"/> when the object does not turn around the axis.</returns>
    public static float? Get(ObjectInstance instance, RotationAxis axis)
        => axis switch
        {
            RotationAxis.Y => (instance as IRotateableY)?.RotationY,
            RotationAxis.X => (instance as IRotateableYX)?.RotationX,
            RotationAxis.Roll => (instance as IRotateableYXRoll)?.Roll,
            _ => null
        };

    /// <summary>Sets the angle of an object around an axis. An object that does not turn around the axis stays as it is.</summary>
    /// <param name="instance">The object.</param>
    /// <param name="axis">The axis.</param>
    /// <param name="degrees">The angle in degrees.</param>
    /// <param name="aroundGroup">Whether the objects of a group turn around the middle of the group; otherwise each turns where it is.</param>
    public static void Set(ObjectInstance instance, RotationAxis axis, float degrees, bool aroundGroup = false)
    {
        if (axis == RotationAxis.Y && aroundGroup && instance is ObjectGroup group)
            group.RotateAsGroup(degrees);
        else if (axis == RotationAxis.Y && instance is IRotateableY rotateableY)
            rotateableY.RotationY = degrees;
        else if (axis == RotationAxis.X && instance is IRotateableYX rotateableX)
            rotateableX.RotationX = degrees;
        else if (axis == RotationAxis.Roll && instance is IRotateableYXRoll rotateableRoll)
            rotateableRoll.Roll = degrees;
    }
}
