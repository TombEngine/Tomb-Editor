using System;
using System.Collections.Generic;
using System.Numerics;
using TombLib;
using TombLib.LevelData;
using TombLib.LuaProperties;
using TombLib.Types;
using TombLib.Utils;
using TombLib.Wad;

namespace WadTool.Tests.Characterization;

/// <summary>
/// Builds the small wads of the characterization tests in code: no external files, every value from a formula, so every run
/// builds the same wad. Textures are made in memory (no magenta and no fully transparent pixel, because the Wad2 loader turns those into
/// something else on load).
/// </summary>
internal static class WadFixture
{
    static WadFixture() => CatalogSetup.Ensure();

    /// <summary>
    /// The ids of the objects of <see cref="Create"/>. The TR4 moveables have exactly one Tomb Engine slot each, and the sprite sequence is
    /// DEFAULT_SPRITES, which has a Tomb Engine slot too, so the conversion has no choice to make and drops nothing.
    /// </summary>
    public static readonly uint[] MoveableIds = [35, 37, 39];
    public static readonly uint[] StaticIds = [5, 6];
    public const uint SpriteSequenceId = 463;

    /// <summary>The moveable of the fixture that has bones, a skin, animations, state changes and commands.</summary>
    public const uint RichMoveableId = 35;

    /// <summary>The ids that <see cref="CreateSource"/> adds (no id of <see cref="Create"/>); the sequence is MISC_SPRITES.</summary>
    public const uint SourceMoveableId = 41;
    public const uint SourceStaticId = 7;
    public const uint SourceSpriteSequenceId = 464;

    /// <summary>The destination wad: three moveables, two statics, one sprite sequence, three textures, an animated texture set and one sound.</summary>
    public static Wad2 Create()
    {
        var texture0 = GradientTexture(64, 64);
        var texture1 = CheckerTexture(32, 32);
        var texture2 = StripeTexture(128, 32);

        var wad = new Wad2 { GameVersion = TRVersion.Game.TR4, UserNotes = "characterization fixture" };

        wad.Moveables.Add(new WadMoveableId(35), RichMoveable(35, texture0, texture1));
        wad.Moveables.Add(new WadMoveableId(37), SimpleMoveable(37, texture1, texture2));
        wad.Moveables.Add(new WadMoveableId(39), BareMoveable(39, texture2));

        wad.Statics.Add(new WadStaticId(5), Static(5, texture0, WadMeshLightingType.VertexColors));
        wad.Statics.Add(new WadStaticId(6), Static(6, texture2, WadMeshLightingType.Normals));

        var sequence = new WadSpriteSequence(new WadSpriteSequenceId(SpriteSequenceId));
        sequence.Sprites.Add(Sprite(16, 16, 1));
        sequence.Sprites.Add(Sprite(32, 16, 2));
        wad.SpriteSequences.Add(sequence.Id, sequence);

        wad.AnimatedTextureSets.Add(new AnimatedTextureSet
        {
            Name = "FixtureWater",
            AnimationType = AnimatedTextureAnimationType.Frames,
            Fps = 8.0f,
            UvRotate = 2,
            Frames =
            [
                new AnimatedTextureFrame
                {
                    Texture = texture1,
                    TexCoord0 = new Vector2(0, 0),
                    TexCoord1 = new Vector2(16, 0),
                    TexCoord2 = new Vector2(16, 16),
                    TexCoord3 = new Vector2(0, 16),
                    Repeat = 2
                },
                new AnimatedTextureFrame
                {
                    Texture = texture2,
                    TexCoord0 = new Vector2(0, 0),
                    TexCoord1 = new Vector2(32, 0),
                    TexCoord2 = new Vector2(32, 16),
                    TexCoord3 = new Vector2(0, 16),
                    Repeat = 1
                }
            ]
        });

        wad.Sounds.SoundInfos.Add(new WadSoundInfo(5)
        {
            Name = "FIXTURE_SOUND",
            Volume = 80,
            RangeInSectors = 12,
            Chance = 50,
            PitchFactor = 3,
            RandomizePitch = true,
            LoopBehaviour = WadSoundLoopBehaviour.OneShotRewound,
            Samples = [new WadSample("fixture_a.wav"), new WadSample("fixture_b.wav")]
        });

        return wad;
    }

    /// <summary>A second wad to copy objects from: one moveable, one static and one sprite sequence (none of their ids is in <see cref="Create"/>).</summary>
    public static Wad2 CreateSource()
    {
        // The first texture has the pixels of a texture of the destination (it is the same texture there), the second one is new.
        var shared = GradientTexture(64, 64);
        var extra = StripeTexture(48, 48);

        var wad = new Wad2 { GameVersion = TRVersion.Game.TR4, UserNotes = "characterization source" };

        wad.Moveables.Add(new WadMoveableId(SourceMoveableId), SimpleMoveable(SourceMoveableId, shared, extra));
        wad.Statics.Add(new WadStaticId(SourceStaticId), Static(SourceStaticId, extra, WadMeshLightingType.Normals));

        var sequence = new WadSpriteSequence(new WadSpriteSequenceId(SourceSpriteSequenceId));
        sequence.Sprites.Add(Sprite(24, 24, 3));
        wad.SpriteSequences.Add(sequence.Id, sequence);

        return wad;
    }

    /// <summary>A moveable with four bones (a branching skeleton), a skin, three animations (state changes, commands, TEN fields) and a Lua property.</summary>
    public static WadMoveable RichMoveable(uint id, WadTexture first, WadTexture second)
    {
        var moveable = new WadMoveable(new WadMoveableId(id));

        AddBone(moveable, "Root", WadLinkOpcode.NotUseStack, new Vector3(0, 0, 0), Mesh("M" + id + "_Root", 8, first, 1, WadMeshLightingType.Normals));
        AddBone(moveable, "Spine", WadLinkOpcode.Push, new Vector3(0, -256, 0), Mesh("M" + id + "_Spine", 6, second, 2, WadMeshLightingType.Normals, skinned: true));
        AddBone(moveable, "ArmLeft", WadLinkOpcode.Push, new Vector3(-128, -64, 0), Mesh("M" + id + "_ArmLeft", 5, first, 3, WadMeshLightingType.VertexColors));
        AddBone(moveable, "ArmRight", WadLinkOpcode.Pop, new Vector3(128, -64, 0), Mesh("M" + id + "_ArmRight", 5, second, 4, WadMeshLightingType.VertexColors));

        moveable.Skin = Mesh("M" + id + "_Skin", 7, first, 9, WadMeshLightingType.Normals);
        moveable.LuaProperties.SetValue("Health", "40");
        moveable.LuaProperties.SetValue("Name", "rich");

        moveable.Animations.Add(Animation("Stand", frameRate: 2, state: 0, keyFrames: 4, boneCount: 4, nextAnimation: 1, nextFrame: 0));
        moveable.Animations.Add(Animation("Walk", frameRate: 1, state: 1, keyFrames: 6, boneCount: 4, nextAnimation: 2, nextFrame: 1));
        moveable.Animations.Add(Animation("Jump", frameRate: 3, state: 2, keyFrames: 3, boneCount: 4, nextAnimation: 0, nextFrame: 0));

        var walk = moveable.Animations[1];
        walk.StartVelocity = 12.5f;
        walk.EndVelocity = 20.0f;
        walk.StartLateralVelocity = 1.5f;
        walk.EndLateralVelocity = 2.5f;
        walk.BlendFrameCount = 4;
        walk.BlendCurve = new BezierCurve2(new Vector2(0, 0), new Vector2(1, 1), new Vector2(0.25f, 0.0f), new Vector2(0.75f, 1.0f));
        walk.RootMotion = new WadAnimRootMotionSettings { Flags = WadAnimRootMotionFlags.TranslationX | WadAnimRootMotionFlags.RotationY };

        var change = new WadStateChange { StateId = 2 };
        change.Dispatches.Add(new WadAnimDispatch(1, 3, 2, 0));
        change.Dispatches.Add(new WadAnimDispatch(4, 5, 0, 1) { NextHighFrame = 2, BlendFrames = 3 });
        walk.StateChanges.Add(change);
        walk.StateChanges.Add(new WadStateChange { StateId = 0, Dispatches = { new WadAnimDispatch(0, 2, 0, 0) } });

        walk.AnimCommands.Add(new WadAnimCommand { Type = WadAnimCommandType.SetPosition, Parameter1 = 10, Parameter2 = -20, Parameter3 = 30 });
        walk.AnimCommands.Add(new WadAnimCommand { Type = WadAnimCommandType.PlaySound, Parameter1 = 3, Parameter2 = 5, Parameter3 = (short)WadSoundEnvironmentType.Land });
        walk.AnimCommands.Add(new WadAnimCommand { Type = WadAnimCommandType.FlipEffect, Parameter1 = 2, Parameter2 = 7, Parameter3 = (short)WadFootstepFlipeffectCondition.LeftFoot });
        walk.AnimCommands.Add(new WadAnimCommand { Type = WadAnimCommandType.EmptyHands });

        moveable.Animations[2].AnimCommands.Add(new WadAnimCommand { Type = WadAnimCommandType.SetJumpDistance, Parameter1 = 40, Parameter2 = 50 });

        return moveable;
    }

    /// <summary>A moveable with two bones and one animation.</summary>
    public static WadMoveable SimpleMoveable(uint id, WadTexture first, WadTexture second)
    {
        var moveable = new WadMoveable(new WadMoveableId(id));

        AddBone(moveable, "Body", WadLinkOpcode.NotUseStack, new Vector3(0, 0, 0), Mesh("M" + id + "_Body", 6, first, 5, WadMeshLightingType.Normals));
        AddBone(moveable, "Head", WadLinkOpcode.NotUseStack, new Vector3(0, -192, 32), Mesh("M" + id + "_Head", 5, second, 6, WadMeshLightingType.Normals));
        moveable.Animations.Add(Animation("Idle", frameRate: 1, state: 0, keyFrames: 3, boneCount: 2, nextAnimation: 0, nextFrame: 0));

        return moveable;
    }

    /// <summary>A moveable with one bone, vertex colors and no animation.</summary>
    public static WadMoveable BareMoveable(uint id, WadTexture texture)
    {
        var moveable = new WadMoveable(new WadMoveableId(id));
        AddBone(moveable, "Only", WadLinkOpcode.NotUseStack, Vector3.Zero, Mesh("M" + id + "_Only", 5, texture, 7, WadMeshLightingType.VertexColors));
        moveable.LuaProperties.SetValue("Note", "bare");
        return moveable;
    }

    /// <summary>A static with a mesh, two lights, boxes, flags and shatter data.</summary>
    public static WadStatic Static(uint id, WadTexture texture, WadMeshLightingType lighting)
    {
        var mesh = Mesh("S" + id, 6, texture, 10 + (int)id, lighting);

        var @static = new WadStatic(new WadStaticId(id))
        {
            Mesh = mesh,
            Flags = 3,
            VisibilityBox = new BoundingBox(new Vector3(-512, -1024, -512), new Vector3(512, 0, 512)),
            CollisionBox = new BoundingBox(new Vector3(-256, -768, -256), new Vector3(256, 0, 256)),
            AmbientLight = 100,
            Shatter = true,
            ShatterSoundID = 7
        };

        @static.Lights.Add(new WadLight(new Vector3(0, -512, 0), 3.0f, 0.75f));
        @static.Lights.Add(new WadLight(new Vector3(128, -256, 64), 1.5f, 0.25f));
        @static.LuaProperties.SetValue("Solid", "true");

        return @static;
    }

    /// <summary>A mesh of <paramref name="vertexCount"/> vertices (at least 4) with one quad, one triangle and one blended quad.</summary>
    public static WadMesh Mesh(string name, int vertexCount, WadTexture texture, int seed, WadMeshLightingType lighting, bool skinned = false)
    {
        var mesh = new WadMesh { Name = name, LightingType = lighting, Hidden = seed % 5 == 0 };

        for (int i = 0; i < vertexCount; i++)
        {
            mesh.VertexPositions.Add(new Vector3(i * 32 + seed, (i % 3) * 64 - 64, seed * 16 - i * 24));
            mesh.VertexNormals.Add(Vector3.Normalize(new Vector3(1 + i, 2, 3 + seed)));
            mesh.VertexColors.Add(new Vector3(((i * 13 + seed) % 100) / 100.0f, ((i * 7) % 100) / 100.0f, 0.5f));

            if (skinned)
            {
                var weight = new VertexWeight();
                weight.Index[0] = i % 3;
                weight.Weight[0] = 0.75f;
                weight.Index[1] = (i + 1) % 3;
                weight.Weight[1] = 0.25f;
                mesh.VertexWeights.Add(weight);
                mesh.VertexAttributes.Add(new VertexAttributes { Glow = i * 3, Move = 20 - i });
            }
        }

        var min = mesh.VertexPositions[0];
        var max = mesh.VertexPositions[0];

        foreach (var position in mesh.VertexPositions)
        {
            min = Vector3.Min(min, position);
            max = Vector3.Max(max, position);
        }

        mesh.BoundingBox = new BoundingBox(min, max);
        mesh.BoundingSphere = new BoundingSphere((min + max) / 2.0f, Vector3.Distance(min, max) / 2.0f);

        int width = texture.Image.Width;
        int height = texture.Image.Height;

        mesh.Polys.Add(new WadPolygon
        {
            Shape = WadPolygonShape.Quad,
            Index0 = 0,
            Index1 = 1,
            Index2 = 2,
            Index3 = 3,
            ShineStrength = 0,
            Texture = Area(texture, 0, 0, width / 2, height / 2, quad: true)
        });

        mesh.Polys.Add(new WadPolygon
        {
            Shape = WadPolygonShape.Triangle,
            Index0 = 1,
            Index1 = 2,
            Index2 = 3,
            ShineStrength = 5,
            Texture = Area(texture, width / 2, 0, width, height / 2, quad: false)
        });

        var blended = Area(texture, 0, height / 2, width / 2, height, quad: true);
        blended.BlendMode = BlendMode.Additive;
        blended.DoubleSided = true;
        blended.SetParentArea(256);

        mesh.Polys.Add(new WadPolygon
        {
            Shape = WadPolygonShape.Quad,
            Index0 = 3,
            Index1 = 2,
            Index2 = 1,
            Index3 = 0,
            ShineStrength = 9,
            Texture = blended
        });

        return mesh;
    }

    /// <summary>Creates an animation with <paramref name="keyFrames"/> key frames of <paramref name="boneCount"/> angles each.</summary>
    public static WadAnimation Animation(string name, byte frameRate, ushort state, int keyFrames, int boneCount, ushort nextAnimation, ushort nextFrame)
    {
        var animation = new WadAnimation
        {
            Name = name,
            FrameRate = frameRate,
            StateId = state,
            EndFrame = (ushort)(frameRate * (keyFrames - 1)),
            NextAnimation = nextAnimation,
            NextFrame = nextFrame
        };

        for (int f = 0; f < keyFrames; f++)
        {
            var frame = new WadKeyFrame
            {
                Offset = new Vector3(f * 8, -f * 4, f * 2),
                BoundingBox = new BoundingBox(new Vector3(-100 - f, -200, -100), new Vector3(100 + f, 0, 100))
            };

            for (int b = 0; b < boneCount; b++)
            {
                frame.Angles.Add(new WadKeyFrameRotation
                {
                    Rotations = new Vector3(f * 15 + b * 7, 90 - f * 10 + b, 30 + f * 5 - b * 3)
                });
            }

            animation.KeyFrames.Add(frame);
        }

        return animation;
    }

    public static WadSprite Sprite(int width, int height, int seed)
    {
        var sprite = new WadSprite { Texture = GradientTexture(width, height, seed) };
        sprite.RecalculateAlignment();
        return sprite;
    }

    public static WadTexture GradientTexture(int width, int height, int seed = 0)
    {
        var image = ImageC.CreateNew(width, height);

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                image.SetPixel(x, y, (byte)((x * 255 / width + seed * 40) % 256), (byte)(y * 255 / height), (byte)(40 + seed * 10), 255);
            }
        }

        return new WadTexture(image);
    }

    public static WadTexture CheckerTexture(int width, int height)
    {
        var image = ImageC.CreateNew(width, height);

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                bool light = ((x / 4) + (y / 4)) % 2 == 0;
                image.SetPixel(x, y, light ? (byte)220 : (byte)30, light ? (byte)200 : (byte)60, light ? (byte)40 : (byte)150, 255);
            }
        }

        return new WadTexture(image);
    }

    public static WadTexture StripeTexture(int width, int height)
    {
        var image = ImageC.CreateNew(width, height);

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                image.SetPixel(x, y, (byte)(x % 16 < 8 ? 10 : 240), (byte)((y * 8) % 256), (byte)((x + y) % 200), 255);
            }
        }

        return new WadTexture(image);
    }

    private static TextureArea Area(WadTexture texture, int x0, int y0, int x1, int y1, bool quad)
    {
        var area = new TextureArea
        {
            Texture = texture,
            TexCoord0 = new Vector2(x0, y0),
            TexCoord1 = new Vector2(x1, y0),
            TexCoord2 = new Vector2(x1, y1),
            TexCoord3 = quad ? new Vector2(x0, y1) : new Vector2(x1, y1)
        };

        return area;
    }

    private static void AddBone(WadMoveable moveable, string name, WadLinkOpcode opcode, Vector3 translation, WadMesh mesh)
        => moveable.Bones.Add(new WadBone { Name = name, OpCode = opcode, Translation = translation, Mesh = mesh });
}
