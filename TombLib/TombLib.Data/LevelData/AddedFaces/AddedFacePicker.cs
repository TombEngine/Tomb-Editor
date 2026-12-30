#nullable enable

using System;
using System.Numerics;
using TombLib.Utils;

namespace TombLib.LevelData.AddedFaces;

/// <summary>
/// Finds the added face of a room that a ray hits. The faces that cover one of a sector and the loose ones are looked up on their own, so a search for the surface alone does not pay for plants. Each lookup is made for the first ray that needs it.
/// </summary>
/// <param name="faces">The added faces of the room.</param>
internal sealed class AddedFacePicker(AddedRoomFaces faces)
{
    private FaceLookup? _covering;
    private FaceLookup? _loose;

    /// <inheritdoc cref="AddedRoomFaces.Pick"/>
    public (AddedRoomFace Face, float Distance)? Pick(Ray ray, float maxDistance, bool withLoose)
    {
        if (faces.Bounds is not { } bounds || !Collision.RayIntersectsBox(ray, Widen(bounds.Minimum, bounds.Maximum), out float _))
            return null;

        var hit = new MeshPickHit(maxDistance, includeBackfaces: false);

        (_covering ??= new FaceLookup(faces, coversFace: true)).Pick(ray, ref hit);

        if (withLoose)
            (_loose ??= new FaceLookup(faces, coversFace: false)).Pick(ray, ref hit);

        return hit.Face < 0 ? null : (faces.Faces[hit.Face], hit.Distance);
    }

    // Flat faces and rays along them need some room for rounding.
    private static BoundingBox Widen(Vector3 minimum, Vector3 maximum)
        => new(minimum - Vector3.One, maximum + Vector3.One);

    private sealed class FaceLookup
    {
        private readonly Geometry _geometry;
        private readonly int _count;
        private readonly MeshPickIndex<Geometry>? _index;

        public FaceLookup(AddedRoomFaces faces, bool coversFace)
        {
            ReadOnlySpan<AddedRoomFace> all = faces.FaceSpan;
            var numbers = new int[all.Length];

            for (int number = 0; number < all.Length; number++)
            {
                if (all[number].Group.CoversFace == coversFace)
                    numbers[_count++] = number;
            }

            _geometry = new Geometry(faces, numbers);
            _index = MeshPickIndex<Geometry>.Create(_geometry, _count, faces.Bounds!.Value);
        }

        public void Pick(Ray ray, ref MeshPickHit hit)
        {
            if (_index is not null)
            {
                _index.Pick(ray, ref hit);
                return;
            }

            for (int i = 0; i < _count; i++)
                _geometry.PickFace(i, ray, ref hit);
        }
    }

    private readonly struct Geometry(AddedRoomFaces faces, int[] numbers) : IPickGeometry
    {
        public BoundingBox GetFaceBounds(int face)
        {
            AddedRoomFace added = faces.FaceSpan[numbers[face]];
            var minimum = new Vector3(float.PositiveInfinity);
            var maximum = new Vector3(float.NegativeInfinity);

            foreach (ref readonly AddedRoomCorner corner in faces.CornerSpan.Slice(added.FirstCorner, added.CornerCount))
            {
                minimum = Vector3.Min(minimum, corner.Position);
                maximum = Vector3.Max(maximum, corner.Position);
            }

            return Widen(minimum, maximum);
        }

        public void PickFace(int face, Ray ray, ref MeshPickHit hit)
        {
            ref readonly AddedRoomFace added = ref faces.FaceSpan[numbers[face]];
            ReadOnlySpan<AddedRoomCorner> corners = faces.CornerSpan.Slice(added.FirstCorner, added.CornerCount);
            Vector3 first = corners[0].Position;

            for (int corner = 2; corner < corners.Length; corner++)
            {
                Vector3 second = corners[corner - 1].Position;
                Vector3 third = corners[corner].Position;

                if (!Collision.RayIntersectsTriangle(ray, first, second, third, true, out float distance, out _) || !IsInFront(numbers[face], distance, hit))
                    continue;

                // The back is there only when it is drawn.
                if (Vector3.Dot(ray.Direction, Vector3.Cross(second - first, third - first)) <= 0.0f || faces.TextureOf(added).DoubleSided)
                    (hit.Face, hit.Distance) = (numbers[face], distance);
            }
        }

        // The order of the boxes says nothing about faces at one place, so the order in which they are drawn decides.
        private bool IsInFront(int number, float distance, in MeshPickHit hit)
        {
            if (hit.Face < 0 || float.Abs(distance - hit.Distance) > DrawnFacePicker.FlatGap)
                return distance < hit.Distance;

            if (number == hit.Face)
                return false;

            DrawnLayer layer = faces.LayerOf(faces.FaceSpan[number]);
            DrawnLayer other = faces.LayerOf(faces.FaceSpan[hit.Face]);

            return layer == other ? number > hit.Face : layer > other;
        }
    }
}
