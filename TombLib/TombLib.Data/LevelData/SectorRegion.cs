#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace TombLib.LevelData;

/// <summary>
/// A set of sectors of one room, in the coordinates of the room: a rectangle, which is the common case and costs nothing, or any shape (a mask over its bounds). A sector of the region is held
/// whole or as one diagonal half of its floor or ceiling (<see cref="SectorPart"/>). The value is immutable and compares by content.
/// </summary>
/// <remarks>
/// <para>
/// A region is always kept in one form: its <see cref="Bounds"/> are the tight box around its sectors, and a region that fills its bounds is stored as a plain rectangle. So two regions with the
/// same sectors are equal, and <see cref="IsWholeRectangle"/> is <see langword="true"/> exactly when the sectors form a rectangle. A rectangle converts to a region implicitly; there is no conversion
/// back, so code that needs a rectangle asks <see cref="TryGetRectangle"/> or reads <see cref="Bounds"/> on purpose. The <see langword="default"/> value is the single sector at (0, 0), not
/// <see cref="Empty"/>.
/// </para>
/// <para>
/// Halves widen by default: every member that speaks of sectors (<see cref="Contains(int, int)"/>, <see cref="Count"/>, <see cref="IsWholeRectangle"/>, <see cref="TryGetRectangle"/>,
/// <see cref="SectorsWidened"/>, <see cref="ToRectangles"/> and the rectangle operations) counts a half as its whole sector. Code that acts on a half alone reads <see cref="PartAt(int, int)"/>
/// or <see cref="Cells"/>. A half stays in the region when the split under it is removed later; it then reads as the whole sector at use (<see cref="Resolve"/>).
/// </para>
/// </remarks>
public readonly struct SectorRegion : IEquatable<SectorRegion>
{
    private const int BitsPerWord = 64;

    // Row-major over the bounds (z, then x), one bit per sector; null when every sector of the bounds is in the region.
    private readonly ulong[]? _bits;
    private readonly int _count;
    private readonly int _maskHash;

    // The sectors of the region that are held as one diagonal half, never empty; null when every sector is whole.
    private readonly Dictionary<VectorInt2, SectorPart>? _halves;
    private readonly int _halvesHash;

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

    // The sectors of another region with other halves; the halves must lie on sectors of the region.
    private SectorRegion(SectorRegion sectors, Dictionary<VectorInt2, SectorPart>? halves)
    {
        this = sectors;

        if (halves is null || halves.Count == 0)
        {
            _halves = null;
            _halvesHash = 0;
            return;
        }

        int hash = 0;

        // The order of a dictionary is not part of its content, so the hash adds the entries.
        foreach ((VectorInt2 position, SectorPart part) in halves)
            hash = unchecked(hash + HashCode.Combine(position, part));

        _halves = halves;
        _halvesHash = hash;
    }

    /// <summary>Gets the smallest rectangle that holds every sector of the region; both corners are inclusive. The bounds of <see cref="Empty"/> are an empty rectangle.</summary>
    public RectangleInt2 Bounds { get; }

    /// <summary>Gets whether the region is every sector of its <see cref="Bounds"/>. A sector held as a half counts as the whole sector.</summary>
    public bool IsWholeRectangle => _bits is null;

    /// <summary>Gets whether some sector of the region is held as one diagonal half.</summary>
    public bool HasHalves => _halves is not null;

    /// <summary>Gets whether the region has no sector.</summary>
    public bool IsEmpty => Count == 0;

    /// <summary>Gets the number of sectors in the region; a sector held as a half counts once.</summary>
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

    /// <summary>
    /// Lists the sectors of the region with their parts, in the order of <see cref="SectorsWidened"/>. Tools that act on a half alone read this; a half whose surface has no diagonal split any
    /// more is listed as it was stored, so read it through <see cref="Resolve"/> first.
    /// </summary>
    public IEnumerable<SectorCell> Cells
    {
        get
        {
            foreach (VectorInt2 position in SectorsWidened())
                yield return new SectorCell(position, PartAt(position));
        }
    }

    /// <summary>Gets whether any part of a sector is in the region.</summary>
    /// <param name="x">The X of the sector in the room.</param>
    /// <param name="z">The Z of the sector in the room.</param>
    /// <returns><see langword="true"/> when the sector is in the region, whole or as a half.</returns>
    public bool Contains(int x, int z)
    {
        if (x < Bounds.X0 || x > Bounds.X1 || z < Bounds.Y0 || z > Bounds.Y1)
            return false;

        return _bits is null || GetBit(_bits, IndexOf(Bounds, x, z));
    }

    /// <summary>Gets whether any part of a sector is in the region.</summary>
    /// <param name="position">The X and the Z of the sector in the room.</param>
    /// <returns><see langword="true"/> when the sector is in the region, whole or as a half.</returns>
    public bool Contains(VectorInt2 position)
        => Contains(position.X, position.Y);

    /// <summary>Gets the part of a sector that the region holds.</summary>
    /// <param name="x">The X of the sector in the room.</param>
    /// <param name="z">The Z of the sector in the room.</param>
    /// <returns><see cref="SectorPart.None"/>, <see cref="SectorPart.Whole"/> or a half, as it was stored (see <see cref="Resolve"/>).</returns>
    public SectorPart PartAt(int x, int z)
    {
        if (!Contains(x, z))
            return SectorPart.None;

        return _halves is not null && _halves.TryGetValue(new VectorInt2(x, z), out SectorPart half) ? half : SectorPart.Whole;
    }

    /// <summary>Gets the part of a sector that the region holds.</summary>
    /// <param name="position">The X and the Z of the sector in the room.</param>
    /// <returns><see cref="SectorPart.None"/>, <see cref="SectorPart.Whole"/> or a half, as it was stored (see <see cref="Resolve"/>).</returns>
    public SectorPart PartAt(VectorInt2 position)
        => PartAt(position.X, position.Y);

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
    /// Lists the sectors of the region, row by row: for each Z from the lowest, each X from the lowest. A sector is listed whole, also when the region holds one half of it.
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

    /// <summary>Gives the region with one more whole sector; a half of it that the region held becomes the whole sector.</summary>
    /// <param name="position">The sector.</param>
    /// <returns>The new region.</returns>
    public SectorRegion With(VectorInt2 position)
        => Union(new RectangleInt2(position));

    /// <summary>Gives the region without one sector, whole or half.</summary>
    /// <param name="position">The sector.</param>
    /// <returns>The new region.</returns>
    public SectorRegion Without(VectorInt2 position)
        => Except(new RectangleInt2(position));

    /// <summary>
    /// Gives the region with a part of a sector added. The parts join: both halves of one surface make the whole sector, and a half adds nothing to a sector that the region holds whole. A
    /// sector holds one part, so a half of the other surface replaces the half it had.
    /// </summary>
    /// <param name="position">The sector.</param>
    /// <param name="part">The part; <see cref="SectorPart.None"/> adds nothing.</param>
    /// <returns>The new region.</returns>
    public SectorRegion With(VectorInt2 position, SectorPart part)
    {
        if (!part.IsHalf)
            return part.IsWhole ? With(position) : this;

        SectorPart current = PartAt(position);

        if (current.IsWhole || current == part)
            return this;

        return WithPart(position, current == part.OtherHalf ? SectorPart.Whole : part);
    }

    /// <summary>
    /// Gives the region with a part of a sector taken out. Taking one half out of a whole sector leaves the other half of that surface; taking out a part that the region does not hold
    /// changes nothing.
    /// </summary>
    /// <param name="position">The sector.</param>
    /// <param name="part">The part; <see cref="SectorPart.Whole"/> takes the sector out, whatever part the region holds.</param>
    /// <returns>The new region.</returns>
    public SectorRegion Without(VectorInt2 position, SectorPart part)
    {
        if (!part.IsHalf)
            return part.IsWhole ? Without(position) : this;

        SectorPart current = PartAt(position);

        if (current.IsWhole)
            return WithPart(position, part.OtherHalf);

        return current == part ? Without(position) : this;
    }

    /// <summary>Gives the region with a sector set to exactly one part, whatever part it held before.</summary>
    /// <param name="position">The sector.</param>
    /// <param name="part">The part; <see cref="SectorPart.None"/> takes the sector out.</param>
    /// <returns>The new region.</returns>
    public SectorRegion WithPart(VectorInt2 position, SectorPart part)
    {
        if (part.IsNone)
            return Without(position);

        SectorRegion whole = With(position);

        if (part.IsWhole)
            return whole;

        Dictionary<VectorInt2, SectorPart> halves = whole._halves is null ? [] : new(whole._halves);
        halves[position] = part;
        return new SectorRegion(whole, halves);
    }

    /// <summary>Gives the same sectors, each one whole.</summary>
    /// <returns>The region without halves.</returns>
    public SectorRegion Widened()
        => HasHalves ? new SectorRegion(this, null) : this;

    /// <summary>
    /// Gives the region as it applies to a room: a half whose surface has no diagonal split (any more) reads as the whole sector.
    /// </summary>
    /// <param name="room">The room of the region.</param>
    /// <returns>The region with only the halves that the room can show.</returns>
    public SectorRegion Resolve(Room room)
    {
        if (_halves is null)
            return this;

        Dictionary<VectorInt2, SectorPart> valid = [];

        foreach ((VectorInt2 position, SectorPart part) in _halves)
        {
            bool inRoom = position.X >= 0 && position.Y >= 0 && position.X < room.NumXSectors && position.Y < room.NumZSectors;

            if (inRoom && part.IsValidOn(room.Sectors[position.X, position.Y]))
                valid.Add(position, part);
        }

        return valid.Count == _halves.Count ? this : new SectorRegion(this, valid);
    }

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
        SectorRegion union = Build(Bounds.Union(rectangle), (x, z) => rectangle.Contains(new VectorInt2(x, z)) || source.Contains(x, z));
        return union.KeepHalves(_halves, position => !rectangle.Contains(position));
    }

    /// <summary>Gives the region without the sectors of a rectangle.</summary>
    /// <param name="rectangle">The rectangle; both corners are inclusive.</param>
    /// <returns>The new region.</returns>
    public SectorRegion Except(RectangleInt2 rectangle)
    {
        if (IsEmpty || IsEmptyRectangle(rectangle) || !Bounds.Intersects(rectangle))
            return this;

        SectorRegion source = this;
        return Build(Bounds, (x, z) => !rectangle.Contains(new VectorInt2(x, z)) && source.Contains(x, z)).KeepHalves(_halves);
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
            return new SectorRegion(overlap).KeepHalves(_halves);

        SectorRegion source = this;
        return Build(overlap, source.Contains).KeepHalves(_halves);
    }

    /// <summary>Gives the region moved by an offset, for example into the coordinates of another room.</summary>
    /// <param name="offset">The offset, in sectors.</param>
    /// <returns>The moved region.</returns>
    public SectorRegion Translate(VectorInt2 offset)
    {
        if (IsEmpty)
            return this;

        // The bits are relative to the bounds, so moving the bounds moves the whole region.
        SectorRegion moved = _bits is null ? new SectorRegion(Bounds + offset) : new SectorRegion(Bounds + offset, _bits, _count, Hash(Bounds + offset, _bits));

        if (_halves is null)
            return moved;

        Dictionary<VectorInt2, SectorPart> halves = [];

        foreach ((VectorInt2 position, SectorPart part) in _halves)
            halves.Add(position + offset, part);

        return new SectorRegion(moved, halves);
    }

    /// <inheritdoc />
    public bool Equals(SectorRegion other)
    {
        if (Bounds != other.Bounds || IsWholeRectangle != other.IsWholeRectangle || !HalvesEqual(_halves, _halvesHash, other._halves, other._halvesHash))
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
    {
        int sectors = _bits is null ? Bounds.GetHashCode() : _maskHash;
        return _halves is null ? sectors : HashCode.Combine(sectors, _halvesHash);
    }

    /// <inheritdoc />
    public override string ToString()
    {
        string sectors = IsWholeRectangle ? Bounds.ToString() : $"{Count} sectors in {Bounds}";
        return _halves is null ? sectors : $"{sectors}, {_halves.Count} of them as a half";
    }

    private static bool HalvesEqual(Dictionary<VectorInt2, SectorPart>? first, int firstHash, Dictionary<VectorInt2, SectorPart>? second, int secondHash)
    {
        if (first is null || second is null)
            return first is null && second is null;

        if (firstHash != secondHash || first.Count != second.Count)
            return false;

        foreach ((VectorInt2 position, SectorPart part) in first)
        {
            if (!second.TryGetValue(position, out SectorPart other) || other != part)
                return false;
        }

        return true;
    }

    // The same sectors with the halves of another region that lie on them and pass a test; this region itself holds no halves.
    private SectorRegion KeepHalves(Dictionary<VectorInt2, SectorPart>? halves, Func<VectorInt2, bool>? keep = null)
    {
        if (halves is null)
            return this;

        Dictionary<VectorInt2, SectorPart> kept = [];

        foreach ((VectorInt2 position, SectorPart part) in halves)
        {
            if (Contains(position) && (keep is null || keep(position)))
                kept.Add(position, part);
        }

        return new SectorRegion(this, kept);
    }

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
