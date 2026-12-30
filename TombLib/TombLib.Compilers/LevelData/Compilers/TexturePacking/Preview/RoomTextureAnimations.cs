#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.AddedFaces;
using TombLib.LevelData.Compilers.Geometry;
using TombLib.LevelData.Compilers.TombEngine;
using TombLib.LevelData.Compilers.Util;
using TombLib.LevelData.Engines;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.TexturePacking.Preview;

/// <summary>
/// Tells which faces of a room are animated in the game and what they show of each frame, for a view of the level that is not compiled. The texture packer of the engine of the level finds the
/// animations, so the view and the game agree about what moves.
/// </summary>
/// <remarks>It keeps what it found, so make a new one when the animated texture sets or the engine of the level change.</remarks>
public sealed class RoomTextureAnimations
{
    // The corners of an added face that the vertices of its triangles are.
    private static readonly byte[] s_cornersOfTriangle = [0, 1, 2];
    private static readonly byte[] s_cornersOfQuad = [0, 1, 2, 0, 2, 3];

    private readonly TextureAnimations _animations;
    private readonly TextureRules _rules;
    private readonly bool _isTombEngine;
    private readonly bool _hasSets;

    // What the packer answered for each texture area: the faces of a level share most of them.
    private readonly Dictionary<(TextureArea Area, bool IsForTriangle), FaceTexture?> _answers = [];

    // The animation of each texture info; null for one that stands still. The packer numbers the frames of an animation when the first face shows it.
    private readonly List<FaceAnimation?> _animationOfTexInfo = [];
    private int _knownAnimations;

    // The corners of the frame that the vertices of a face show, for each order of the corners of a face and each way in which it can lie on its frame.
    private readonly Dictionary<(int Order, FaceTexture Turn), byte[]> _corners = [];

    /// <summary>Prepares the animated texture sets of a level.</summary>
    /// <param name="settings">The settings of the level.</param>
    public RoomTextureAnimations(LevelSettings settings)
    {
        var counter = new TexInfoCounter();

        _rules = settings.Engine.Textures;
        _isTombEngine = CompilerChoice.UsesTombEngineCompiler(settings);
        _hasSets = settings.AnimatedTextureSets.Count > 0;
        _animations = _isTombEngine ? TombEngineTexInfoManager.PrepareRoomAnimations(settings, counter) : TexInfoManager.PrepareRoomAnimations(settings, counter);
    }

    /// <summary>Finds the animated faces of a room.</summary>
    /// <param name="room">The room, with its geometry built. A hidden room has no faces in the game.</param>
    /// <returns>The faces in the order of their vertices, without those that stand still.</returns>
    public IReadOnlyList<AnimatedRoomFace> Find(Room room)
    {
        if (!_hasSets)
            return [];

        var faces = new List<AnimatedRoomFace>();

        foreach (WrittenRoomFace face in RoomGeometryFaces.Written(room, _rules.MaxFaceSpan, null))
        {
            Add(face.Face.FirstVertex, face.FrontTexture, face.IsTriangle, room.Drawn.CornersOfVertices(face.Face));
        }

        faces.Sort(static (first, second) => first.FirstVertex.CompareTo(second.FirstVertex));

        if (room.Added is { } added && !room.Properties.Hidden)
            AddAddedFaces(added);

        return faces;

        void AddAddedFaces(AddedRoomFaces added)
        {
            foreach (AddedRoomTriangle triangle in added.GetTriangles())
            {
                if (!triangle.IsFirstOfFace)
                    continue;

                TextureArea texture = added.TextureOf(triangle.Face);
                bool isTriangle = triangle.Face.CornerCount == 3;

                if (!texture.TextureIsInvisible && !texture.TextureIsUnavailable)
                    Add(triangle.FirstVertex, texture, isTriangle, isTriangle ? s_cornersOfTriangle : s_cornersOfQuad);
            }
        }

        void Add(int firstVertex, TextureArea texture, bool isTriangle, ReadOnlySpan<byte> cornersOfVertices)
        {
            if (Ask(texture, isTriangle) is { } answer && _animationOfTexInfo[answer.TexInfoIndex] is { } animation)
                faces.Add(new AnimatedRoomFace(firstVertex, GetCorners(cornersOfVertices, isTriangle, answer), animation, texture.DoubleSided));
        }
    }

    private FaceTexture? Ask(TextureArea area, bool isTriangle)
    {
        if (!_answers.TryGetValue((area, isTriangle), out FaceTexture? answer))
        {
            answer = _animations.Find(new TextureRequest(PixelSnap.Snap(area), TextureDestination.RoomOrAggressive, isTriangle));
            _answers.Add((area, isTriangle), answer);

            for (; _knownAnimations < _animations.Shown.Count; _knownAnimations++)
                AddFramesOf(_animations.Shown[_knownAnimations]);
        }

        return answer;
    }

    private void AddFramesOf(TextureAnimation animation)
    {
        (TextureArea Area, int Number, int TexInfoIndex)[] frames =
        [
            .. animation.Areas.Parents
                .SelectMany(static parent => parent.Children.Select(child => (Area: GetArea(parent, child), Number: child.FrameNumber ?? 0, child.TexInfoIndex)))
                .OrderBy(static frame => frame.Number)
        ];

        TextureArea[] areas = [.. frames.Select(static frame => frame.Area)];
        bool scrolls = Scrolls(animation.Origin);
        bool standsStill = StandsStill(animation.Origin) || areas.All(area => area == areas[0]);

        for (int i = 0; i < frames.Length; i++)
        {
            while (_animationOfTexInfo.Count <= frames[i].TexInfoIndex)
                _animationOfTexInfo.Add(null);

            // The game scrolls each frame by itself.
            if (scrolls)
                _animationOfTexInfo[frames[i].TexInfoIndex] = new FaceAnimation(animation.Origin, [areas[i]], 0, true);
            else if (!standsStill)
                _animationOfTexInfo[frames[i].TexInfoIndex] = new FaceAnimation(animation.Origin, areas, i, false);
        }
    }

    private static TextureArea GetArea(ParentTextureArea parent, ChildTextureArea child)
    {
        var area = new TextureArea { Texture = parent.Texture, BlendMode = child.BlendMode };

        for (int i = 0; i < 4; i++)
            area.SetTexCoord(i, child.AbsCoord[Math.Min(i, child.AbsCoord.Length - 1)]);

        return area;
    }

    // An engine that does not scroll a set plays its frames. The classic compiler writes all kinds of scrolling sets for an engine that knows one of them.
    private bool Scrolls(AnimatedTextureSet set)
        => _isTombEngine
            ? set.AnimationType == AnimatedTextureAnimationType.UVRotate
            : set.IsUvRotate && _rules.Plays(AnimatedTextureAnimationType.UVRotate);

    // A trigger moves the frames of the one kind on, and the other one plays a video instead of its frames.
    private bool StandsStill(AnimatedTextureSet set)
        => set.AnimationType is AnimatedTextureAnimationType.PFrames or AnimatedTextureAnimationType.Video && _rules.Plays(set.AnimationType);

    private byte[] GetCorners(ReadOnlySpan<byte> cornersOfVertices, bool isTriangle, FaceTexture answer)
    {
        // The turn alone counts, so that all animations share the few arrays.
        var turn = new FaceTexture(0, answer.Rotation) { ConvertToQuad = answer.ConvertToQuad, FirstQuadCorner = answer.FirstQuadCorner };

        // The corners written behind each other, with a one before them for their number.
        int order = 1;

        foreach (byte corner in cornersOfVertices)
            order = (order << 2) | corner;

        if (!_corners.TryGetValue((order, turn), out byte[]? corners))
        {
            corners = cornersOfVertices.ToArray();

            for (int i = 0; i < corners.Length; i++)
                corners[i] = GetFrameCorner(corners[i], turn, isTriangle);

            _corners.Add((order, turn), corners);
        }

        return corners;
    }

    // The reverse of what the compilers do with the vertices of a face (FaceCorners.Turn and ClassicFaces.AddTriangle).
    private static byte GetFrameCorner(int corner, FaceTexture turn, bool isTriangle)
    {
        if (isTriangle && turn.ConvertToQuad)
            return (byte)(((corner - turn.FirstQuadCorner + 3) % 3 + turn.Rotation) % 4);

        return (byte)((corner + turn.Rotation) % (isTriangle ? 3 : 4));
    }
}
