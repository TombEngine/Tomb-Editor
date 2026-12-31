#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.Lighting;
using TombLib.LevelData.Lighting.Objects;
using TombLib.Wad;

namespace TombEditor.Rendering;

/// <summary>
/// The light of the objects that the lights of the rooms light, kept for the frames of a view: those that the game draws as a part of their room (<see cref="ObjectVertexLight"/>), and
/// those that it lights while it runs (<see cref="GameVertexLight"/>). When something changes that the light of an object depends on, the object keeps its old light until the new one is ready. The work is done between the frames, a few milliseconds before each, because nobody may change the
/// level while it is read.
/// </summary>
/// <param name="timePerFrame">The time that a frame may take for the light. At least one step of the work is done in each frame.</param>
internal sealed class RoomLitObjects(TimeSpan timePerFrame)
{
    /// <summary>The number of frames for which an object is remembered that is not drawn, such as one behind the camera or one that was deleted.</summary>
    internal const int RememberedFrames = 1000;

    /// <summary>The number of vertices of an object that are lit before the time is looked at again.</summary>
    internal const int VerticesPerStep = 2048;

    private const int VerticesPerShare = 128;

    private readonly Dictionary<ObjectInstance, LitObject> _objects = new(ReferenceEqualityComparer.Instance);
    private readonly ConditionalWeakTable<Room, RoomLight> _rooms = [];
    private readonly GameLightCollector _gameLights = new();

    private long _frame;
    private long _frameStart;
    private bool _isUnlimited;
    private bool _hasWorked;

    /// <summary>Gets a value indicating whether an object that was asked for in this frame does not have its new light yet.</summary>
    public bool IsUnfinished { get; private set; }

    /// <summary>Starts a frame.</summary>
    /// <param name="isUnlimited">Whether all light is made in this frame, however long it takes.</param>
    /// <returns>The objects that are forgotten because they were not drawn for a long time.</returns>
    public IReadOnlyList<ObjectInstance> BeginFrame(bool isUnlimited)
    {
        _frame++;
        _gameLights.BeginFrame();
        _frameStart = Stopwatch.GetTimestamp();
        _isUnlimited = isUnlimited;
        _hasWorked = false;
        IsUnfinished = false;

        List<ObjectInstance>? forgotten = null;

        foreach ((ObjectInstance instance, LitObject known) in _objects)
        {
            if (known.Frame < _frame - RememberedFrames)
                (forgotten ??= []).Add(instance);
        }

        foreach (ObjectInstance instance in forgotten ?? [])
            _objects.Remove(instance);

        return forgotten ?? [];
    }

    /// <summary>Gets the light of a static mesh that is merged into its room, or that the game lights.</summary>
    /// <param name="instance">The static mesh.</param>
    /// <param name="model">Its mesh.</param>
    /// <returns>The light, or <see langword="null"/> when there is none or none yet.</returns>
    public ObjectColors? Get(StaticInstance instance, LitModel model)
    {
        LevelSettings settings = instance.Room.Level.Settings;
        VertexLight? light = null;

        // Most static meshes have no light of the room lights, and they should not cost a look at their room.
        if (settings.GetStaticMergeEntry(instance.WadObjectId) is not null)
            light = ObjectVertexLight.OfStatic(instance, model.Parts[0].Mesh, LightOf(instance.Room));

        if (light is null && settings.Engine.Lights.ObjectLighting.LightsStaticMeshes)
            light = GameVertexLight.OfStatic(instance, model, _gameLights.Of(instance.Room));

        return light is null ? null : Get(instance, light);
    }

    /// <summary>Gets the light of a moveable.</summary>
    /// <param name="instance">The moveable.</param>
    /// <param name="model">Its meshes.</param>
    /// <returns>The light, or <see langword="null"/> when there is none or none yet.</returns>
    public ObjectColors? Get(MoveableInstance instance, LitModel model)
        => GameVertexLight.OfMoveable(instance, model, _gameLights.Of(instance.Room)) is { } light ? Get(instance, light) : null;

    /// <summary>Gets the light of imported geometry that gets the light of the room lights.</summary>
    /// <param name="instance">The geometry.</param>
    /// <param name="model">Its model.</param>
    /// <returns>The light, or <see langword="null"/> when there is none or none yet.</returns>
    public ObjectColors? Get(ImportedGeometryInstance instance, ImportedGeometry.Model model)
    {
        if (instance.LightingModel != ImportedGeometryLightingModel.CalculateFromLightsInRoom)
            return null;

        return ObjectVertexLight.OfImported(instance, model, LightOf(instance.Room)) is { } light ? Get(instance, light) : null;
    }

    /// <summary>Forgets everything.</summary>
    public void Clear()
    {
        _objects.Clear();
        _rooms.Clear();
        _gameLights.Clear();
        IsUnfinished = false;
    }

    private ObjectColors? Get(ObjectInstance instance, VertexLight light)
    {
        if (!_objects.TryGetValue(instance, out LitObject? known))
            _objects.Add(instance, known = new LitObject());

        known.Frame = _frame;

        // Colors of another number of vertices belong to another model.
        if (known.Shown is { } shown && shown.Colors.Length != light.VertexCount)
            known.Shown = null;

        if (known.Shown?.Light.IsSameAs(light) == true)
        {
            known.Started = null;
            return known.Shown;
        }

        // A light that was started is finished even when it is old by then, or an object would not change at all while a light is dragged.
        if (known.Started is null || known.Started.Colors.Length != light.VertexCount || _isUnlimited)
        {
            known.Started = new ObjectColors(light, new Vector3[light.VertexCount]);
            known.Done = 0;
        }

        while (known.Done < known.Started.Colors.Length)
        {
            if (!_isUnlimited && _hasWorked && Stopwatch.GetElapsedTime(_frameStart) > timePerFrame)
            {
                IsUnfinished = true;
                return known.Shown;
            }

            known.Done += CalculateStep(known.Started, known.Done);
            _hasWorked = true;
        }

        known.Started.Light.Join(known.Started.Colors, known.Shown?.Light);
        known.Shown = known.Started;
        known.Started = null;
        IsUnfinished |= !known.Shown.Light.IsSameAs(light);
        return known.Shown;
    }

    private static int CalculateStep(ObjectColors colors, int start)
    {
        int count = Math.Min(VerticesPerStep, colors.Colors.Length - start);
        int shares = (count + VerticesPerShare - 1) / VerticesPerShare;

        if (shares == 1)
            CalculateShare(0);
        else
            Parallel.For(0, shares, CalculateShare);

        return count;

        void CalculateShare(int share)
        {
            int first = share * VerticesPerShare;
            colors.Light.Calculate(start + first, colors.Colors.AsSpan(start + first, Math.Min(VerticesPerShare, count - first)));
        }
    }

    private RoomLightState LightOf(Room room)
    {
        RoomLight known = _rooms.GetOrCreateValue(room);

        if (known.State is null || known.Frame != _frame)
        {
            var state = new RoomLightState(room);

            // The same object while nothing changed spares each object of the room the comparison.
            if (!state.Equals(known.State))
                known.State = state;

            known.Frame = _frame;
        }

        return known.State;
    }

    /// <summary>The light of each vertex of an object.</summary>
    /// <param name="Light">Where the colors come from.</param>
    /// <param name="Colors">The colors, where 1.0 shows a texture as it is.</param>
    internal sealed record ObjectColors(VertexLight Light, Vector3[] Colors);

    private sealed class LitObject
    {
        // The last frame that asked for the light.
        public long Frame { get; set; }

        public ObjectColors? Shown { get; set; }

        public ObjectColors? Started { get; set; }

        // The number of vertices whose light is in the started colors.
        public int Done { get; set; }
    }

    private sealed class RoomLight
    {
        public long Frame { get; set; }

        public RoomLightState? State { get; set; }
    }
}
