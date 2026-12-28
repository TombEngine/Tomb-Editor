using System.Numerics;
using TombEditor.Features.Panel3D.ObjectBrush;

namespace TombEditor.Tests.Features.Panel3D.ObjectBrush;

/// <summary>How the direction of the object brush follows the pointer.</summary>
[TestClass]
public sealed class BrushDirectionTests
{
    [TestMethod]
    public void TheDirectionTurnsTheShorterWayAndOnlyAPartOfItAtOnce()
    {
        var direction = new BrushDirection();

        direction.Follow(Vector3.Zero, new Vector3(0.05f, 0.0f, 0.0f));
        Assert.IsNull(direction.Angle, "The pointer hardly moved.");

        direction.Follow(Vector3.Zero, new Vector3(100.0f, 0.0f, 0.0f));
        Assert.AreEqual(90.0f, direction.Angle);

        direction.Angle = 10.0f;
        direction.Follow(Vector3.Zero, new Vector3(-100.0f, 0.0f, 0.0f));
        Assert.AreEqual(335.0f, direction.Angle!.Value, 0.01f, "35 percent of the 100 degrees back from 10 to 270.");
    }
}
