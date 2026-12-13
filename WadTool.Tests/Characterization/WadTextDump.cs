using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Text;
using TombLib;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;

namespace WadTool.Tests.Characterization;

/// <summary>
/// Renders a <see cref="Wad2"/> as a deterministic, readable text, so that a characterization test can compare what a wad operation
/// did with a golden file. The text has no time stamps, no file names, no GUIDs and no hashes that depend on a process: floats use a
/// fixed precision and the invariant culture, objects are sorted by id, and a texture is named by its index in the list of distinct
/// textures (a texture is the same texture when its pixels are the same, like in the Wad2 writer). Large arrays (vertices, polygons,
/// texture areas, key frames) are reduced to a stable checksum of their formatted values next to their counts.
/// </summary>
internal static class WadTextDump
{
    private const string Indent = "  ";

    /// <summary>Renders the whole wad.</summary>
    public static string Dump(Wad2 wad)
    {
        var context = new DumpContext();
        var body = context.Body;

        body.AppendLine("wad");
        body.AppendLine(Indent + "gameVersion=" + wad.GameVersion);
        body.AppendLine(Indent + "soundSystem=Xml");
        body.AppendLine(Indent + "userNotes=" + Quote(wad.UserNotes));
        body.AppendLine(Indent + "counts: moveables=" + wad.Moveables.Count + " statics=" + wad.Statics.Count
            + " spriteSequences=" + wad.SpriteSequences.Count + " animatedTextureSets=" + wad.AnimatedTextureSets.Count
            + " soundInfos=" + (wad.Sounds?.SoundInfos.Count ?? 0));

        foreach (var moveable in wad.Moveables.Values.OrderBy(m => m.Id.TypeId))
            DumpMoveable(context, moveable);

        foreach (var @static in wad.Statics.Values.OrderBy(s => s.Id.TypeId))
            DumpStatic(context, @static);

        foreach (var sequence in wad.SpriteSequences.Values.OrderBy(s => s.Id.TypeId))
            DumpSpriteSequence(context, sequence);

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
        AppendAnimation(builder, Indent, animation, 0);
        return builder.ToString();
    }

    private sealed class DumpContext
    {
        public StringBuilder Body { get; } = new();

        private readonly Dictionary<WadTexture, int> _textureIndex = [];
        private readonly List<WadTexture> _textures = [];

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
    }

    private static void DumpMoveable(DumpContext context, WadMoveable moveable)
    {
        var body = context.Body;

        body.AppendLine();
        body.AppendLine("moveable " + moveable.Id.TypeId);
        body.AppendLine(Indent + "bones=" + moveable.Bones.Count + " animations=" + moveable.Animations.Count
            + " skin=" + (moveable.Skin is null ? "none" : "yes"));
        AppendLua(body, Indent, moveable.LuaProperties.GetAll());

        for (int i = 0; i < moveable.Bones.Count; i++)
        {
            var bone = moveable.Bones[i];
            body.AppendLine(Indent + "bone[" + i + "] name=" + Quote(bone.Name) + " opcode=" + bone.OpCode
                + " translation=" + V(bone.Translation) + " mesh=" + Quote(bone.Mesh?.Name));
            AppendMesh(context, Indent + Indent, bone.Mesh);
        }

        if (moveable.Skin is not null)
        {
            body.AppendLine(Indent + "skin");
            AppendMesh(context, Indent + Indent, moveable.Skin);
        }

        for (int i = 0; i < moveable.Animations.Count; i++)
            AppendAnimation(body, Indent, moveable.Animations[i], i);
    }

    private static void DumpStatic(DumpContext context, WadStatic @static)
    {
        var body = context.Body;

        body.AppendLine();
        body.AppendLine("static " + @static.Id.TypeId);
        body.AppendLine(Indent + "flags=" + @static.Flags + " ambientLight=" + @static.AmbientLight
            + " shatter=" + @static.Shatter + " shatterSoundId=" + @static.ShatterSoundID);
        body.AppendLine(Indent + "visibilityBox=" + Box(@static.VisibilityBox) + " collisionBox=" + Box(@static.CollisionBox));

        for (int i = 0; i < @static.Lights.Count; i++)
        {
            var light = @static.Lights[i];
            body.AppendLine(Indent + "light[" + i + "] position=" + V(light.Position) + " radius=" + F(light.Radius)
                + " intensity=" + F(light.Intensity));
        }

        AppendLua(body, Indent, @static.LuaProperties.GetAll());
        AppendMesh(context, Indent, @static.Mesh);
    }

    private static void DumpSpriteSequence(DumpContext context, WadSpriteSequence sequence)
    {
        var body = context.Body;

        body.AppendLine();
        body.AppendLine("spriteSequence " + sequence.Id.TypeId + " sprites=" + sequence.Sprites.Count);

        for (int i = 0; i < sequence.Sprites.Count; i++)
        {
            var sprite = sequence.Sprites[i];
            body.AppendLine(Indent + "sprite[" + i + "] texture=T" + context.IndexOf(sprite.Texture)
                + " alignment=(" + sprite.Alignment.Start.X + "," + sprite.Alignment.Start.Y + ","
                + sprite.Alignment.End.X + "," + sprite.Alignment.End.Y + ")");
        }
    }

    private static void DumpAnimatedTextureSet(DumpContext context, AnimatedTextureSet set)
    {
        var body = context.Body;

        body.AppendLine();
        body.AppendLine("animatedTextureSet name=" + Quote(set.Name) + " type=" + set.AnimationType + " fps=" + F(set.Fps)
            + " uvRotate=" + set.UvRotate + " tenUvRotateDirection=" + F(set.TenUvRotateDirection)
            + " tenUvRotateSpeed=" + F(set.TenUvRotateSpeed) + " frames=" + set.Frames.Count);

        for (int i = 0; i < set.Frames.Count; i++)
        {
            var frame = set.Frames[i];
            body.AppendLine(Indent + "frame[" + i + "] texture=T" + context.IndexOf(frame.Texture)
                + " uv=" + V(frame.TexCoord0) + V(frame.TexCoord1) + V(frame.TexCoord2) + V(frame.TexCoord3)
                + " repeat=" + frame.Repeat);
        }
    }

    private static void DumpSounds(DumpContext context, WadSounds? sounds)
    {
        var body = context.Body;

        body.AppendLine();
        body.AppendLine("sounds count=" + (sounds?.SoundInfos.Count ?? 0));

        if (sounds is null)
            return;

        // SoundCatalog and AddToLevel are not serialized (XmlIgnore), and a sample is named by its file name without the folder.
        foreach (var info in sounds.SoundInfos.OrderBy(s => s.Id))
        {
            body.AppendLine(Indent + "sound " + info.Id + " name=" + Quote(info.Name) + " volume=" + info.Volume
                + " range=" + info.RangeInSectors + " chance=" + info.Chance + " pitch=" + info.PitchFactor
                + " noPanning=" + info.DisablePanning + " randomPitch=" + info.RandomizePitch
                + " randomVolume=" + info.RandomizeVolume + " loop=" + info.LoopBehaviour + " global=" + info.Global
                + " indexed=" + info.Indexed);

            foreach (var sample in info.Samples ?? [])
                body.AppendLine(Indent + Indent + "sample " + Quote(System.IO.Path.GetFileName(sample.FileName)));
        }
    }

    private static void DumpTextureTable(DumpContext context)
    {
        var body = context.Body;

        body.AppendLine();
        body.AppendLine("textures count=" + context.Textures.Count);

        for (int i = 0; i < context.Textures.Count; i++)
        {
            var image = context.Textures[i].Image;
            body.AppendLine(Indent + "T" + i + " size=" + image.Width + "x" + image.Height + " pixels=" + Checksum.Of(image.ToByteArray()));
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

        int quads = mesh.Polys.Count(p => p.Shape == WadPolygonShape.Quad);

        body.AppendLine(indent + "mesh name=" + Quote(mesh.Name) + " lighting=" + mesh.LightingType + " hidden=" + mesh.Hidden
            + " vertices=" + mesh.VertexPositions.Count + " polys=" + mesh.Polys.Count + " quads=" + quads
            + " triangles=" + (mesh.Polys.Count - quads));
        body.AppendLine(indent + Indent + "sphere center=" + V(mesh.BoundingSphere.Center) + " radius=" + F(mesh.BoundingSphere.Radius)
            + " box=" + Box(mesh.BoundingBox));
        body.AppendLine(indent + Indent + "positions=" + Checksum.OfLines(mesh.VertexPositions.Select(v => V(v))));
        body.AppendLine(indent + Indent + "normals count=" + mesh.VertexNormals.Count + " " + Checksum.OfLines(mesh.VertexNormals.Select(v => V(v))));
        body.AppendLine(indent + Indent + "colors count=" + mesh.VertexColors.Count + " " + Checksum.OfLines(mesh.VertexColors.Select(v => V(v))));
        body.AppendLine(indent + Indent + "weights count=" + mesh.VertexWeights.Count + " "
            + Checksum.OfLines(mesh.VertexWeights.Select(w => string.Join(",", w.Index.Zip(w.Weight, (i, f) => i + ":" + F(f))))));
        body.AppendLine(indent + Indent + "attributes count=" + mesh.VertexAttributes.Count + " "
            + Checksum.OfLines(mesh.VertexAttributes.Select(a => a.Glow + "," + a.Move)));

        body.AppendLine(indent + Indent + "polygons=" + Checksum.OfLines(mesh.Polys.Select(PolygonGeometry)));
        body.AppendLine(indent + Indent + "textureAreas=" + Checksum.OfLines(mesh.Polys.Select(p => TextureArea(context, p))));

        var usage = mesh.Polys
            .GroupBy(p => context.IndexOf(p.Texture.Texture))
            .OrderBy(g => g.Key)
            .Select(g => "T" + g.Key + "x" + g.Count());
        body.AppendLine(indent + Indent + "textureUse=" + string.Join(",", usage));
    }

    private static string PolygonGeometry(WadPolygon polygon)
    {
        string indices = polygon.Shape == WadPolygonShape.Quad
            ? polygon.Index0 + "," + polygon.Index1 + "," + polygon.Index2 + "," + polygon.Index3
            : polygon.Index0 + "," + polygon.Index1 + "," + polygon.Index2;

        return polygon.Shape + " " + indices + " shine=" + polygon.ShineStrength;
    }

    private static string TextureArea(DumpContext context, WadPolygon polygon)
    {
        var area = polygon.Texture;
        var coordinates = V(area.TexCoord0) + V(area.TexCoord1) + V(area.TexCoord2);

        if (polygon.Shape == WadPolygonShape.Quad)
            coordinates += V(area.TexCoord3);

        return "T" + context.IndexOf(area.Texture) + " " + coordinates + " parent=" + V(area.ParentArea.Start) + V(area.ParentArea.End)
            + " blend=" + area.BlendMode + " doubleSided=" + area.DoubleSided;
    }

    private static void AppendAnimation(StringBuilder body, string indent, WadAnimation animation, int index)
    {
        body.AppendLine(indent + "animation[" + index + "] name=" + Quote(animation.Name) + " frameRate=" + animation.FrameRate
            + " state=" + animation.StateId + " endFrame=" + animation.EndFrame + " next=" + animation.NextAnimation
            + ":" + animation.NextFrame);
        body.AppendLine(indent + Indent + "velocity start=" + F(animation.StartVelocity) + " end=" + F(animation.EndVelocity)
            + " lateralStart=" + F(animation.StartLateralVelocity) + " lateralEnd=" + F(animation.EndLateralVelocity));
        body.AppendLine(indent + Indent + "blend frames=" + animation.BlendFrameCount + " curve=" + Curve(animation.BlendCurve)
            + " rootMotion=" + animation.RootMotion.Flags);

        for (int i = 0; i < animation.StateChanges.Count; i++)
        {
            var change = animation.StateChanges[i];
            body.AppendLine(indent + Indent + "stateChange[" + i + "] state=" + change.StateId + " dispatches=" + change.Dispatches.Count);

            for (int j = 0; j < change.Dispatches.Count; j++)
            {
                var dispatch = change.Dispatches[j];
                body.AppendLine(indent + Indent + Indent + "dispatch[" + j + "] in=" + dispatch.InFrame + " out=" + dispatch.OutFrame
                    + " next=" + dispatch.NextAnimation + ":" + dispatch.NextLowFrame + "-" + dispatch.NextHighFrame
                    + " blend=" + dispatch.BlendFrames + " curve=" + Curve(dispatch.BlendCurve));
            }
        }

        for (int i = 0; i < animation.AnimCommands.Count; i++)
        {
            var command = animation.AnimCommands[i];
            body.AppendLine(indent + Indent + "command[" + i + "] " + command.Type + " " + command.Parameter1 + "," + command.Parameter2
                + "," + command.Parameter3);
        }

        int angleCount = animation.KeyFrames.Count == 0 ? 0 : animation.KeyFrames.Max(k => k.Angles.Count);
        body.AppendLine(indent + Indent + "keyFrames=" + animation.KeyFrames.Count + " anglesPerFrame=" + angleCount + " "
            + Checksum.OfLines(animation.KeyFrames.Select(KeyFrame)));
    }

    private static string KeyFrame(WadKeyFrame frame)
        => "offset=" + V(frame.Offset) + " box=" + Box(frame.BoundingBox) + " angles=" + string.Join(";", frame.Angles.Select(a => V(a.Rotations)));

    private static void AppendLua(StringBuilder body, string indent, IEnumerable<KeyValuePair<string, string>> properties)
    {
        foreach (var property in properties.OrderBy(p => p.Key, StringComparer.Ordinal))
            body.AppendLine(indent + "lua " + Quote(property.Key) + "=" + Quote(property.Value));
    }

    private static string Curve(TombLib.Types.BezierCurve2 curve)
        => V(curve.Start) + V(curve.StartHandle) + V(curve.EndHandle) + V(curve.End);

    private static string Box(BoundingBox box)
        => "[" + V(box.Minimum) + ".." + V(box.Maximum) + "]";

    private static string Quote(string? text)
        => text is null ? "null" : "\"" + text.Replace("\r", "\\r").Replace("\n", "\\n") + "\"";

    /// <summary>Formats a float with four decimals and no negative zero, in the invariant culture.</summary>
    private static string F(float value)
    {
        string text = value.ToString("F4", CultureInfo.InvariantCulture);
        return text == "-0.0000" ? "0.0000" : text;
    }

    private static string V(Vector2 value) => "(" + F(value.X) + "," + F(value.Y) + ")";

    private static string V(Vector3 value) => "(" + F(value.X) + "," + F(value.Y) + "," + F(value.Z) + ")";
}
