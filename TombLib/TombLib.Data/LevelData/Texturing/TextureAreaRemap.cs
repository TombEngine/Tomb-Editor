#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.LevelData.AddedFaces;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;

namespace TombLib.LevelData.Texturing;

/// <summary>
/// Moves the texturing that uses one area of a texture to another area, as the Remap texture window of the editor does: every face, every added face and every frame of an animated texture set whose four
/// corners lie inside the source area gets the destination texture, with its corners moved to the destination and scaled.
/// </summary>
/// <remarks>
/// The source area includes its borders. A face that uses the whole source area as its parent area (the area that the texture panel selected) gets the destination area as its parent area,
/// and any other face loses its parent area. Without a destination texture the faces keep their moved corners but lose their texture, and the frames are removed from their sets.
/// </remarks>
/// <param name="source">The texture whose area is moved.</param>
/// <param name="sourceArea">The area of the source texture, in pixels, borders included.</param>
/// <param name="destination">The texture that the faces get, or <see langword="null"/> to take their texture away.</param>
/// <param name="destinationStart">The top left corner of the destination area, in pixels of the destination texture.</param>
/// <param name="scale">How much larger the destination area is than the source area; 1 keeps the size.</param>
public sealed class TextureAreaRemap(Texture source, Rectangle2 sourceArea, Texture? destination, Vector2 destinationStart, float scale)
{
    /// <summary>Gets the destination area, in pixels of the destination texture.</summary>
    public Rectangle2 DestinationArea
        => new(destinationStart, destinationStart + (sourceArea.End - sourceArea.Start) * scale);

    /// <summary>Tells whether a texture area uses the source area: it has the source texture and all four corners inside the source area.</summary>
    /// <param name="area">The texture area of a face.</param>
    /// <returns><see langword="true"/> when the remap moves it.</returns>
    public bool Matches(TextureArea area)
        => area.Texture == source && Contains(area.TexCoord0) && Contains(area.TexCoord1) && Contains(area.TexCoord2) && Contains(area.TexCoord3);

    /// <summary>Tells whether a frame of an animated texture set uses the source area.</summary>
    /// <param name="frame">The frame.</param>
    /// <returns><see langword="true"/> when the remap moves it.</returns>
    public bool Matches(AnimatedTextureFrame frame)
        => frame.Texture == source && Contains(frame.TexCoord0) && Contains(frame.TexCoord1) && Contains(frame.TexCoord2) && Contains(frame.TexCoord3);

    /// <summary>Moves a texture area that uses the source area to the destination.</summary>
    /// <param name="area">The texture area; see <see cref="Matches(TextureArea)"/>.</param>
    /// <returns>The moved texture area.</returns>
    public TextureArea Apply(TextureArea area)
    {
        TextureArea moved = Move(area);

        moved.Texture = destination;
        moved.ParentArea = moved.ParentArea.Start == sourceArea.Start && moved.ParentArea.End == sourceArea.End ? DestinationArea : Rectangle2.Zero;

        return moved;
    }

    /// <summary>Moves a frame of an animated texture set that uses the source area to the destination.</summary>
    /// <param name="frame">The frame, which changes; see <see cref="Matches(AnimatedTextureFrame)"/>.</param>
    public void Apply(AnimatedTextureFrame frame)
    {
        TextureArea moved = Move(new TextureArea { TexCoord0 = frame.TexCoord0, TexCoord1 = frame.TexCoord1, TexCoord2 = frame.TexCoord2, TexCoord3 = frame.TexCoord3 });

        frame.TexCoord0 = moved.TexCoord0;
        frame.TexCoord1 = moved.TexCoord1;
        frame.TexCoord2 = moved.TexCoord2;
        frame.TexCoord3 = moved.TexCoord3;
        frame.Texture = destination;
    }

    /// <summary>Moves every face of a room that uses the source area.</summary>
    /// <param name="room">The room.</param>
    /// <returns>The number of faces that were moved.</returns>
    public int ApplyTo(Room room)
    {
        int count = 0;

        foreach (Sector sector in room.Sectors)
        {
            SectorFace[] faces = [.. sector.GetFaceTextures().Keys];

            foreach (SectorFace face in faces)
            {
                TextureArea current = sector.GetFaceTexture(face);

                if (!Matches(current))
                    continue;

                sector.SetFaceTexture(face, Apply(current));
                count++;
            }

            count += sector.Looks.ChangeAddedTextures(ApplyToAddedFace);
        }

        return count;
    }

    // An added face without a texture of its own shows what the face of the sector shows.
    private TextureArea ApplyToAddedFace(TextureArea texture)
    {
        if (!Matches(texture))
            return texture;

        TextureArea moved = Apply(texture);

        return moved.Texture is LevelTexture ? moved : TextureArea.None;
    }

    /// <summary>Counts the faces of a room that use the source area, without changing them.</summary>
    /// <param name="room">The room.</param>
    /// <returns>The number of faces.</returns>
    public int CountIn(Room room)
    {
        int count = 0;

        foreach (Sector sector in room.Sectors)
        {
            foreach (TextureArea texture in sector.GetFaceTextures().Values)
            {
                if (Matches(texture))
                    count++;
            }

            foreach (AddedFaceGroup group in sector.Looks.AddedFaces)
                count += group.Textures.Count(Matches);
        }

        return count;
    }

    /// <summary>Moves the frames of animated texture sets that use the source area; without a destination texture they are removed from their sets.</summary>
    /// <param name="sets">The sets.</param>
    /// <returns>The number of frames that were moved or removed.</returns>
    public int ApplyTo(IEnumerable<AnimatedTextureSet> sets)
    {
        int count = 0;

        foreach (AnimatedTextureSet set in sets)
        {
            var moved = new List<AnimatedTextureFrame>();

            foreach (AnimatedTextureFrame frame in set.Frames)
            {
                if (!Matches(frame))
                    continue;

                Apply(frame);
                moved.Add(frame);
            }

            if (destination is null)
                set.Frames.RemoveAll(moved.Contains);

            count += moved.Count;
        }

        return count;
    }

    private bool Contains(Vector2 point)
        => sourceArea.Start.X <= point.X && sourceArea.Start.Y <= point.Y && sourceArea.End.X >= point.X && sourceArea.End.Y >= point.Y;

    // Scales the corners away from the corner of their own bounds, unless the scaled area would be smaller than a pixel, and moves them from the source area to the destination.
    private TextureArea Move(TextureArea area)
    {
        Rectangle2 bounds = area.GetRect();
        float factor = bounds.Width * scale < 1.0f || bounds.Height * scale < 1.0f ? 1.0f : scale;

        area.TexCoord0 = Scale(area.TexCoord0, bounds.Start, factor);
        area.TexCoord1 = Scale(area.TexCoord1, bounds.Start, factor);
        area.TexCoord2 = Scale(area.TexCoord2, bounds.Start, factor);
        area.TexCoord3 = Scale(area.TexCoord3, bounds.Start, factor);

        Vector2 offset = (bounds.Start - sourceArea.Start) * factor - (bounds.Start - sourceArea.Start) + (destinationStart - sourceArea.Start);

        area.TexCoord0 += offset;
        area.TexCoord1 += offset;
        area.TexCoord2 += offset;
        area.TexCoord3 += offset;

        return area;
    }

    private static Vector2 Scale(Vector2 corner, Vector2 origin, float factor)
    {
        if (corner.X != origin.X)
            corner.X = origin.X + (corner.X - origin.X) * factor;

        if (corner.Y != origin.Y)
            corner.Y = origin.Y + (corner.Y - origin.Y) * factor;

        return corner;
    }
}
