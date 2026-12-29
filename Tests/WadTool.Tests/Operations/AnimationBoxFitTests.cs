using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TestSupport;
using TombLib;
using TombLib.LevelData;
using TombLib.Wad;
using TombLib.Wad.Catalog;
using TombLib.WPF;
using WadTool.Operations;

namespace WadTool.Tests.Operations;

/// <summary>The warning about collision boxes that fitted the meshes of a moveable until one of them was replaced.</summary>
[TestClass]
public sealed class AnimationBoxFitTests
{
    private static readonly WadMoveableId s_id = new(35);

    // The catalog says which moveable shows the meshes of another one.
    [ClassInitialize]
    public static void Initialize(TestContext context)
    {
        CatalogSetup.EnsureLoaded();
        Assert.IsTrue(AppLocalization.Instance.LoadLanguage("EN"));
    }

    [TestMethod]
    public void AMeshThatIsLargerNamesTheMoveableAndTheWayToNewBoxes()
    {
        (Wad2 wad, WadMoveable moveable) = Create(s_id);
        string text = Replace(wad, moveable, 1, 5.0f)!;

        StringAssert.Contains(text, s_id.ShortName(wad.GameVersion));
        StringAssert.Contains(text, "\"Calculate\" in the \"Bounding Box\" panel");
    }

    [TestMethod]
    public void AMeshOfNearlyTheSameSizeIsNoReason()
    {
        (Wad2 wad, WadMoveable moveable) = Create(s_id);

        Assert.IsNull(Replace(wad, moveable, 1, 1.0f));
        Assert.IsNull(Replace(wad, moveable, 1, 1.05f));
    }

    [TestMethod]
    public void BoxesThatWereNeverAroundTheMeshesAreNoReason()
    {
        // The box of a door lies beside the leaf.
        (Wad2 wad, WadMoveable moveable) = Create(s_id);

        foreach (WadKeyFrame keyFrame in KeyFrames(moveable))
            keyFrame.BoundingBox = new BoundingBox(keyFrame.BoundingBox.Minimum + new Vector3(600.0f), keyFrame.BoundingBox.Maximum + new Vector3(600.0f));

        Assert.IsNull(Replace(wad, moveable, 1, 5.0f));
    }

    [TestMethod]
    public void AnObjectWithoutACollisionIsNoReason()
    {
        (Wad2 wad, WadMoveable moveable) = Create(s_id);
        KeyFrames(moveable).ForEach(static keyFrame => keyFrame.BoundingBox = new BoundingBox());

        Assert.IsNull(Replace(wad, moveable, 1, 5.0f));
    }

    [TestMethod]
    public void AMoveableWithoutAPoseIsNoReason()
    {
        (Wad2 wad, WadMoveable moveable) = Create(s_id);
        KeyFrames(moveable).ForEach(static keyFrame => keyFrame.Angles.RemoveAt(0));
        Assert.IsNull(Replace(wad, moveable, 1, 5.0f));

        moveable.Animations.Clear();
        Assert.IsNull(Replace(wad, moveable, 1, 5.0f));
    }

    [TestMethod]
    public void AMeshOfTheSkinOfLaraNamesLara_AndHerOwnHiddenMeshIsNoReason()
    {
        (Wad2 wad, WadMoveable lara) = Create(WadMoveableId.Lara);
        WadMoveable skin = lara.Clone();
        var skinId = new WadMoveableId(TrCatalog.GetMoveableSkin(wad.GameVersion, WadMoveableId.Lara.TypeId));

        // The skin has no animations of its own.
        var stored = new WadMoveable(skinId);
        stored.Bones.AddRange(skin.Bones);
        wad.Moveables.Add(skinId, stored);

        Assert.IsNull(Replace(wad, lara, 1, 5.0f));
        StringAssert.Contains(Replace(wad, stored, 1, 5.0f), " " + WadMoveableId.Lara.ShortName(wad.GameVersion) + " ");
    }

    private static List<WadKeyFrame> KeyFrames(WadMoveable moveable)
        => [.. moveable.Animations.SelectMany(static animation => animation.KeyFrames)];

    // Gives a bone a larger mesh and asks for the warning.
    private static string? Replace(Wad2 wad, WadMoveable moveable, int bone, float factor)
    {
        List<WadMesh> oldMeshes = moveable.Meshes;
        WadMesh mesh = oldMeshes[bone].Clone();

        mesh.VertexPositions = mesh.VertexPositions.ConvertAll(position => position * factor);
        moveable.Bones[bone].Mesh = mesh;

        return AnimationBoxFit.Describe(wad, moveable, oldMeshes);
    }

    // A wad with one moveable, whose boxes are calculated.
    private static (Wad2 Wad, WadMoveable Moveable) Create(WadMoveableId id)
    {
        var wad = new Wad2 { GameVersion = TRVersion.Game.TR4 };
        WadMoveable moveable = WadFixture.RichMoveable(id.TypeId, WadFixture.CheckerTexture(32, 32), WadFixture.GradientTexture(32, 32));
        List<WadKeyFrame> keyFrames = KeyFrames(moveable);
        IReadOnlyList<BoundingBox> boxes = WadAnimationPoses.CalculateBoxes(wad, moveable, keyFrames, null);

        for (int i = 0; i < keyFrames.Count; i++)
            keyFrames[i].BoundingBox = boxes[i];

        wad.Moveables.Add(id, moveable);

        return (wad, moveable);
    }
}
