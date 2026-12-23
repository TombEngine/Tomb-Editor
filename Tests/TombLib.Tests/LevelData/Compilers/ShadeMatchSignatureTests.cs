using System.Numerics;
using TombLib.LevelData.Compilers;

namespace TombLib.Tests;

/// <summary>
/// The compilers look up the matched color of a portal vertex by its signature. A lookup must find only the signature
/// with the same position, alternate group and water flag, never another one whose hash code happens to match.
/// </summary>
[TestClass]
public class ShadeMatchSignatureTests
{
    [TestMethod]
    public void SignaturesWithEqualHashCodesAreDifferentKeys()
    {
        var seen = new Dictionary<int, ShadeMatchSignature>();

        for (int i = 0; i < 4_000_000; i++)
        {
            var signature = new ShadeMatchSignature
            {
                IsWater = i % 2 == 1,
                AlternateGroup = i / 2 % 4 - 1,
                Position = new Vector3(i / 8 % 200 * 256, i / 1_600 % 50 * 64, i / 80_000 * 1024)
            };

            if (!seen.TryGetValue(signature.GetHashCode(), out var earlier))
            {
                seen.Add(signature.GetHashCode(), signature);
                continue;
            }

            var colors = new Dictionary<ShadeMatchSignature, Vector3> { [earlier] = Vector3.One };

            Assert.IsFalse(earlier.Equals(signature));
            Assert.IsFalse(colors.ContainsKey(signature));
            return;
        }

        Assert.Fail("No two signatures with equal hash codes were found.");
    }

    [TestMethod]
    public void SignaturesWithEqualFieldsAreOneKey()
    {
        var colors = new Dictionary<ShadeMatchSignature, Vector3>
        {
            [new ShadeMatchSignature { IsWater = true, AlternateGroup = 2, Position = new Vector3(1024.0f, -512.0f, 2048.0f) }] = Vector3.One
        };

        Assert.IsTrue(colors.ContainsKey(new ShadeMatchSignature { IsWater = true, AlternateGroup = 2, Position = new Vector3(1024.0f, -512.0f, 2048.0f) }));
        Assert.IsFalse(colors.ContainsKey(new ShadeMatchSignature { IsWater = false, AlternateGroup = 2, Position = new Vector3(1024.0f, -512.0f, 2048.0f) }));
        Assert.IsFalse(colors.ContainsKey(new ShadeMatchSignature { IsWater = true, AlternateGroup = -1, Position = new Vector3(1024.0f, -512.0f, 2048.0f) }));
    }
}
