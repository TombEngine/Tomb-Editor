using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using TombLib;
using TombLib.LevelData;
using TombLib.Types;
using TombLib.Utils;
using TombLib.Wad;
using static TestSupport.Invariant;

namespace TestSupport;

/// <summary>
/// Renders a <see cref="Wad2"/> as a deterministic, readable text, so that a characterization test can compare what a wad operation
/// did with a golden file. The text has no time stamps, no file names, no GUIDs and no hashes that depend on a process: every number
/// uses the invariant culture with a fixed precision, objects are sorted by the key they are stored under (the id of the object itself
/// is printed when it differs), meshes and textures are named by the order in which the dump first meets them (so a mesh that two
/// bones share shows as the same Mx), and a texture is the same texture when its pixels are the same, like in the Wad2 writer. Large
/// arrays (vertices, polygons, texture areas, key frames) are reduced to a stable checksum of their formatted values next to their counts.
/// </summary>
internal static class WadTextDump
{
    private const string Indent = "  ";

    /// <summary>Renders the whole wad.</summary>
    public static string Dump(Wad2 wad, DumpOptions? options = null)
    {
        var context = new DumpContext(options ?? new DumpOptions());
        var body = context.Body;

        body.AppendLine("wad");
        body.AppendLine(Indent + "gameVersion=" + wad.GameVersion);
        body.AppendLine(Indent + "userNotes=" + Quote(wad.UserNotes));
        body.AppendLine(Indent + "counts: moveables=" + I(wad.Moveables.Count) + " statics=" + I(wad.Statics.Count)
            + " spriteSequences=" + I(wad.SpriteSequences.Count) + " animatedTextureSets=" + I(wad.AnimatedTextureSets.Count)
            + " soundInfos=" + I(wad.Sounds?.SoundInfos.Count ?? 0));

        foreach (var (key, moveable) in wad.Moveables)
            DumpMoveable(context, key, moveable);

        foreach (var (key, @static) in wad.Statics)
            DumpStatic(context, key, @static);

        foreach (var (key, sequence) in wad.SpriteSequences)
            DumpSpriteSequence(context, key, sequence);

        foreach (var set in wad.AnimatedTextureSets)
            DumpAnimatedTextureSet(context, set);

        DumpSounds(context, wad.Sounds);
        DumpTextureTable(context);

        return context.Body.ToString();
    }

    /// <summary>Renders one animation on its own (for the animation XML export and import).</summary>
    public static string DumpAnimation(WadAnimation animation)
    {
        var builder = new StringBuilder();
        AppendAnimation(builder, Indent, animation, 0, plainDecimals: null);
        return builder.ToString();
    }

    /// <summary>What to print in full instead of as a checksum.</summary>
    internal sealed class DumpOptions
    {
        /// <summary>Gets the animations (moveable id and index) whose key frames are printed one by one, so that a change shows in the diff.</summary>
        public HashSet<(uint MoveableId, int Animation)> PlainKeyFrames { get; } = [];

        /// <summary>Gets or sets the number of decimals of a plainly printed key frame.</summary>
        public int PlainDecimals { get; set; } = 2;
    }

    private sealed class DumpContext
    {
        private readonly Dictionary<WadTexture, int> _textureIndex = [];
        private readonly List<WadTexture> _textures = [];
        private readonly Dictionary<object, int> _meshIndex = new(ReferenceEqualityComparer.Instance);

        public DumpContext(DumpOptions options) => Options = options;

        public StringBuilder Body { get; } = new();

        public DumpOptions Options { get; }

        public IReadOnlyList<WadTexture> Textures => _textures;

        public int IndexOf(Texture? texture)
        {
            if (texture is not WadTexture wadTexture)
                return -1;

            if (!_textureIndex.TryGetValue(wadTexture, out int index))
            {
                index = _textures.Count;
                _textureIndex.Add(wadTexture, index);
                _textures.Add(wadTexture);
            }

            return index;
        }

        /// <summary>Gets the number of a mesh instance, and whether this call met it for the first time.</summary>
        public int IndexOf(WadMesh mesh, out bool isNew)
        {
            isNew = !_meshIndex.TryGetValue(mesh, out int index);

            if (isNew)
            {
                index = _meshIndex.Count;
                _meshIndex.Add(mesh, index);
            }

            return index;
        }
    }

    private static string Key(uint key, uint id)
        => I(key) + (key == id ? string.Empty : " KEY/ID MISMATCH id=" + I(id));

    // Only an object that was resized has a scale to tell.
    private static void AppendScale(StringBuilder body, WadScaleNote? note)
    {
        if (note is not null)
            body.AppendLine(Indent + "scale=" + V(note.Factors) + " movement=" + V(note.MovementFactors) + " withMovement=" + note.ResizedMovement + " changedParts=" + note.HasChangedParts);
    }

    private static void DumpMoveable(DumpContext context, WadMoveableId key, WadMoveable moveable)
    {
        var body = context.Body;

        body.AppendLine();
        body.AppendLine("moveable " + Key(key.TypeId, moveable.Id.TypeId));
        body.AppendLine(Indent + "bones=" + I(moveable.Bones.Count) + " animations=" + I(moveable.Animations.Count)
            + " skin=" + (moveable.Skin is null ? "none" : "yes"));
        AppendLua(body, Indent, moveable.LuaProperties.GetAll());
        AppendScale(body, moveable.ScaleNote);

        for (int i = 0; i < moveable.Bones.Count; i++)
        {
            var bone = moveable.Bones[i];
            body.AppendLine(Indent + "bone[" + I(i) + "] name=" + Quote(bone.Name) + " opcode=" + bone.OpCode
                + " translation=" + V(bone.Translation));
            AppendMesh(context, Indent + Indent, bone.Mesh);
        }

        if (moveable.Skin is not null)
        {
            body.AppendLine(Indent + "skin");
            AppendMesh(context, Indent + Indent, moveable.Skin);
        }

        for (int i = 0; i < moveable.Animations.Count; i++)
        {
            int? plainDecimals = context.Options.PlainKeyFrames.Contains((key.TypeId, i)) ? context.Options.PlainDecimals : null;
            AppendAnimation(body, Indent, moveable.Animations[i], i, plainDecimals);
        }
    }

    private static void DumpStatic(DumpContext context, WadStaticId key, WadStatic @static)
    {
        var body = context.Body;

        body.AppendLine();
        body.AppendLine("static " + Key(key.TypeId, @static.Id.TypeId));
        body.AppendLine(Indent + "flags=" + I(@static.Flags) + " ambientLight=" + I(@static.AmbientLight)
            + " shatter=" + @static.Shatter + " shatterSoundId=" + I(@static.ShatterSoundID));
        body.AppendLine(Indent + "visibilityBox=" + Box(@static.VisibilityBox) + " collisionBox=" + Box(@static.CollisionBox));

        for (int i = 0; i < @static.Lights.Count; i++)
        {
            var light = @static.Lights[i];
            body.AppendLine(Indent + "light[" + I(i) + "] position=" + V(light.Position) + " radius=" + F(light.Radius)
                + " intensity=" + F(light.Intensity));
        }

        AppendLua(body, Indent, @static.LuaProperties.GetAll());
        AppendScale(body, @static.ScaleNote);
        AppendMesh(context, Indent, @static.Mesh);
    }

    private static void DumpSpriteSequence(DumpContext context, WadSpriteSequenceId key, WadSpriteSequence sequence)
    {
        var body = context.Body;

        body.AppendLine();
        body.AppendLine("spriteSequence " + Key(key.TypeId, sequence.Id.TypeId) + " sprites=" + I(sequence.Sprites.Count));

        for (int i = 0; i < sequence.Sprites.Count; i++)
        {
            var sprite = sequence.Sprites[i];
            body.AppendLine(Indent + "sprite[" + I(i) + "] texture=T" + I(context.IndexOf(sprite.Texture))
                + " alignment=(" + I(sprite.Alignment.Start.X) + "," + I(sprite.Alignment.Start.Y) + ","
                + I(sprite.Alignment.End.X) + "," + I(sprite.Alignment.End.Y) + ")");
        }
    }

    private static void DumpAnimatedTextureSet(DumpContext context, AnimatedTextureSet set)
    {
        var body = context.Body;

        body.AppendLine();
        body.AppendLine("animatedTextureSet name=" + Quote(set.Name) + " type=" + set.AnimationType + " fps=" + F(set.Fps)
            + " uvRotate=" + I(set.UvRotate) + " tenUvRotateDirection=" + F(set.TenUvRotateDirection)
            + " tenUvRotateSpeed=" + F(set.TenUvRotateSpeed) + " frames=" + I(set.Frames.Count));

        for (int i = 0; i < set.Frames.Count; i++)
        {
            var frame = set.Frames[i];
            body.AppendLine(Indent + "frame[" + I(i) + "] texture=T" + I(context.IndexOf(frame.Texture))
                + " uv=" + V(frame.TexCoord0) + V(frame.TexCoord1) + V(frame.TexCoord2) + V(frame.TexCoord3)
                + " repeat=" + I(frame.Repeat));
        }
    }

    private static void DumpSounds(DumpContext context, WadSounds? sounds)
    {
        var body = context.Body;

        body.AppendLine();
        body.AppendLine("sounds count=" + I(sounds?.SoundInfos.Count ?? 0));

        if (sounds is null)
            return;

        // SoundCatalog and AddToLevel are not serialized (XmlIgnore), and a sample is named by its file name without the folder.
        foreach (var info in sounds.SoundInfos.OrderBy(s => s.Id))
        {
            body.AppendLine(Indent + "sound " + I(info.Id) + " name=" + Quote(info.Name) + " volume=" + I(info.Volume)
                + " range=" + I(info.RangeInSectors) + " chance=" + I(info.Chance) + " pitch=" + I(info.PitchFactor)
                + " noPanning=" + info.DisablePanning + " randomPitch=" + info.RandomizePitch
                + " randomVolume=" + info.RandomizeVolume + " loop=" + info.LoopBehaviour + " global=" + info.Global
                + " indexed=" + info.Indexed);

            foreach (var sample in info.Samples ?? [])
                body.AppendLine(Indent + Indent + "sample " + Quote(Path.GetFileName(sample.FileName)));
        }
    }

    private static void DumpTextureTable(DumpContext context)
    {
        var body = context.Body;

        body.AppendLine();
        body.AppendLine("textures count=" + I(context.Textures.Count));

        for (int i = 0; i < context.Textures.Count; i++)
        {
            var image = context.Textures[i].Image;
            body.AppendLine(Indent + "T" + I(i) + " size=" + I(image.Width) + "x" + I(image.Height) + " pixels=" + TextChecksum.Of(image.ToByteArray()));
        }
    }

    private static void AppendMesh(DumpContext context, string indent, WadMesh? mesh)
    {
        var body = context.Body;

        if (mesh is null)
        {
            body.AppendLine(indent + "mesh none");
            return;
        }

        int meshNumber = context.IndexOf(mesh, out bool isNew);

        if (!isNew)
        {
            body.AppendLine(indent + "mesh M" + I(meshNumber) + " (the same instance as listed above)");
            return;
        }

        int quads = mesh.Polys.Count(p => p.Shape == WadPolygonShape.Quad);

        body.AppendLine(indent + "mesh M" + I(meshNumber) + " name=" + Quote(mesh.Name) + " lighting=" + mesh.LightingType + " hidden=" + mesh.Hidden
            + " vertices=" + I(mesh.VertexPositions.Count) + " polys=" + I(mesh.Polys.Count) + " quads=" + I(quads)
            + " triangles=" + I(mesh.Polys.Count - quads));
        body.AppendLine(indent + Indent + "sphere center=" + V(mesh.BoundingSphere.Center) + " radius=" + F(mesh.BoundingSphere.Radius)
            + " box=" + Box(mesh.BoundingBox));
        body.AppendLine(indent + Indent + "positions=" + TextChecksum.OfLines(mesh.VertexPositions.Select(v => V(v))));
        body.AppendLine(indent + Indent + "normals count=" + I(mesh.VertexNormals.Count) + " " + TextChecksum.OfLines(mesh.VertexNormals.Select(v => V(v))));
        body.AppendLine(indent + Indent + "colors count=" + I(mesh.VertexColors.Count) + " " + TextChecksum.OfLines(mesh.VertexColors.Select(v => V(v))));
        body.AppendLine(indent + Indent + "weights count=" + I(mesh.VertexWeights.Count) + " "
            + TextChecksum.OfLines(mesh.VertexWeights.Select(w => string.Join(",", w.Index.Zip(w.Weight, (i, f) => I(i) + ":" + F(f))))));
        body.AppendLine(indent + Indent + "attributes count=" + I(mesh.VertexAttributes.Count) + " "
            + TextChecksum.OfLines(mesh.VertexAttributes.Select(a => I(a.Glow) + "," + I(a.Move))));

        body.AppendLine(indent + Indent + "polygons=" + TextChecksum.OfLines(mesh.Polys.Select(PolygonGeometry)));
        body.AppendLine(indent + Indent + "textureAreas=" + TextChecksum.OfLines(mesh.Polys.Select(p => TextureArea(context, p))));

        var usage = mesh.Polys
            .GroupBy(p => context.IndexOf(p.Texture.Texture))
            .OrderBy(g => g.Key)
            .Select(g => "T" + I(g.Key) + "x" + I(g.Count()));
        body.AppendLine(indent + Indent + "textureUse=" + string.Join(",", usage));
    }

    private static string PolygonGeometry(WadPolygon polygon)
    {
        string indices = polygon.Shape == WadPolygonShape.Quad
            ? I(polygon.Index0) + "," + I(polygon.Index1) + "," + I(polygon.Index2) + "," + I(polygon.Index3)
            : I(polygon.Index0) + "," + I(polygon.Index1) + "," + I(polygon.Index2);

        return polygon.Shape + " " + indices + " shine=" + I(polygon.ShineStrength);
    }

    private static string TextureArea(DumpContext context, WadPolygon polygon)
    {
        var area = polygon.Texture;
        var coordinates = V(area.TexCoord0) + V(area.TexCoord1) + V(area.TexCoord2);

        if (polygon.Shape == WadPolygonShape.Quad)
            coordinates += V(area.TexCoord3);

        return "T" + I(context.IndexOf(area.Texture)) + " " + coordinates + " parent=" + V(area.ParentArea.Start) + V(area.ParentArea.End)
            + " blend=" + area.BlendMode + " doubleSided=" + area.DoubleSided;
    }

    private static void AppendAnimation(StringBuilder body, string indent, WadAnimation animation, int index, int? plainDecimals)
    {
        body.AppendLine(indent + "animation[" + I(index) + "] name=" + Quote(animation.Name) + " frameRate=" + I(animation.FrameRate)
            + " state=" + I(animation.StateId) + " endFrame=" + I(animation.EndFrame) + " next=" + I(animation.NextAnimation)
            + ":" + I(animation.NextFrame));
        body.AppendLine(indent + Indent + "velocity start=" + F(animation.StartVelocity) + " end=" + F(animation.EndVelocity)
            + " lateralStart=" + F(animation.StartLateralVelocity) + " lateralEnd=" + F(animation.EndLateralVelocity));
        body.AppendLine(indent + Indent + "blend frames=" + I(animation.BlendFrameCount) + " curve=" + Curve(animation.BlendCurve)
            + " rootMotion=" + animation.RootMotion.Flags);

        for (int i = 0; i < animation.StateChanges.Count; i++)
        {
            var change = animation.StateChanges[i];
            body.AppendLine(indent + Indent + "stateChange[" + I(i) + "] state=" + I(change.StateId) + " dispatches=" + I(change.Dispatches.Count));

            for (int j = 0; j < change.Dispatches.Count; j++)
            {
                var dispatch = change.Dispatches[j];
                body.AppendLine(indent + Indent + Indent + "dispatch[" + I(j) + "] in=" + I(dispatch.InFrame) + " out=" + I(dispatch.OutFrame)
                    + " next=" + I(dispatch.NextAnimation) + ":" + I(dispatch.NextLowFrame) + "-" + I(dispatch.NextHighFrame)
                    + " blend=" + I(dispatch.BlendFrames) + " curve=" + Curve(dispatch.BlendCurve));
            }
        }

        for (int i = 0; i < animation.AnimCommands.Count; i++)
        {
            var command = animation.AnimCommands[i];
            body.AppendLine(indent + Indent + "command[" + I(i) + "] " + command.Type + " " + I(command.Parameter1) + "," + I(command.Parameter2)
                + "," + I(command.Parameter3));
        }

        int angleCount = animation.KeyFrames.Count == 0 ? 0 : animation.KeyFrames.Max(k => k.Angles.Count);
        // A plainly printed animation has no checksum: its values come from trigonometry, so only the printed ones (at fewer decimals) are stable.
        string summary = plainDecimals is null ? " " + TextChecksum.OfLines(animation.KeyFrames.Select(frame => KeyFrame(frame, 4))) : string.Empty;
        body.AppendLine(indent + Indent + "keyFrames=" + I(animation.KeyFrames.Count) + " anglesPerFrame=" + I(angleCount) + summary);

        if (plainDecimals is int decimals)
        {
            for (int i = 0; i < animation.KeyFrames.Count; i++)
                body.AppendLine(indent + Indent + Indent + "frame[" + I(i) + "] " + KeyFrame(animation.KeyFrames[i], decimals));
        }
    }

    private static string KeyFrame(WadKeyFrame frame, int decimals)
        => "offset=" + V(frame.Offset, decimals) + " box=" + Box(frame.BoundingBox, decimals)
            + " angles=" + string.Join(";", frame.Angles.Select(a => Angle(a.Rotations, decimals)));

    /// <summary>Formats an angle in degrees; a value that rounds up to 360 is written as 0, because both mean the same angle and a float error decides which one a conversion produces.</summary>
    private static string Angle(Vector3 degrees, int decimals)
        => "(" + AngleComponent(degrees.X, decimals) + "," + AngleComponent(degrees.Y, decimals) + "," + AngleComponent(degrees.Z, decimals) + ")";

    private static string AngleComponent(float degrees, int decimals)
        => F(MathF.Round(degrees, decimals, MidpointRounding.AwayFromZero) >= 360.0f ? 0.0f : degrees, decimals);

    private static void AppendLua(StringBuilder body, string indent, IEnumerable<KeyValuePair<string, string>> properties)
    {
        foreach (var property in properties.OrderBy(p => p.Key, StringComparer.Ordinal))
            body.AppendLine(indent + "lua " + Quote(property.Key) + "=" + Quote(property.Value));
    }

    private static string Curve(BezierCurve2 curve)
        => V(curve.Start) + V(curve.StartHandle) + V(curve.EndHandle) + V(curve.End);

    private static string Box(BoundingBox box, int decimals = 4)
        => "[" + V(box.Minimum, decimals) + ".." + V(box.Maximum, decimals) + "]";

    private static string Quote(string? text)
        => text is null ? "null" : "\"" + text.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "\\r").Replace("\n", "\\n") + "\"";
}
