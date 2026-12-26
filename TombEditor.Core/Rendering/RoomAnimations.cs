#nullable enable

using System;
using System.Collections.Generic;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.TexturePacking.Preview;
using TombLib.LevelData.Engines;

namespace TombEditor.Rendering;

/// <summary>The animated faces of the rooms that the view has drawn, with their pictures in the atlas.</summary>
/// <param name="settings">The settings of the level.</param>
internal sealed class RoomAnimations(LevelSettings settings)
{
    private readonly RoomTextureAnimations _animations = new(settings);
    private readonly EngineSpec _engine = settings.Engine;
    private readonly (bool, bool) _copies = GetCopySettings(settings);

    // The window of the animated textures writes into the sets of the level without a word, so a copy tells what changed.
    private readonly List<AnimatedTextureSet> _sets = settings.AnimatedTextureSets.ConvertAll(static set => set.Clone());

    // The pictures of the animations, null for those that stand still.
    private readonly Dictionary<FaceAnimation, AnimatedFacePictures?> _pictures = [];
    private readonly Dictionary<Room, (AnimatedRoomFace Face, AnimatedFacePictures Pictures)[]> _faces = [];

    /// <summary>Gets the rooms that have animated faces.</summary>
    public IEnumerable<Room> Rooms
    {
        get
        {
            foreach ((Room room, var faces) in _faces)
            {
                if (faces.Length > 0)
                    yield return room;
            }
        }
    }

    /// <summary>Tells whether the level still has the animations that were prepared.</summary>
    /// <param name="settings">The settings of the level.</param>
    public bool IsUpToDate(LevelSettings settings)
        => ReferenceEquals(_engine, settings.Engine) && _copies == GetCopySettings(settings) && AnimatedTextureSet.AreSame(_sets, settings.AnimatedTextureSets);

    /// <summary>Finds the animated faces of the rooms that are drawn for the first time, and puts their pictures into the atlas.</summary>
    /// <param name="atlas">The atlas, the same one each time.</param>
    /// <param name="rooms">The rooms that are drawn.</param>
    /// <returns>The rooms of these that have animated faces, whose meshes are old.</returns>
    public IReadOnlyList<Room> Include(TextureAtlas atlas, ReadOnlySpan<Room> rooms)
    {
        List<(Room Room, IReadOnlyList<AnimatedRoomFace> Faces)>? found = null;
        List<AnimatedFacePictures> added = [];

        foreach (Room room in rooms)
        {
            if (_faces.ContainsKey(room))
                continue;

            IReadOnlyList<AnimatedRoomFace> faces = room.RoomGeometry is null ? [] : _animations.Find(room);
            _faces.Add(room, []);

            if (faces.Count == 0)
                continue;

            (found ??= []).Add((room, faces));

            foreach (AnimatedRoomFace face in faces)
            {
                if (_pictures.ContainsKey(face.Animation))
                    continue;

                AnimatedFacePictures? pictures = AnimatedFacePictures.Create(face.Animation, _engine.Textures);
                _pictures.Add(face.Animation, pictures);

                if (pictures is not null)
                    added.Add(pictures);
            }
        }

        if (found is null)
            return [];

        Place(added, atlas);

        var changed = new List<Room>();

        foreach ((Room room, IReadOnlyList<AnimatedRoomFace> faces) in found)
        {
            var shown = new List<(AnimatedRoomFace, AnimatedFacePictures)>(faces.Count);

            foreach (AnimatedRoomFace face in faces)
            {
                if (_pictures[face.Animation] is { } pictures)
                    shown.Add((face, pictures));
            }

            if (shown.Count == 0)
                continue;

            _faces[room] = [.. shown];
            changed.Add(room);
        }

        return changed;
    }

    /// <summary>Gets the animated faces of a room in the order of their vertices.</summary>
    /// <param name="room">The room.</param>
    public (AnimatedRoomFace Face, AnimatedFacePictures Pictures)[] GetFaces(Room room)
        => _faces.GetValueOrDefault(room) ?? [];

    /// <summary>Looks at the faces of a room again when it is drawn the next time.</summary>
    /// <param name="room">The room.</param>
    public void Forget(Room room)
        => _faces.Remove(room);

    // What decides whether a copy of a frame elsewhere in a texture is animated too.
    private static (bool, bool) GetCopySettings(LevelSettings settings)
        => (settings.RemapAnimatedTextures, settings.FastMode);

    private void Place(List<AnimatedFacePictures> added, TextureAtlas atlas)
    {
        var regions = new HashSet<TextureAtlas.TexRegion>();

        foreach (AnimatedFacePictures pictures in added)
            regions.UnionWith(pictures.Regions);

        atlas.IncludeAnimations(regions);

        foreach (AnimatedFacePictures pictures in added)
        {
            if (!pictures.TryPlace(atlas))
                _pictures[pictures.Animation] = null;
        }
    }
}
