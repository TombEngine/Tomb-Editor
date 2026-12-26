#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.Utils;

namespace TombLib.LevelData.Analysis.Texturing;

/// <summary>
/// Checks that the texturing of faces looks right: faces that squeeze their texture, faces that show it at another scale than the rest, and edges where a texture that should run on
/// (grass along a path, a trim around a corner) breaks because one face has it turned, mirrored or shifted. Seams can be part of the design, so the check only reports and suggests;
/// it changes nothing.
/// </summary>
/// <remarks>
/// <para>
/// Two faces are compared where they share an edge and the texture could run on: floors with floors, ceilings with ceilings, wall faces of one side side by side or one above the
/// other, and walls at a corner, within a room and across rooms. Along the edge both faces are read from the same points in space; the edge joins when the color jump across it is no
/// larger than the steps next to it (<see cref="EdgeJoin"/>).
/// </para>
/// <para>
/// An edge that breaks is a finding only when a change of one face makes it join and makes more edges of that face join than before, so a change that only moves a seam to
/// another edge of the face is not offered: turning or mirroring the texture of a face (a turn must also at least halve the jump), or, for faces with the same texture, showing the
/// texture where the neighbor's texture would run on: the neighbor's texture continued across the edge, wrapped into its tile, so a tile that repeats seamlessly lines up. Of the
/// changes of either face the one that joins the most edges wins. Two faces that show the same rectangle the same way are not offered a turn: their seam is the tile's own, and only
/// a tile that repeats seamlessly can hide it. The seam between two runs of faces that show a texture out of step is no finding either: only a change of a whole run fixes it.
/// </para>
/// </remarks>
public static class TextureConsistencyCheck
{
    // A turn must at least halve the jump across the edge to be offered.
    private const double ClearImprovement = 0.5;

    // Texture coordinates closer than this, in pixels, count as the same.
    private const float SameUvs = 0.75f;

    // A rectangle may reach this far past its tile, in pixels, and still count as inside it.
    private const float TileSlack = 0.5f;

    /// <summary>
    /// Checks faces.
    /// </summary>
    /// <param name="faces">The faces, for example <see cref="TexturedFaces.Of"/> of the rooms to check.</param>
    /// <param name="options">What to look for.</param>
    /// <param name="tileSizeOf">Gives the tile size of a texture, in pixels, which a shifted texture wraps in; for example from <see cref="TileAnalysisCache.EstimateTileSize"/>.</param>
    /// <returns>The report.</returns>
    public static TextureCheckReport Run(IReadOnlyList<TexturedFace> faces, TextureCheckOptions options, Func<Texture, int> tileSizeOf)
    {
        var findings = new List<(int Face, TextureFinding Finding)>();

        if (options.Stretched || options.Scale)
            findings.AddRange(CheckShapes(faces, options));

        // The edges are found and read only when a kind that compares them is asked for: that is most of the work.
        TextureEdgeCounts? counts = options.Turned || options.Misaligned ? CheckEdges(Context.Create(faces, tileSizeOf), options, findings) : null;

        return new TextureCheckReport(
            [.. findings.OrderBy(static entry => entry.Finding.IsBySlope).ThenBy(static entry => entry.Face).ThenBy(static entry => entry.Finding.Kind).Select(static entry => entry.Finding)],
            faces.Count,
            counts);
    }

    // Sorts the shared edges into seamless, uncompared and broken ones, and adds a finding for each broken edge that a change of one face fixes.
    private static TextureEdgeCounts CheckEdges(Context context, TextureCheckOptions options, List<(int Face, TextureFinding Finding)> findings)
    {
        var edgeFindings = new Dictionary<(TextureFindingKind Kind, int Face, string Uvs), EdgeFinding>();
        int seamless = 0;
        int uncompared = 0;
        int inherent = 0;
        int other = 0;

        for (int i = 0; i < context.Edges.Count; i++)
        {
            if (context.JoinOf(i) is not { } join)
            {
                uncompared++;
                continue;
            }

            if (join.Seamless)
            {
                seamless++;
                continue;
            }

            if (((options.Turned ? FindTurn(context, i, join) : null) ?? (options.Misaligned ? FindShift(context, i) : null)) is { } fix)
            {
                Record(edgeFindings, context.Faces, fix, join);
                continue;
            }

            if (context.IsPlainRepeat(context.Edges[i]))
                inherent++;
            else
                other++;
        }

        foreach (EdgeFinding found in edgeFindings.Values)
        {
            TexturedFace[] neighbors = [.. found.Neighbors.Select(neighbor => context.Faces[neighbor])];

            findings.Add((found.Face, new TextureFinding(found.Kind, context.Faces[found.Face], neighbors, found.Difference, found.Typical, found.DifferenceAfter, found.Fix)));
        }

        return new TextureEdgeCounts(context.Edges.Count, seamless, uncompared, inherent, other);
    }

    private static IEnumerable<(int Face, TextureFinding Finding)> CheckShapes(IReadOnlyList<TexturedFace> faces, TextureCheckOptions options)
    {
        var densities = new (double Larger, double Smaller, double Mean)?[faces.Count];

        for (int i = 0; i < faces.Count; i++)
            densities[i] = Density(faces[i]);

        Dictionary<Texture, double> typical = options.Scale ? TypicalDensities(faces, densities) : [];

        for (int i = 0; i < faces.Count; i++)
        {
            if (densities[i] is not { } density)
                continue;

            if (options.Stretched && density.Larger > options.StretchRatio * density.Smaller)
                yield return (i, new TextureFinding(TextureFindingKind.Stretched, faces[i], [], density.Larger * Level.SectorSizeUnit, density.Smaller * Level.SectorSizeUnit, null, null, IsBySlope(faces[i], options.StretchRatio)));

            if (options.Scale && typical.TryGetValue(faces[i].Texture, out double middle)
                && (density.Mean > options.ScaleRatio * middle || density.Mean * options.ScaleRatio < middle))
            {
                yield return (i, new TextureFinding(TextureFindingKind.Scale, faces[i], [], density.Mean * Level.SectorSizeUnit, middle * Level.SectorSizeUnit, null, null));
            }
        }
    }

    // A floor or a ceiling whose tile is even from above gets longer with its slope and nothing else; the tiles beside it stay in step only with the same tile.
    private static bool IsBySlope(TexturedFace face, double stretchRatio)
    {
        if (!face.Identity.Face.IsNonWall())
            return false;

        var flat = new TexturedFace(face.Room, face.Identity, face.Texture, [.. face.Corners.Select(static corner => corner with { Y = 0.0f })], face.Uvs);

        return Density(flat) is { } density && density.Larger <= stretchRatio * density.Smaller;
    }

    // The pixels per world unit of a face: the densest and the sparsest direction of its most stretched triangle, and the mean over its triangles.
    private static (double Larger, double Smaller, double Mean)? Density(TexturedFace face)
    {
        (double Larger, double Smaller)? worst = null;
        double mean = 0.0;
        int count = 0;

        foreach (int[] triangle in face.Triangles)
        {
            if (FaceMap.Create(face.Corners, face.Uvs, triangle) is not { } map)
                continue;

            (double larger, double smaller) = map.GetDensity();

            // A texture squeezed to a line counts as a thousand times stretched, so the ratio stays a number.
            smaller = Math.Max(smaller, larger / 1000.0);
            mean += Math.Sqrt(larger * smaller);
            count++;

            if (worst is not { } known || larger / smaller > known.Larger / known.Smaller)
                worst = (larger, smaller);
        }

        if (worst is not { } result || count == 0 || result.Larger <= 0.0)
            return null;

        return (result.Larger, result.Smaller, mean / count);
    }

    private static Dictionary<Texture, double> TypicalDensities(IReadOnlyList<TexturedFace> faces, (double Larger, double Smaller, double Mean)?[] densities)
    {
        var values = new Dictionary<Texture, List<double>>(ReferenceEqualityComparer.Instance);

        for (int i = 0; i < faces.Count; i++)
        {
            if (densities[i] is not { } density)
                continue;

            if (!values.TryGetValue(faces[i].Texture, out List<double>? list))
                values.Add(faces[i].Texture, list = []);

            list.Add(density.Mean);
        }

        var typical = new Dictionary<Texture, double>(ReferenceEqualityComparer.Instance);

        foreach ((Texture texture, List<double> list) in values)
        {
            if (list.Count < TextureCheckOptions.MinFacesForScale)
                continue;

            list.Sort();
            typical.Add(texture, list[list.Count / 2]);
        }

        return typical;
    }

    // Looks for a turn or a mirror of one of the two faces that makes the edge join, is clearly better, and makes more edges of that face join than before.
    private static FixCandidate? FindTurn(Context context, int edgeIndex, EdgeJoin current)
    {
        SharedEdge edge = context.Edges[edgeIndex];

        if (context.IsPlainRepeat(edge))
            return null;

        FixCandidate? best = null;

        foreach (int face in (int[])[edge.Second.Face, edge.First.Face])
        {
            int neighbor = face == edge.Second.Face ? edge.First.Face : edge.Second.Face;

            foreach (TileOrientation change in TileOrientation.All)
            {
                if (change.IsIdentity)
                    continue;

                Vector2[] uvs = FaceUvs.Change(context.Faces[face].Uvs, change);

                if (context.JoinWith(edgeIndex, face, uvs, ClearImprovement * current.Difference) is not { Seamless: true } join)
                    continue;

                int gain = context.SeamlessEdges(face, uvs) - context.SeamlessEdges(face, context.Faces[face].Uvs);

                if (gain <= 0)
                    continue;

                var candidate = new FixCandidate(TextureFindingKind.Turned, face, neighbor, uvs, change, join, gain);

                if (best is null || candidate.IsBetterThan(best))
                    best = candidate;
            }
        }

        return best;
    }

    // Looks for the shift that continues the texture of one face onto the other, for faces with the same texture, and that makes more edges of the shifted face join than before,
    // so a shift that only moves the seam to another edge of the face (between two runs of faces shown out of step) is not offered. Of the two directions the better one wins.
    private static FixCandidate? FindShift(Context context, int edgeIndex)
    {
        SharedEdge edge = context.Edges[edgeIndex];

        if (!ReferenceEquals(context.Faces[edge.First.Face].Texture, context.Faces[edge.Second.Face].Texture))
            return null;

        FixCandidate? best = null;

        foreach ((FaceEdge source, FaceEdge target) in ((FaceEdge, FaceEdge)[])[(edge.First, edge.Second), (edge.Second, edge.First)])
        {
            TexturedFace from = context.Faces[source.Face];
            TexturedFace onto = context.Faces[target.Face];

            if (Continue(context, edge, from, source, onto) is not { } uvs || FaceUvs.Same(uvs, onto.Uvs, SameUvs))
                continue;

            if (context.JoinWith(edgeIndex, target.Face, uvs) is not { Seamless: true } join)
                continue;

            int gain = context.SeamlessEdges(target.Face, uvs) - context.SeamlessEdges(target.Face, onto.Uvs);

            if (gain <= 0)
                continue;

            var candidate = new FixCandidate(TextureFindingKind.Misaligned, target.Face, source.Face, uvs, null, join, gain);

            if (best is null || candidate.IsBetterThan(best))
                best = candidate;
        }

        return best;
    }

    // The texture coordinates that a face would have if the texture of its neighbor ran on across the shared edge, unfolded onto the plane of the neighbor and wrapped into the tile
    // that the neighbor shows. Null when the neighbor shows more than one tile and the continuation leaves the texture, or the continuation does not fit in one tile.
    private static Vector2[]? Continue(Context context, SharedEdge edge, TexturedFace from, FaceEdge fromEdge, TexturedFace onto)
    {
        if (FaceMap.Create(from.Corners, from.Uvs, fromEdge.Triangle) is not { } map)
            return null;

        Vector3 along = edge.End - edge.Start;

        if (along.LengthSquared() == 0.0f)
            return null;

        along = Vector3.Normalize(along);
        Vector3 inward = SharedEdgeFinder.Inward(from, fromEdge);
        var uvs = new Vector2[onto.Corners.Count];

        for (int i = 0; i < uvs.Length; i++)
        {
            Vector3 offset = onto.Corners[i] - edge.Start;
            float distanceAlong = Vector3.Dot(offset, along);
            float distanceAway = (offset - distanceAlong * along).Length();

            uvs[i] = map.UvAt(edge.Start + distanceAlong * along - distanceAway * inward);
        }

        Rectangle2 source = from.GetTextureBounds();
        int tileSize = Math.Max(1, context.TileSizeOf(from.Texture));
        Vector2 cell = Floor((source.Start + source.End) * 0.5f / tileSize) * tileSize;
        Rectangle2 imageBounds = new(Vector2.Zero, new Vector2(from.Texture.Image.Width, from.Texture.Image.Height));

        if (!Inside(source, new Rectangle2(cell, cell + new Vector2(tileSize))))
            return Inside(Bounds(uvs), imageBounds) ? uvs : null;

        Vector2 centre = Vector2.Zero;

        foreach (Vector2 uv in uvs)
            centre += uv / uvs.Length;

        Vector2 shift = Floor((centre - cell) / tileSize) * tileSize;

        for (int i = 0; i < uvs.Length; i++)
            uvs[i] -= shift;

        return Inside(Bounds(uvs), new Rectangle2(cell, cell + new Vector2(tileSize))) ? uvs : null;
    }

    private static void Record(Dictionary<(TextureFindingKind Kind, int Face, string Uvs), EdgeFinding> findings, IReadOnlyList<TexturedFace> faces, FixCandidate fix, EdgeJoin before)
    {
        string key = string.Join(";", fix.Uvs.Select(static uv => $"{MathF.Round(uv.X, 1)},{MathF.Round(uv.Y, 1)}"));

        if (!findings.TryGetValue((fix.Kind, fix.Face, key), out EdgeFinding? finding))
        {
            finding = new EdgeFinding(fix.Kind, fix.Face, new TextureFaceFix(fix.Uvs, fix.Change, FaceUvs.Identify(fix.Uvs, faces[fix.Face].Texture)));
            findings.Add((fix.Kind, fix.Face, key), finding);
        }

        finding.Add(fix.Neighbor, before, fix.Join);
    }

    private static bool Inside(Rectangle2 inner, Rectangle2 outer)
    {
        return inner.Start.X >= outer.Start.X - TileSlack && inner.Start.Y >= outer.Start.Y - TileSlack
            && inner.End.X <= outer.End.X + TileSlack && inner.End.Y <= outer.End.Y + TileSlack;
    }

    private static Rectangle2 Bounds(Vector2[] uvs)
    {
        Vector2 min = uvs[0];
        Vector2 max = uvs[0];

        foreach (Vector2 uv in uvs)
        {
            min = Vector2.Min(min, uv);
            max = Vector2.Max(max, uv);
        }

        return new Rectangle2(min, max);
    }

    private static Vector2 Floor(Vector2 value)
        => new(MathF.Floor(value.X), MathF.Floor(value.Y));

    // The faces, their shared edges and how the edges join now, with the pixels read along each edge so a change of one face reads only that face again.
    private sealed class Context(IReadOnlyList<TexturedFace> faces, IReadOnlyList<SharedEdge> edges, FaceEdgeSampler.EdgeReading?[] readings, List<int>[] edgesOf, Func<Texture, int> tileSizeOf)
    {
        public IReadOnlyList<TexturedFace> Faces { get; } = faces;

        public IReadOnlyList<SharedEdge> Edges { get; } = edges;

        public Func<Texture, int> TileSizeOf { get; } = tileSizeOf;

        // Finds the shared edges of the faces and reads how each joins with the texturing the faces have.
        public static Context Create(IReadOnlyList<TexturedFace> faces, Func<Texture, int> tileSizeOf)
        {
            IReadOnlyList<SharedEdge> edges = SharedEdgeFinder.Find(faces);
            var readings = new FaceEdgeSampler.EdgeReading?[edges.Count];
            var edgesOf = new List<int>[faces.Count];

            for (int i = 0; i < faces.Count; i++)
                edgesOf[i] = [];

            for (int i = 0; i < edges.Count; i++)
            {
                SharedEdge edge = edges[i];
                TexturedFace first = faces[edge.First.Face];
                TexturedFace second = faces[edge.Second.Face];

                readings[i] = FaceEdgeSampler.Read(edge, first, first.Uvs, second, second.Uvs);
                edgesOf[edge.First.Face].Add(i);
                edgesOf[edge.Second.Face].Add(i);
            }

            return new Context(faces, edges, readings, edgesOf, tileSizeOf);
        }

        // How an edge joins with the texture coordinates the faces have.
        public EdgeJoin? JoinOf(int edgeIndex)
            => readings[edgeIndex]?.Join;

        // How an edge joins when one of its faces has other texture coordinates; null also when the jump would be above the given one.
        public EdgeJoin? JoinWith(int edgeIndex, int face, IReadOnlyList<Vector2> uvs, double giveUpAbove = double.PositiveInfinity)
            => readings[edgeIndex]?.JoinWith(Edges[edgeIndex].First.Face == face, uvs, giveUpAbove);

        // The edges of a face that join when it has the given texture coordinates.
        public int SeamlessEdges(int face, IReadOnlyList<Vector2> uvs)
        {
            bool current = ReferenceEquals(uvs, Faces[face].Uvs);

            return edgesOf[face].Count(edge => (current ? JoinOf(edge) : JoinWith(edge, face, uvs)) is { Seamless: true });
        }

        // Whether both faces of an edge show the same rectangle of the same texture the same way.
        public bool IsPlainRepeat(SharedEdge edge)
        {
            TexturedFace first = Faces[edge.First.Face];
            TexturedFace second = Faces[edge.Second.Face];

            return ReferenceEquals(first.Texture, second.Texture) && FaceUvs.Same(first.Uvs, second.Uvs, SameUvs);
        }
    }

    // A change of one face that makes an edge join.
    private sealed record FixCandidate(TextureFindingKind Kind, int Face, int Neighbor, Vector2[] Uvs, TileOrientation? Change, EdgeJoin Join, int Gain)
    {
        // More edges joined first, then a plain turn before a mirror, fewer turns, and the smaller jump.
        public bool IsBetterThan(FixCandidate other)
        {
            if (Gain != other.Gain)
                return Gain > other.Gain;

            int cost = Cost(Change);
            int otherCost = Cost(other.Change);

            return cost != otherCost ? cost < otherCost : Join.Difference < other.Join.Difference;
        }

        private static int Cost(TileOrientation? change)
            => change is { } known ? (known.Mirror ? 4 : 0) + Math.Min(known.QuarterTurns & 3, 4 - (known.QuarterTurns & 3)) : 0;
    }

    // The edges where one fix of a face makes the texture join.
    private sealed class EdgeFinding(TextureFindingKind kind, int face, TextureFaceFix fix)
    {
        private readonly List<int> _neighbors = [];

        public TextureFindingKind Kind { get; } = kind;

        public int Face { get; } = face;

        public TextureFaceFix Fix { get; } = fix;

        public IReadOnlyList<int> Neighbors
            => _neighbors;

        public double Difference { get; private set; }

        public double Typical { get; private set; }

        public double DifferenceAfter { get; private set; }

        public void Add(int neighbor, EdgeJoin before, EdgeJoin after)
        {
            if (!_neighbors.Contains(neighbor))
                _neighbors.Add(neighbor);

            if (before.Difference >= Difference)
                (Difference, Typical, DifferenceAfter) = (before.Difference, before.Typical, after.Difference);
        }
    }
}
