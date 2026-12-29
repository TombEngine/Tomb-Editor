using System.Numerics;
using TestSupport;
using TombLib;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;

namespace LevelTimes.Generated;

/// <summary>Writes the wads of a generated level: moveables of eight bones with animations, and statics, all of them round bodies with two pictures of their own for each mesh.</summary>
internal static class GeneratedWads
{
    private const int BoneCount = 8;

    // The first slot after the ones of Lara and her weapons.
    private const uint FirstSlot = 30;

    /// <summary>Gets the slot of a moveable. The first moveable is Lara.</summary>
    /// <param name="index">The number of the moveable, from zero.</param>
    public static WadMoveableId Moveable(int index) => index == 0 ? WadMoveableId.Lara : new WadMoveableId(FirstSlot + (uint)index);

    /// <summary>Writes the wads and adds them to the level.</summary>
    public static void Add(LevelSettings settings, string folder, LevelSize size)
    {
        var random = new Random(17);
        string wads = Path.Combine(folder, "Wads");
        Directory.CreateDirectory(wads);

        for (int i = 0; i < size.Wads; i++)
        {
            var wad = new Wad2 { GameVersion = settings.GameVersion };

            for (int index = i; index < size.Moveables; index += size.Wads)
                wad.Moveables.Add(Moveable(index), CreateMoveable(Moveable(index), random));

            for (int index = i; index < size.Statics; index += size.Wads)
            {
                var id = new WadStaticId((uint)index);
                WadMesh mesh = Body($"Static {index}", rings: 10, segments: 12, radius: 300.0f, random);

                wad.Statics.Add(id, new WadStatic(id) { Mesh = mesh, CollisionBox = mesh.BoundingBox, VisibilityBox = mesh.BoundingBox });
            }

            if (i == 0)
            {
                var sprites = new WadSpriteSequence(new WadSpriteSequenceId(WadFixture.SpriteSequenceId));
                sprites.Sprites.AddRange(Enumerable.Range(0, 16).Select(sprite => WadFixture.Sprite(64, 64, sprite)));
                wad.SpriteSequences.Add(sprites.Id, sprites);
            }

            string path = Path.Combine(wads, $"objects{i}.wad2");
            Wad2Writer.SaveToFile(wad, path);
            settings.LoadWad(path, VariableType.LevelDirectory);
        }
    }

    private static WadMoveable CreateMoveable(WadMoveableId id, Random random)
    {
        var moveable = new WadMoveable(id);

        for (int bone = 0; bone < BoneCount; bone++)
        {
            moveable.Bones.Add(new WadBone
            {
                Name = $"Bone {bone}",
                OpCode = WadLinkOpcode.NotUseStack,
                Translation = new Vector3(0.0f, -96.0f * bone, 0.0f),
                Mesh = Body($"Moveable {id.TypeId} {bone}", rings: 7, segments: 8, radius: 100.0f, random)
            });
        }

        // Lara has many more animations than any other object.
        int animations = id == WadMoveableId.Lara ? 200 : 8;

        for (ushort i = 0; i < animations; i++)
            moveable.Animations.Add(WadFixture.Animation($"Animation {i}", 1, i, keyFrames: 16, BoneCount, i, 0));

        return moveable;
    }

    // A round body with rings of four-sided faces and a cap of triangles at both ends.
    private static WadMesh Body(string name, int rings, int segments, float radius, Random random)
    {
        var mesh = new WadMesh { Name = name, LightingType = WadMeshLightingType.Normals };
        WadTexture[] pictures = [Picture(random), Picture(random)];

        for (int ring = 1; ring < rings; ring++)
        {
            for (int segment = 0; segment < segments; segment++)
            {
                (float sin, float cos) = MathF.SinCos(MathF.PI * ring / rings);
                (float across, float along) = MathF.SinCos(2.0f * MathF.PI * segment / segments);

                mesh.VertexPositions.Add(new Vector3(across * sin, cos, along * sin) * radius);
            }
        }

        mesh.VertexPositions.Add(new Vector3(0.0f, radius, 0.0f));
        mesh.VertexPositions.Add(new Vector3(0.0f, -radius, 0.0f));

        int top = mesh.VertexPositions.Count - 2;

        for (int segment = 0; segment < segments; segment++)
        {
            int next = (segment + 1) % segments;

            for (int ring = 0; ring < rings - 2; ring++)
            {
                int row = ring * segments;

                mesh.Polys.Add(new WadPolygon
                {
                    Shape = WadPolygonShape.Quad,
                    Index0 = row + segment,
                    Index1 = row + next,
                    Index2 = row + segments + next,
                    Index3 = row + segments + segment,
                    Texture = Part(pictures[random.Next(2)], random.Next(3), isTriangle: false)
                });
            }

            int last = (rings - 2) * segments;

            mesh.Polys.Add(new WadPolygon { Shape = WadPolygonShape.Triangle, Index0 = top, Index1 = next, Index2 = segment, Texture = Part(pictures[0], part: 0, isTriangle: true) });
            mesh.Polys.Add(new WadPolygon
            {
                Shape = WadPolygonShape.Triangle,
                Index0 = top + 1,
                Index1 = last + segment,
                Index2 = last + next,
                Texture = Part(pictures[1], part: 0, isTriangle: true)
            });
        }

        mesh.VertexNormals.AddRange(mesh.VertexPositions.Select(Vector3.Normalize));
        mesh.BoundingBox = mesh.CalculateBoundingBox();
        mesh.BoundingSphere = mesh.CalculateBoundingSphere();
        return mesh;
    }

    private static WadTexture Picture(Random random)
    {
        ImageC image = TexturePictures.ColoredTiles(16 * random.Next(1, 5), 16 * random.Next(1, 5), 16, seed: random.Next());

        return new WadTexture(image);
    }

    // The whole picture, or one of its upper quarters.
    private static TextureArea Part(WadTexture picture, int part, bool isTriangle)
    {
        var size = new Vector2(picture.Image.Width, picture.Image.Height);
        Vector2 start = Vector2.Zero;

        if (part > 0)
        {
            size /= 2.0f;
            start = size * new Vector2(part - 1, 0.0f);
        }

        return new TextureArea
        {
            Texture = picture,
            TexCoord0 = start,
            TexCoord1 = start + new Vector2(size.X, 0.0f),
            TexCoord2 = start + size,
            TexCoord3 = start + (isTriangle ? size : new Vector2(0.0f, size.Y))
        };
    }
}
