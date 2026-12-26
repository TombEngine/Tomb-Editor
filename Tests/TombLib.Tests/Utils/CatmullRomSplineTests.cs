using System.Numerics;
using TombLib.Utils;

namespace TombLib.Tests.Utils;

[TestClass]
public sealed class CatmullRomSplineTests
{
    [TestMethod]
    public void ReusedPathMatchesScalarCameraPlaybackAcrossCuts()
    {
        Vector3[] cameras = [new(-250.5f, 20, 1), new(0, -180, 125), new(4096, 12, 86), new(-128, 24, 450)];
        var points = new List<Vector3>();

        foreach (int count in new[] { 4, 2, 1, 0, 3 })
        {
            var segment = cameras[..count];
            CatmullRomSpline.EvaluatePositions(segment, 7, points);

            if (count < 2)
            {
                CollectionAssert.AreEqual(segment, points);
                continue;
            }

            var x = CatmullRomSpline.PadKnots(segment.Select(p => p.X).ToArray());
            var y = CatmullRomSpline.PadKnots(segment.Select(p => p.Y).ToArray());
            var z = CatmullRomSpline.PadKnots(segment.Select(p => p.Z).ToArray());
            Assert.AreEqual((count - 1) * 7 + 1, points.Count);

            for (int i = 0; i < points.Count; i++)
            {
                float t = i / 7.0f;
                var expected = new Vector3(CatmullRomSpline.Evaluate(t, x), CatmullRomSpline.Evaluate(t, y), CatmullRomSpline.Evaluate(t, z));
                Assert.AreEqual(expected, points[i]);
            }
        }
    }
}
