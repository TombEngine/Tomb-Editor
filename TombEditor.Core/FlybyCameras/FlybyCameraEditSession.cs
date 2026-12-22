using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData;

namespace TombEditor.FlybyCameras;

/// <summary>
/// The edit of the cameras of one flyby sequence in one dialog: it steps from camera to camera, changes them live and can bring all of them back. The order is the one that the
/// sequence had at the start, so a camera that gets another number or sequence meanwhile keeps its place.
/// </summary>
public sealed class FlybyCameraEditSession
{
    private readonly Dictionary<FlybyCameraInstance, FlybyCameraValues> _originalValues = [];
    private int _index;

    /// <summary>Starts at a camera.</summary>
    /// <param name="level">The level.</param>
    /// <param name="camera">The first camera to edit. One that is in no room of the level is edited alone.</param>
    public FlybyCameraEditSession(Level level, FlybyCameraInstance camera)
    {
        IReadOnlyList<FlybyCameraInstance> cameras = FlybyPath.GetCameras(level, camera.Sequence);

        Cameras = cameras.Contains(camera) ? cameras : [camera];
        Visit(Cameras.TakeWhile(other => other != camera).Count());
    }

    /// <summary>Gets the cameras of the sequence, in their order at the start.</summary>
    public IReadOnlyList<FlybyCameraInstance> Cameras { get; }

    /// <summary>Gets the camera that is edited now.</summary>
    public FlybyCameraInstance Current => Cameras[_index];

    /// <summary>Gets whether there is a camera before the current one.</summary>
    public bool HasPrevious => _index > 0;

    /// <summary>Gets whether there is a camera after the current one.</summary>
    public bool HasNext => _index < Cameras.Count - 1;

    /// <summary>Gets the cameras whose values are not those they had at the start, in the order of the sequence.</summary>
    public IReadOnlyList<FlybyCameraInstance> ChangedCameras
        => [.. Cameras.Where(camera => _originalValues.TryGetValue(camera, out FlybyCameraValues original) && !FlybyCameraValues.Of(camera).Matches(original))];

    /// <summary>Goes to the camera before the current one, if there is one.</summary>
    public void MovePrevious()
    {
        if (HasPrevious)
            Visit(_index - 1);
    }

    /// <summary>Goes to the camera after the current one, if there is one.</summary>
    public void MoveNext()
    {
        if (HasNext)
            Visit(_index + 1);
    }

    /// <summary>Gives the current camera new values. Values that are the original ones but for the rounding of the number boxes leave it exactly as it was.</summary>
    /// <param name="values">The values.</param>
    public void Apply(FlybyCameraValues values)
    {
        values.ApplyTo(Current);

        FlybyCameraValues original = _originalValues[Current];

        if (FlybyCameraValues.Of(Current).Matches(original))
            original.ApplyTo(Current);
    }

    /// <summary>Gives every camera that was edited the values it had at the start.</summary>
    public void Restore()
    {
        foreach ((FlybyCameraInstance camera, FlybyCameraValues original) in _originalValues)
            original.ApplyTo(camera);
    }

    private void Visit(int index)
    {
        _index = index;
        _originalValues.TryAdd(Current, FlybyCameraValues.Of(Current));
    }
}
