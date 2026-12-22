using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData;

namespace TombEditor.FlybyCameras;

/// <summary>
/// The edit of the cameras of one flyby sequence in one dialog. It keeps the edited values until they are accepted. Until then the level has its old values, except for the view of
/// the current camera while it is previewed, so nothing that reads the level meanwhile sees an edit that may be cancelled. The order is the one that the sequence had at the start,
/// so a camera that gets another number or sequence keeps its place.
/// </summary>
public sealed class FlybyCameraEditSession
{
    private readonly Dictionary<FlybyCameraInstance, (FlybyCameraValues Original, FlybyCameraValues Edited)> _visited = [];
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

    /// <summary>Gets the edited values of the current camera.</summary>
    public FlybyCameraValues CurrentValues => _visited[Current].Edited;

    /// <summary>Gets whether there is a camera before the current one.</summary>
    public bool HasPrevious => _index > 0;

    /// <summary>Gets whether there is a camera after the current one.</summary>
    public bool HasNext => _index < Cameras.Count - 1;

    /// <summary>Gets the cameras whose edited values are not those they had at the start, in the order of the sequence.</summary>
    public IReadOnlyList<FlybyCameraInstance> ChangedCameras
        => [.. Cameras.Where(camera => _visited.TryGetValue(camera, out var values) && values.Edited != values.Original)];

    /// <summary>Takes the view of the current camera back and goes to the camera before it, if there is one.</summary>
    public void MovePrevious()
    {
        if (HasPrevious)
            Visit(_index - 1);
    }

    /// <summary>Takes the view of the current camera back and goes to the camera after it, if there is one.</summary>
    public void MoveNext()
    {
        if (HasNext)
            Visit(_index + 1);
    }

    /// <summary>
    /// Keeps new values for the current camera. Values that are the original ones but for the rounding of the number boxes count as the original ones.
    /// </summary>
    /// <param name="values">The values, which are brought into the ranges of a camera.</param>
    public void Edit(FlybyCameraValues values)
    {
        FlybyCameraValues original = _visited[Current].Original;
        FlybyCameraValues edited = values.WithinRanges();

        _visited[Current] = (original, edited.Matches(original) ? original : edited);
    }

    /// <summary>Gives the current camera its edited view, which the preview shows.</summary>
    public void ShowEditedView()
        => CurrentValues.ApplyViewTo(Current);

    /// <summary>Gives every camera its edited values.</summary>
    public void Accept()
    {
        foreach ((FlybyCameraInstance camera, (_, FlybyCameraValues edited)) in _visited)
            edited.ApplyTo(camera);
    }

    /// <summary>Gives every camera the values it had at the start.</summary>
    public void Restore()
    {
        foreach ((FlybyCameraInstance camera, (FlybyCameraValues original, _)) in _visited)
            original.ApplyTo(camera);
    }

    private void Visit(int index)
    {
        Restore();
        _index = index;

        FlybyCameraValues values = FlybyCameraValues.Of(Current);
        _visited.TryAdd(Current, (values, values));
    }
}
