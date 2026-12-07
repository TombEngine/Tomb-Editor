using Nickelony.Toolkit.Imaging;
using System;
using System.Collections.Generic;
using System.Linq;

namespace TombIDE.Core.Game;

/// <summary>
/// What one slot of the icon mosaic of the Game page shows (owner decision 2026-11-29, after the old WinForms page): the image that fills the slot, how large it is drawn, and whether it is the
/// fallback that Windows uses because the icon lacks the size of the slot.
/// </summary>
/// <param name="Size">The edge of the slot in pixels.</param>
/// <param name="Source">The image that fills the slot; <see langword="null"/> when the icon has no image at all.</param>
/// <param name="SourceSize">The edge of that image in pixels, or 0 when there is none.</param>
/// <param name="DrawnSize">The edge at which the image is drawn, centered in the slot: the slot's own size, or the size of the image when it is smaller than the slot (nothing larger exists).</param>
/// <param name="IsFallback">Whether the icon lacks this size, so that the slot shows what Windows draws instead (or nothing, when the icon has no image).</param>
public sealed record IconSlotPreview(int Size, RasterImage? Source, int SourceSize, int DrawnSize, bool IsFallback);

/// <summary>
/// What the tile of the mosaic shows: the 256 px image scaled down to the size that the Large icons view of Explorer draws, or, when the icon has none of 256 px, the largest image as it is, centered in the cell.
/// </summary>
/// <param name="Source">The image.</param>
/// <param name="SourceSize">The edge of the image in pixels.</param>
/// <param name="DrawnSize">The edge at which the image is drawn, centered in the tile cell: the size of the tile, or the size of the image when it is smaller (an image is never enlarged).</param>
/// <param name="IsFallback">Whether the icon has no 256 px image, so that the tile shows the largest image as Windows does, as it is and centered.</param>
public sealed record IconTilePreview(RasterImage Source, int SourceSize, int DrawnSize, bool IsFallback);

/// <summary>
/// Works out the slots of the icon mosaic as Windows would draw the icon: a size that the icon holds is shown as it is; a size that it lacks shows the nearest larger image scaled down to the
/// slot, or, when nothing larger exists, the largest image at its own size, centered in the slot (as the Extra large icons view of Explorer and the old WinForms page do).
/// </summary>
public static class LauncherIconPreview
{
	/// <summary>
	/// Works out the slots: 256, 48, 32 and 16 px always, and 24 px only when the icon holds it (it is optional).
	/// </summary>
	/// <param name="images">The images of the icon.</param>
	/// <returns>The slots, the largest first.</returns>
	public static IReadOnlyList<IconSlotPreview> ResolveSlots(IReadOnlyList<LauncherIconImage> images)
	{
		LauncherIconImage[] held = Held(images);
		bool hasOptional = held.Any(static image => image.Width == LauncherIconSizes.Optional);
		var slots = new List<IconSlotPreview>();

		foreach (int size in LauncherIconSizes.Required.Concat(hasOptional ? [LauncherIconSizes.Optional] : []).OrderByDescending(static size => size))
			slots.Add(ResolveSlot(held, size));

		return slots;
	}

	/// <summary>
	/// Works out the scaled tile.
	/// </summary>
	/// <param name="images">The images of the icon.</param>
	/// <returns>The tile; <see langword="null"/> when the icon has no image at all.</returns>
	public static IconTilePreview? ResolveTile(IReadOnlyList<LauncherIconImage> images)
	{
		LauncherIconImage[] held = Held(images);
		LauncherIconImage? source = held.FirstOrDefault(static image => image.Width == LauncherIconSizes.Largest) ?? held.OrderByDescending(static image => image.Width).FirstOrDefault();

		if (source?.Pixels is not { } pixels)
			return null;

		// A larger image is scaled down into the cell; a smaller one is never enlarged, only centered.
		return new IconTilePreview(pixels, source.Width, Math.Min(LauncherIconSizes.LargeIconsView, source.Width), source.Width != LauncherIconSizes.Largest);
	}

	private static LauncherIconImage[] Held(IReadOnlyList<LauncherIconImage> images)
		=> [.. images.Where(static image => image.IsSquare && image.Pixels is not null)];

	private static IconSlotPreview ResolveSlot(LauncherIconImage[] held, int size)
	{
		if (held.FirstOrDefault(image => image.Width == size) is { Pixels: { } exact })
			return new IconSlotPreview(size, exact, size, size, IsFallback: false);

		// The nearest larger image, else the largest that there is.
		LauncherIconImage? source = held.Where(image => image.Width > size).OrderBy(static image => image.Width).FirstOrDefault() ?? held.OrderByDescending(static image => image.Width).FirstOrDefault();

		if (source?.Pixels is not { } pixels)
			return new IconSlotPreview(size, null, 0, 0, IsFallback: true);

		return new IconSlotPreview(size, pixels, source.Width, Math.Min(size, source.Width), IsFallback: true);
	}
}
