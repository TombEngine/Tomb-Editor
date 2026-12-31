using System.Numerics;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.FlybyCameras;

/// <summary>
/// What the camera of a flyby shows at one moment: where it is, where it looks, and its depth of field. The flyby timeline computes the frames of a sequence, and the preview of
/// the 3D view shows them.
/// </summary>
public struct FlybyFrameState
{
    /// <summary>Gets or sets the position of the camera, in world units.</summary>
    public Vector3 Position { get; set; }

    /// <summary>Gets or sets the turn of the camera to the side, in radians.</summary>
    public float RotationY { get; set; }

    /// <summary>Gets or sets the turn of the camera up or down, in radians, with the sign of the engine.</summary>
    public float RotationX { get; set; }

    /// <summary>Gets or sets the roll of the camera, in radians.</summary>
    public float Roll { get; set; }

    /// <summary>Gets or sets the field of view, in radians.</summary>
    public float Fov { get; set; }

    /// <summary>Gets or sets the distance that the depth of field keeps sharp, in world units.</summary>
    public float DofDistance { get; set; }

    /// <summary>Gets or sets the range of the depth of field, in world units.</summary>
    public float DofRange { get; set; }

    /// <summary>Gets or sets the strength of the depth of field.</summary>
    public float DofStrength { get; set; }

    /// <summary>Gets or sets what the depth of field blurs.</summary>
    public DofMode DofMode { get; set; }

    /// <summary>
    /// Builds a frame from degree-based flyby camera angles, applying the engine sign convention.
    /// </summary>
    public static FlybyFrameState FromDegrees(Vector3 worldPosition, float rotationY, float rotationX, float roll, float fov,
        float dofDistance, float dofRange, float dofStrength, DofMode previewDofMode) => new()
    {
        Position = worldPosition,
        RotationY = MathC.DegToRad(rotationY),
        RotationX = -MathC.DegToRad(rotationX),
        Roll = MathC.DegToRad(roll),
        Fov = FlybyFieldOfView.ClampPreviewRadians(MathC.DegToRad(fov)),
        DofDistance = dofDistance,
        DofRange = dofRange,
        DofStrength = dofStrength,
        DofMode = previewDofMode
    };
}
