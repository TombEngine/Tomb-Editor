#nullable enable

using System.Numerics;
using TestSupport;
using TombLib.Wad;
using TombLib.WPF;
using TombLib.WPF.Services;
using WadTool.Features.Dialogs.ResizeModel;
using WadTool.Operations;

namespace WadTool.Tests.Features.Dialogs.ResizeModel;

/// <summary>The window of the resize, and the resize of the object that is selected in the main window.</summary>
[TestClass]
[DoNotParallelize]
public sealed class ResizeModelWindowTests
{
    [TestMethod]
    public void TheFactorsFollowEachOtherUntilTheProportionsAreFree_AndTheSizeIsShown()
    {
        var (window, resized) = CreateWindow(new WadStaticId(5));

        Assert.IsFalse(window.HasMovement);
        string size = window.SizeText;

        window.Y = 2.0;
        Assert.AreEqual((2.0, 2.0, 2.0), (window.X, window.Y, window.Z));
        Assert.AreNotEqual(size, window.SizeText);

        window.KeepProportions = false;
        window.X = 0.5;
        Assert.AreEqual((0.5, 2.0, 2.0), (window.X, window.Y, window.Z));

        window.KeepProportions = true;
        window.Z = 4.0;
        Assert.AreEqual((1.0, 4.0, 4.0), (window.X, window.Y, window.Z));
        Assert.AreEqual(string.Empty, window.Notes);

        window.ConfirmCommand.Execute(null);
        Assert.AreEqual(true, window.DialogResult);
        Assert.AreEqual((new Vector3(1.0f, 4.0f, 4.0f), true), resized.Single());
    }

    [TestMethod]
    public void ATooLargeFactorIsToldInTheWindow_WhichStaysOpen()
    {
        var (window, resized) = CreateWindow(new WadMoveableId(WadFixture.RichMoveableId));

        Assert.IsTrue(window.HasMovement);
        window.X = 100000.0;
        window.ConfirmCommand.Execute(null);

        Assert.IsNull(window.DialogResult);
        StringAssert.Contains(window.Problem, "The largest factor that fits");
        Assert.AreEqual(0, resized.Count);

        window.X = 1.5;
        Assert.AreEqual(string.Empty, window.Problem);
        window.ResizesMovement = false;
        window.ConfirmCommand.Execute(null);

        Assert.AreEqual((new Vector3(1.5f), false), resized.Single());
    }

    [TestMethod]
    public void TheMovementGrowsWithTheObject_ButNotThatOfLara()
    {
        Assert.IsTrue(AppLocalization.Instance.LoadLanguage("EN"));

        Assert.IsTrue(MovementAtTheStart(new WadMoveableId(WadFixture.RichMoveableId)));
        Assert.IsFalse(MovementAtTheStart(WadMoveableId.Lara));

        static bool MovementAtTheStart(WadMoveableId id)
        {
            var wad = WadFixture.Create();
            var moveable = new WadMoveable(id);

            return new ResizeModelWindowViewModel(wad, moveable, (_, _) => { }, new LocalizationService()).ResizesMovement;
        }
    }

    [TestMethod]
    public void ARememberedScaleIsShown_AndResetGoesBackToTheOriginal()
    {
        Assert.IsTrue(AppLocalization.Instance.LoadLanguage("EN"));

        var wad = WadFixture.Create();
        var id = new WadMoveableId(WadFixture.RichMoveableId);
        var before = wad.Moveables[id];

        string size = Open().SizeText;
        StringAssert.StartsWith(size, "Size: ");

        var first = Open();
        first.KeepProportions = false;
        first.X = 3.0;
        first.ResizesMovement = false;
        first.ConfirmCommand.Execute(null);

        var second = Open();
        Assert.AreEqual((3.0, 1.0, 1.0, false), (second.X, second.Y, second.Z, second.ResizesMovement));
        StringAssert.StartsWith(second.SizeText, "Original " + size.Split('\n')[0].Replace("Size", "size", StringComparison.Ordinal));
        Assert.AreEqual(string.Empty, second.Problem);

        var resized = wad.Moveables[id];
        second.ConfirmCommand.Execute(null);
        Assert.AreSame(resized, wad.Moveables[id], "Nothing was changed in the window.");

        // 2 is twice the original, not twice the present size.
        var third = Open();
        third.KeepProportions = false;
        third.X = 2.0;
        third.ConfirmCommand.Execute(null);
        Assert.AreEqual(before.Bones[0].Mesh.VertexPositions[1] * new Vector3(2, 1, 1), wad.Moveables[id].Bones[0].Mesh.VertexPositions[1]);

        var last = Open();
        last.ResetCommand.Execute(null);
        Assert.AreEqual((1.0, 1.0, 1.0), (last.X, last.Y, last.Z));
        Assert.IsNull(last.DialogResult, "The user still confirms it.");
        last.ConfirmCommand.Execute(null);

        Assert.IsNull(wad.Moveables[id].ScaleNote);
        Assert.AreEqual(size, Open().SizeText);

        ResizeModelWindowViewModel Open()
            => new(wad, wad.Moveables[id], (factors, movement) => wad.Moveables[id] = (WadMoveable?)WadModelResize.Resize(wad, wad.Moveables[id], factors, movement, ofOriginal: true) ?? wad.Moveables[id], new LocalizationService());
    }

    private static (ResizeModelWindowViewModel Window, List<(Vector3 Factors, bool Movement)> Resized) CreateWindow(IWadObjectId id)
    {
        Assert.IsTrue(AppLocalization.Instance.LoadLanguage("EN"));

        var wad = WadFixture.Create();
        var wadObject = wad.TryGet(id)!;
        List<(Vector3, bool)> resized = [];

        return (new ResizeModelWindowViewModel(wad, wadObject, Resize, new LocalizationService()), resized);

        void Resize(Vector3 factors, bool movement)
        {
            _ = WadModelResize.Resize(wad, wadObject, factors, movement);
            resized.Add((factors, movement));
        }
    }
}
