using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Reflection;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.AddedFaces;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TestSupport;

/// <summary>
/// Every field of a sector and of what it owns (its floor and ceiling, its extra splits, the textures of its faces and the faces added to them) as text, read by reflection, so that a
/// test of a copy, a file or an undo sees a new field without being told of it.
/// </summary>
public static class SectorFields
{
    private const int Click = Level.FullClickHeight;
    private const string TextureName = "_faceTextures";
    private const BindingFlags InstanceFields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    /// <summary>
    /// Makes a sector in which every field that is not a link to an object of the room has another value than in a new sector: a diagonal wall with a step half
    /// of its own height on the floor and on the ceiling, extra splits, four textures, set in no sorted order, and faces that are added to a wall and to the step half of the floor.
    /// </summary>
    /// <param name="texture">The texture of the faces.</param>
    /// <returns>The sector.</returns>
    public static Sector CreateFull(Texture texture)
    {
        var sector = new Sector(0, Room.DefaultHeight)
        {
            Type = SectorType.Wall,
            Flags = SectorFlags.Monkey | SectorFlags.DeathFire | SectorFlags.ClimbPositiveX | SectorFlags.ClimbNegativeZ,
            ForceFloorSolid = true,
            Floor = new SectorSurface { XnZp = 6 * Click, XpZp = 7 * Click, XpZn = 4 * Click, XnZn = 5 * Click, DiagonalSplit = DiagonalSplit.XnZp, SplitDirectionToggled = true },
            Ceiling = new SectorSurface { XnZp = 9 * Click, XpZp = 8 * Click, XpZn = 11 * Click, XnZn = 10 * Click, DiagonalSplit = DiagonalSplit.XnZp, SplitDirectionToggled = true }
        };

        sector.Floor.SetStepDiagonal(3 * Click, 2 * Click);
        sector.Ceiling.SetStepDiagonal(13 * Click, 14 * Click);

        sector.ExtraFloorSplits.Add(Split(3, 4, 2, 1));
        sector.ExtraFloorSplits.Add(Split(2, 1, 1, 1));
        sector.ExtraCeilingSplits.Add(Split(13, 11, 14, 15));

        SectorFace[] faces = [SectorFace.Wall_NegativeX_QA, SectorFace.Ceiling_Triangle2, SectorFace.Wall_Diagonal_Middle, SectorFace.Floor_Triangle2];

        for (int i = 0; i < faces.Length; i++)
        {
            var corner = new Vector2(16.0f * i, 64.0f);

            sector.SetFaceTexture(faces[i], new TextureArea
            {
                Texture = texture,
                TexCoord0 = corner + new Vector2(1.0f, 1.0f),
                TexCoord1 = corner + new Vector2(9.0f, 2.0f),
                TexCoord2 = corner + new Vector2(10.0f, 11.0f),
                TexCoord3 = corner + new Vector2(3.0f, 12.0f),
                ParentArea = new Rectangle2(corner, corner + new Vector2(16.0f, 16.0f)),
                BlendMode = i % 2 == 0 ? BlendMode.Additive : BlendMode.Subtract,
                DoubleSided = true
            });
        }

        AddedFaceCorner first = new(0, 256) { OffsetX = 10, OffsetY = 20, OffsetZ = 30, Color = new Vector3(0.5f, 0.25f, 1.5f) };

        sector.Looks.AddFaces(new AddedFaceGroup("test.wall", new AddedFaceTarget(SectorFace.Wall_NegativeX_QA), [first, new(0, 1024), new(1024, 1024), new(1024, 0)],
            [new(0, 1, 2, 3), new(0, 1, 2)], [sector.GetFaceTexture(SectorFace.Floor_Triangle2), TextureArea.None])
        {
            ExtensionName = "Test wall",
            CoversFace = true,
            IsLitByRoom = false,
            IsSmooth = false,
            Name = "Ledge",
            Data = new AddedFaceData(3, [1, 0, 255]),
            Turn = new RectTransformation { MirrorX = true, QuadrantRotation = 3 }
        });

        sector.Looks.AddFaces(new AddedFaceGroup("test.floor", new AddedFaceTarget(SectorFace.Floor, SurfaceHalf.Step), [new(1024, 0), new(1024, 512), new(512, 0)], [new(0, 1, 2)]));

        return sector;

        static SectorSplit Split(int xnZp, int xpZp, int xpZn, int xnZn)
            => new() { XnZp = xnZp * Click, XpZp = xpZp * Click, XpZn = xpZn * Click, XnZn = xnZn * Click };
    }

    /// <summary>Reads the fields of a sector.</summary>
    /// <param name="sector">The sector.</param>
    /// <param name="links">Whether to read the links to objects of the room too: the portals, the triggers and the ghost block.</param>
    /// <returns>A name and a value for each field; a field of the splits, of the textures or of the added faces has a value for each of them.</returns>
    public static IReadOnlyList<(string Name, string Value)> Read(Sector sector, bool links)
    {
        var values = new List<(string Name, string Value)>();

        // The fields of the looks stand among those of the sector, as if they were its own.
        IEnumerable<FieldInfo> fields = FieldsOf(typeof(Sector)).Where(static field => field.FieldType != typeof(SectorLooks)).Concat(FieldsOf(typeof(SectorLooks)));

        foreach (FieldInfo field in fields.OrderBy(NameOf, StringComparer.Ordinal))
        {
            string name = NameOf(field);
            object? value = field.GetValue(field.DeclaringType == typeof(SectorLooks) ? sector.Looks : sector);

            switch (value)
            {
                case SectorSurface surface:
                    values.AddRange(FieldsOf(typeof(SectorSurface)).Select(part => ($"{name}.{NameOf(part)}", Text(part.GetValue(surface)))));
                    break;

                case List<SectorSplit> splits:
                    values.Add((name, "count " + Text(splits.Count)));
                    values.AddRange(FieldsOf(typeof(SectorSplit)).Select(part => ($"{name}.{NameOf(part)}", string.Join(' ', splits.Select(split => Text(part.GetValue(split)))))));
                    break;

                case Dictionary<SectorFace, TextureArea> textures when name == TextureName:
                    values.Add((name, string.Join(' ', textures.Keys)));
                    values.AddRange(FieldsOf(typeof(TextureArea)).Select(part => ($"{name}.{NameOf(part)}",
                        string.Join(' ', textures.OrderBy(static entry => entry.Key).Select(entry => $"{entry.Key}={Text(part.GetValue(entry.Value))}")))));
                    break;

                case ImmutableArray<AddedFaceGroup> groups:
                    values.Add((name, "count " + Text(groups.Length)));
                    values.AddRange(FieldsOf(typeof(AddedFaceGroup)).Select(part => ($"{name}.{NameOf(part)}", string.Join(" | ", groups.Select(group => Text(part.GetValue(group)))))));
                    break;

                default:
                    if (links || !IsLink(field.FieldType))
                        values.Add((name, Text(value)));

                    break;
            }
        }

        return values;
    }

    private static bool IsLink(Type type)
        => typeof(ObjectInstance).IsAssignableFrom(type) || (type.IsGenericType && typeof(ObjectInstance).IsAssignableFrom(type.GetGenericArguments()[0]));

    private static IEnumerable<FieldInfo> FieldsOf(Type type)
        => type.GetFields(InstanceFields).OrderBy(NameOf, StringComparer.Ordinal);

    // The field behind a property has the name of the property between angle brackets.
    private static string NameOf(FieldInfo field)
        => field.Name.StartsWith('<') ? field.Name[1..field.Name.IndexOf('>')] : field.Name;

    private static string Text(object? value) => value switch
    {
        null => "none",
        LevelTexture texture => texture.Path,
        GhostBlockInstance ghostBlock => $"floor {Corners(ghostBlock.Floor)}, ceiling {Corners(ghostBlock.Ceiling)}",
        ObjectInstance => "set",
        Vector2 vector => $"{Text(vector.X)},{Text(vector.Y)}",
        Vector3 vector => $"{Text(vector.X)},{Text(vector.Y)},{Text(vector.Z)}",
        AddedFaceCorner corner => $"({Text(corner.Along)},{Text(corner.Up)} {Text(corner.Offset)} {Text(corner.Color)})",
        AddedFacePolygon face => string.Join('-', Enumerable.Range(0, face.CornerCount).Select(number => Text(face[number]))),
        TextureArea texture => texture.Texture is null ? "none" : $"{Text(texture.Texture)}[{string.Join(' ', FieldsOf(typeof(TextureArea)).Where(static part => part.Name != nameof(TextureArea.Texture)).Select(part => Text(part.GetValue(texture))))}]",
        ImmutableArray<AddedFaceCorner> corners => string.Join(' ', corners.Select(static corner => Text(corner))),
        ImmutableArray<AddedFacePolygon> faces => string.Join(' ', faces.Select(static face => Text(face))),
        ImmutableArray<TextureArea> textures => string.Join(' ', textures.Select(static texture => Text(texture))),
        AddedFaceTarget target => target.Face + (target.Half is { } half ? "." + half : string.Empty),
        AddedFaceData data => $"{Text(data.Version)}:{Convert.ToHexString(data.Content.AsSpan())}",
        RectTransformation turn => $"{(turn.MirrorX ? "mirrored, " : string.Empty)}{Text(turn.QuadrantRotation)} turns",
        Rectangle2 area => $"{Text(area.Start)}-{Text(area.End)}",
        IFormattable number => number.ToString(null, CultureInfo.InvariantCulture),
        ICollection list => "count " + Text(list.Count),
        _ => value.ToString() ?? string.Empty
    };

    private static string Corners(SectorSurface surface)
        => $"{Text(surface.XnZp)} {Text(surface.XpZp)} {Text(surface.XpZn)} {Text(surface.XnZn)}";
}
