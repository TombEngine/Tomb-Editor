using TombIDE.Core.Game;
using TombIDE.Core.Tests.Support;

namespace TombIDE.Core.Tests.Game;

/// <summary>
/// The slots of the icon mosaic (owner decision 2026-11-29): each shows what Windows itself would draw, so a missing size is a fallback and not an empty cell.
/// </summary>
[TestClass]
public class LauncherIconPreviewTests
{
	private static LauncherIconImage[] Icon(params int[] sizes)
		=> [.. sizes.Select(static size => new LauncherIconImage(size, size, 32, TestImages.Gradient(size, size, blue: (byte)size)))];

	[TestMethod]
	public void AFullIconFillsEverySlotWithItsOwnImage()
	{
		IReadOnlyList<IconSlotPreview> slots = LauncherIconPreview.ResolveSlots(Icon(256, 48, 32, 16));

		CollectionAssert.AreEqual(new[] { 256, 48, 32, 16 }, slots.Select(static slot => slot.Size).ToArray(), "The optional 24 px is not there when the icon lacks it.");
		Assert.IsTrue(slots.All(static slot => !slot.IsFallback && slot.SourceSize == slot.Size && slot.DrawnSize == slot.Size));

		IconTilePreview tile = LauncherIconPreview.ResolveTile(Icon(256, 48, 32, 16))!;

		Assert.AreEqual(256, tile.SourceSize);
		Assert.AreEqual(96, tile.DrawnSize, "A larger image is scaled down to the tile.");
		Assert.IsFalse(tile.IsFallback);
	}

	[TestMethod]
	public void TheOptionalSizeHasASlotOnlyWhenTheIconHoldsIt()
	{
		CollectionAssert.AreEqual(new[] { 256, 48, 32, 24, 16 }, LauncherIconPreview.ResolveSlots(Icon(256, 48, 32, 24, 16)).Select(static slot => slot.Size).ToArray());
	}

	[TestMethod]
	public void AMissing256ShowsTheLargestImageAtItsOwnSizeInTheSlotAndTheTileScalesItUp()
	{
		IconSlotPreview large = LauncherIconPreview.ResolveSlots(Icon(48, 32, 16))[0];

		Assert.AreEqual(256, large.Size, "The slot is always there.");
		Assert.IsTrue(large.IsFallback);
		Assert.AreEqual(48, large.SourceSize, "Windows draws the largest image that there is.");
		Assert.AreEqual(48, large.DrawnSize, "At its own size, centred in the slot.");

		IconTilePreview tile = LauncherIconPreview.ResolveTile(Icon(48, 32, 16))!;

		Assert.AreEqual(48, tile.SourceSize, "The tile shows the largest image when there is no 256 px image.");
		Assert.AreEqual(48, tile.DrawnSize, "At its own size, centred: Windows does not enlarge it.");
		Assert.IsTrue(tile.IsFallback, "With the dashed frame of a fallback.");
		Assert.AreEqual(128, LauncherIconPreview.ResolveTile(Icon(128, 32))!.SourceSize);
		Assert.AreEqual(96, LauncherIconPreview.ResolveTile(Icon(128, 32))!.DrawnSize, "An image larger than the tile is scaled down into it, fallback or not.");
	}

	[TestMethod]
	public void AMissingSmallSizeShowsTheNearestLargerImageScaledDownToTheSlot()
	{
		IReadOnlyList<IconSlotPreview> slots = LauncherIconPreview.ResolveSlots(Icon(256, 48, 16));
		IconSlotPreview thirtyTwo = slots.Single(static slot => slot.Size == 32);

		Assert.IsTrue(thirtyTwo.IsFallback);
		Assert.AreEqual(48, thirtyTwo.SourceSize, "The nearer larger image, not the 256 px one.");
		Assert.AreEqual(32, thirtyTwo.DrawnSize);
		Assert.IsFalse(slots.Single(static slot => slot.Size == 48).IsFallback);
		Assert.IsFalse(slots.Single(static slot => slot.Size == 16).IsFallback);
	}

	[TestMethod]
	public void AnIconOf48PixelsOnlyFillsEverySlotFromIt()
	{
		IReadOnlyList<IconSlotPreview> slots = LauncherIconPreview.ResolveSlots(Icon(48));

		CollectionAssert.AreEqual(new[] { 256, 48, 32, 16 }, slots.Select(static slot => slot.Size).ToArray());
		CollectionAssert.AreEqual(new[] { 48, 48, 48, 48 }, slots.Select(static slot => slot.SourceSize).ToArray());
		CollectionAssert.AreEqual(new[] { 48, 48, 32, 16 }, slots.Select(static slot => slot.DrawnSize).ToArray(), "Scaled down for the small slots, at its own size for the 256 px one.");
		CollectionAssert.AreEqual(new[] { true, false, true, true }, slots.Select(static slot => slot.IsFallback).ToArray());
	}

	[TestMethod]
	public void AnIconWithNoImageHasEmptySlotsAndNoTile()
	{
		IReadOnlyList<IconSlotPreview> slots = LauncherIconPreview.ResolveSlots([]);

		Assert.AreEqual(4, slots.Count);
		Assert.IsTrue(slots.All(static slot => slot.Source is null && slot.IsFallback && slot.DrawnSize == 0));
		Assert.IsNull(LauncherIconPreview.ResolveTile([]));
	}

	[TestMethod]
	public void AnImageThatCannotBeReadOrIsNotSquareIsNotUsed()
	{
		LauncherIconImage[] images = [new(256, 256, 32, null), new(48, 24, 32, TestImages.Gradient(48, 24, blue: 1)), .. Icon(16)];
		IReadOnlyList<IconSlotPreview> slots = LauncherIconPreview.ResolveSlots(images);

		Assert.AreEqual(16, slots[0].SourceSize, "Only the 16 px image is usable.");
		Assert.AreEqual(16, slots[0].DrawnSize);
	}
}
