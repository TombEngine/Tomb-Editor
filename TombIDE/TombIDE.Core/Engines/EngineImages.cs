using System.Collections.Generic;
using System.Linq;

namespace TombIDE.Core.Engines;

/// <summary>
/// The pictures of the game that the Game page lets the user change for an engine (plan step 8.2a). The launcher icon and the splash screen are not slots: every project with a launcher
/// has them, and the page follows the layout of the project folder for them.
/// </summary>
public sealed record EngineImages
{
	/// <summary>An engine without pictures that the page changes.</summary>
	public static readonly EngineImages None = new();

	/// <summary>The slots, in the order in which the page lists them.</summary>
	public IReadOnlyList<ImageSlot> Slots { get; init; } = [];

	/// <summary>
	/// Finds a slot.
	/// </summary>
	/// <param name="id">The id of the slot.</param>
	/// <returns>The slot, or <see langword="null"/> when the engine has none of that id.</returns>
	public ImageSlot? Find(string id)
		=> Slots.FirstOrDefault(slot => slot.Id == id);
}
