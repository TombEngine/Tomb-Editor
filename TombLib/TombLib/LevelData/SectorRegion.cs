#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace TombLib.LevelData;

/// <summary>
/// A set of sectors of one room, in the coordinates of the room: a rectangle, which is the common case and costs nothing, or any shape (a mask over its bounds). The value is immutable and
/// compares by content.
/// </summary>
/// <remarks>
/// A region is always kept in one form: its <see cref="Bounds"/> are the tight box around its sectors, and a region that fills its bounds is stored as a plain rectangle. So two regions with the
/// same sectors are equal, and <see cref="IsWholeRectangle"/> is <see langword="true"/> exactly when the sectors form a rectangle. A rectangle converts to a region implicitly; there is no conversion
/// back, so code that needs a rectangle asks <see cref="TryGetRectangle"/> or reads <see cref="Bounds"/> on purpose. The <see langword="default"/> value is the single sector at (0, 0), not
/// <see cref="Empty"/>.
/// </remarks>
public readonly struct SectorRegion : IEquatable<SectorRegion>
{
    private const int BitsPerWord = 64;

    // Row-major over the bounds (z, then x), one bit per sector; null when every sector of the bounds is in the region.
    private readonly ulong[]? _bits;
    private readonly int _count;
    private readonly int _maskHash;

    /// <summary>The region without any sector.</summary>
    public static readonly SectorRegion Empty = new(new RectangleInt2(0, 0, -1, -1), [], 0, 0);

    /// <summary>
    /// Initializes a new instance of the <see cref="SectorRegion"/> struct with every sector of a rectangle.
    /// </summary>
    /// <param name="rectangle">The rectangle; both corners are inclusive. A rectangle whose highest corner lies below its lowest gives <see cref="Empty"/>.</param>
    public SectorRegion(RectangleInt2 rectangle)
    {
        if (IsEmptyRectangle(rectangle))
        {
            this = Empty;
            return;
        }

        Bounds = rectangle;
        _bits = null;
        _count = 0;
        _maskHash = 0;
    }

    private SectorRegion(RectangleInt2 bounds, ulong[] bits, int count, int maskHash)
    {
        Bounds = bounds;
        _bits = bits;
        _count = count;
        _maskHash = maskHash;
    }

    /// <summary>Gets the smallest rectangle that holds every sector of the region; both corners are inclusive. The bounds of <see cref="Empty"/> are an empty rectangle.</summary>
    public RectangleInt2 Bounds { get; }

    /// <summary>Gets whether the region is every sector of its <see cref="Bounds"/>.</summary>
    public bool IsWholeRectangle => _bits is null;

    /// <summary>Gets whether the region has no sector.</summary>
    public bool IsEmpty => Count == 0;

    /// <summary>Gets the number of sectors in the region.</summary>
    public int Count
    {
        get
        {
            if (_bits is not null)
                return _count;

            return (Bounds.X1 - Bounds.X0 + 1) * (Bounds.Y1 - Bounds.Y0 + 1);
        }
    }

    /// <summary>Gives the region of every sector of a rectangle.</summary>
    /// <param name="rectangle">The rectangle; both corners are inclusive.</param>
    public static implicit operator SectorRegion(RectangleInt2 rectangle)
        => new(rectangle);

    public static bool operator ==(SectorRegion first, SectorRegion second)
        => first.Equals(second);

    public static bool operator !=(SectorRegion first, SectorRegion second)
        => !first.Equals(second);

    /// <summary>
    /// Makes the region of the sectors that any of several rectangles holds.
    /// </summary>
    /// <param name="rectangles">The rectangles; they may overlap.</param>
    /// <returns>The region; <see cref="Empty"/> when there are no rectangles.</returns>
    public static SectorRegion FromRectangles(IEnumerable<RectangleInt2> rectangles)
    {
        List<RectangleInt2> filled = [.. rectangles.Where(static rectangle => !IsEmptyRectangle(rectangle))];

        if (filled.Count == 0)
            return Empty;

        RectangleInt2 bounds = filled[0];

        foreach (RectangleInt2 rectangle in filled)
            bounds = bounds.Union(rectangle);

        // One pass over the bounds: mark the sectors of every rectangle, then keep the marked ones.
        int width = bounds.X1 - bounds.X0 + 1;
        bool[] marked = new bool[width * (bounds.Y1 - bounds.Y0 + 1)];

        foreach (RectangleInt2 rectangle in filled)
        {
            for (int z = rectangle.Y0; z <= rectangle.Y1; z++)
            {
                for (int x = rectangle.X0; x <= rectangle.X1; x++)
                    marked[IndexOf(bounds, x, z)] = true;
            }
        }

        return Build(bounds, (x, z) => marked[IndexOf(bounds, x, z)]);
    }

    /// <summary>Gets whether a sector is in the region.</summary>
    /// <param name="x">The X of the sector in the room.</param>
    /// <param name="z">The Z of the sector in the room.</param>
    /// <returns><see langword="true"/> when the sector is in the region.</returns>
    public bool Contains(int x, int z)
    {
        if (x < Bounds.X0 || x > Bounds.X1 || z < Bounds.Y0 || z > Bounds.Y1)
            return false;

        return _bits is null || GetBit(_bits, IndexOf(Bounds, x, z));
    }

    /// <summary>Gets whether a sector is in the region.</summary>
    /// <param name="position">The X and the Z of the sector in the room.</param>
    /// <returns><see langword="true"/> when the sector is in the region.</returns>
    public bool Contains(VectorInt2 position)
        => Contains(position.X, position.Y);

    /// <summary>
    /// Gives the region as a rectangle when it is every sector of its bounds.
    /// </summary>
    /// <param name="rectangle">The rectangle, or the <see cref="Bounds"/> when the region is not a whole rectangle.</param>
    /// <returns><see langword="true"/> when the region is a whole rectangle.</returns>
    public bool TryGetRectangle(out RectangleInt2 rectangle)
    {
        rectangle = Bounds;
        return IsWholeRectangle;
    }

    /// <summary>
    /// Lists the sectors of the region, row by row: for each Z from the lowest, each X from the lowest. A sector is listed whole.
    /// </summary>
    /// <returns>The positions of the sectors.</returns>
    public IEnumerable<VectorInt2> SectorsWidened()
    {
        RectangleInt2 bounds = Bounds;
        ulong[]? bits = _bits;

        for (int z = bounds.Y0; z <= bounds.Y1; z++)
        {
            for (int x = bounds.X0; x <= bounds.X1; x++)
            {
                if (bits is null || GetBit(bits, IndexOf(bounds, x, z)))
                    yield return new VectorInt2(x, z);
            }
        }
    }

    /// <summary>
    /// Splits the region into rectangles that do not overlap and together hold every sector of it. A whole rectangle gives itself; runs of a row that repeat on the rows below merge into one
    /// rectangle. The rectangles are ordered by their lowest Z, then by their lowest X.
    /// </summary>
    /// <returns>The rectangles; none for <see cref="Empty"/>.</returns>
    public IReadOnlyList<RectangleInt2> ToRectangles()
    {
        if (IsEmpty)
            return [];

        if (_bits is null)
            return [Bounds];

        var finished = new List<RectangleInt2>();
        var open = new List<RectangleInt2>();

        for (int z = Bounds.Y0; z <= Bounds.Y1; z++)
        {
            var next = new List<RectangleInt2>();

            foreach ((int start, int end) in RunsOfRow(z))
            {
                int match = open.FindIndex(rectangle => rectangle.X0 == start && rectangle.X1 == end);

                if (match >= 0)
                {
                    next.Add(new RectangleInt2(start, open[match].Y0, end, z));
                    open.RemoveAt(match);
                }
                else
                {
                    next.Add(new RectangleInt2(start, z, end, z));
                }
            }

            finished.AddRange(open);
            open = next;
        }

        finished.AddRange(open);
        finished.Sort(static (first, second) => first.Y0 != second.Y0 ? first.Y0.CompareTo(second.Y0) : first.X0.CompareTo(second.X0));

        return finished;
    }

    /// <summary>Gives the region with one more sector.</summary>
    /// <param name="position">The sector.</param>
    /// <returns>The new region.</returns>
    public SectorRegion With(VectorInt2 position)
        => Union(new RectangleInt2(position));

    /// <summary>Gives the region without one sector.</summary>
    /// <param name="position">The sector.</param>
    /// <returns>The new region.</returns>
    public SectorRegion Without(VectorInt2 position)
        => Except(new RectangleInt2(position));

    /// <summary>Gives the region with every sector of a rectangle added.</summary>
    /// <param name="rectangle">The rectangle; both corners are inclusive. An empty rectangle adds nothing.</param>
    /// <returns>The new region.</returns>
    public SectorRegion Union(RectangleInt2 rectangle)
    {
        if (IsEmptyRectangle(rectangle))
            return this;

        if (IsEmpty)
            return new SectorRegion(rectangle);

        SectorRegion source = this;
        return Build(Bounds.Union(rectangle), (x, z) => rectangle.Contains(new VectorInt2(x, z)) || source.Contains(x, z));
    }

    /// <summary>Gives the region without the sectors of a rectangle.</summary>
    /// <param name="rectangle">The rectangle; both corners are inclusive.</param>
    /// <returns>The new region.</returns>
    public SectorRegion Except(RectangleInt2 rectangle)
    {
        if (IsEmpty || IsEmptyRectangle(rectangle) || !Bounds.Intersects(rectangle))
            return this;

        SectorRegion source = this;
        return Build(Bounds, (x, z) => !rectangle.Contains(new VectorInt2(x, z)) && source.Contains(x, z));
    }

    /// <summary>Gives the sectors of the region that lie inside a rectangle.</summary>
    /// <param name="rectangle">The rectangle; both corners are inclusive.</param>
    /// <returns>The new region; <see cref="Empty"/> when nothing is inside.</returns>
    public SectorRegion Intersect(RectangleInt2 rectangle)
    {
        if (IsEmpty || IsEmptyRectangle(rectangle) || !Bounds.Intersects(rectangle))
            return Empty;

        RectangleInt2 overlap = Bounds.Intersect(rectangle);

        if (_bits is null)
            return new SectorRegion(overlap);

        SectorRegion source = this;
        return Build(overlap, source.Contains);
    }

    /// <summary>Gives the region moved by an offset, for example into the coordinates of another room.</summary>
    /// <param name="offset">The offset, in sectors.</param>
    /// <returns>The moved region.</returns>
    public SectorRegion Translate(VectorInt2 offset)
    {
        if (IsEmpty)
            return this;

        // The bits are relative to the bounds, so moving the bounds moves the whole region.
        return _bits is null ? new SectorRegion(Bounds + offset) : new SectorRegion(Bounds + offset, _bits, _count, Hash(Bounds + offset, _bits));
    }

    /// <inheritdoc />
    public bool Equals(SectorRegion other)
    {
        if (Bounds != other.Bounds || IsWholeRectangle != other.IsWholeRectangle)
            return false;

        if (_bits is null || other._bits is null)
            return true;

        return _maskHash == other._maskHash && _bits.AsSpan().SequenceEqual(other._bits);
    }

    /// <inheritdoc />
    public override bool Equals(object? obj)
        => obj is SectorRegion other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode()
        => _bits is null ? Bounds.GetHashCode() : _maskHash;

    /// <inheritdoc />
    public override string ToString()
        => IsWholeRectangle ? Bounds.ToString() : $"{Count} sectors in {Bounds}";

    private static bool IsEmptyRectangle(RectangleInt2 rectangle)
        => rectangle.X1 < rectangle.X0 || rectangle.Y1 < rectangle.Y0;

    private static int IndexOf(RectangleInt2 bounds, int x, int z)
        => (z - bounds.Y0) * (bounds.X1 - bounds.X0 + 1) + (x - bounds.X0);

    private static bool GetBit(ulong[] bits, int index)
        => (bits[index / BitsPerWord] & (1UL << (index % BitsPerWord))) != 0;

    private static int Hash(RectangleInt2 bounds, ulong[] bits)
    {
        var hash = new HashCode();
        hash.Add(bounds);

        foreach (ulong word in bits)
            hash.Add(word);

        return hash.ToHashCode();
    }

    // Makes the region of the sectors of an area that a test selects, in the one form that the type keeps: tight bounds, and a plain rectangle when it is full.
    private static SectorRegion Build(RectangleInt2 area, Func<int, int, bool> selected)
    {
        int minX = int.MaxValue, minZ = int.MaxValue, maxX = int.MinValue, maxZ = int.MinValue;
        int count = 0;

        for (int z = area.Y0; z <= area.Y1; z++)
        {
            for (int x = area.X0; x <= area.X1; x++)
            {
                if (!selected(x, z))
                    continue;

                count++;
                minX = Math.Min(minX, x);
                minZ = Math.Min(minZ, z);
                maxX = Math.Max(maxX, x);
                maxZ = Math.Max(maxZ, z);
            }
        }

        if (count == 0)
            return Empty;

        var bounds = new RectangleInt2(minX, minZ, maxX, maxZ);
        int width = maxX - minX + 1;
        int size = width * (maxZ - minZ + 1);

        if (count == size)
            return new SectorRegion(bounds);

        var bits = new ulong[(size + BitsPerWord - 1) / BitsPerWord];

        for (int z = minZ; z <= maxZ; z++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                if (!selected(x, z))
                    continue;

                int index = IndexOf(bounds, x, z);
                bits[index / BitsPerWord] |= 1UL << (index % BitsPerWord);
            }
        }

        return new SectorRegion(bounds, bits, count, Hash(bounds, bits));
    }

    // The runs of selected sectors of one row of the bounds, as the lowest and the highest X of each.
    private List<(int Start, int End)> RunsOfRow(int z)
    {
        var runs = new List<(int Start, int End)>();
        int? start = null;

        // A sentinel step past the bounds closes the last run. Coordinates can be negative, so the open run is not marked by a coordinate value.
        for (int x = Bounds.X0; x <= Bounds.X1 + 1; x++)
        {
            bool selected = x <= Bounds.X1 && Contains(x, z);

            if (selected && start is null)
            {
                start = x;
            }
            else if (!selected && start is int runStart)
            {
                runs.Add((runStart, x - 1));
                start = null;
            }
        }

        return runs;
    }
}
