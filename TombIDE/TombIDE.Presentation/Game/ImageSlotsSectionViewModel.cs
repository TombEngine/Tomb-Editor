using Nickelony.Toolkit.Localization;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TombIDE.Core.Engines;
using TombIDE.Presentation.Shell;

namespace TombIDE.Presentation.Game;

/// <summary>
/// The In-game images section of the Game page (design U01 to U03, U10): one <see cref="ImageSlotViewModel"/> for each slot of the engine's data, in the order of the data. An engine that
/// has no slot (TR2Main, tomb3) has no section.
/// </summary>
public sealed class ImageSlotsSectionViewModel : GameSectionViewModel
{
	/// <summary>
	/// Creates the section.
	/// </summary>
	/// <param name="session">The project that the section is about.</param>
	/// <param name="services">What the page needs from the application.</param>
	/// <param name="busy">Whether the page writes something.</param>
	/// <param name="shape">The screen shape of the previews of the page.</param>
	public ImageSlotsSectionViewModel(ProjectSessionViewModel session, GameServices services, GameBusyState busy, ScreenShapeSelection shape)
		: base(GameSectionIds.Images, services.Text, "TombIDE.Shell.Game.Images.")
	{
		Slots = [.. session.Session.Project.Engine.Images.Slots.Select(slot => new ImageSlotViewModel(session, services, busy, shape, slot))];

		foreach (ImageSlotViewModel slot in Slots)
			slot.Changed += (_, _) => NotifyProblemsChanged();
	}

	/// <summary>Gets the slots of the engine, which the page shows one under the other.</summary>
	public IReadOnlyList<ImageSlotViewModel> Slots { get; }

	/// <inheritdoc/>
	public override bool IsVisible => Slots.Count > 0;

	/// <inheritdoc/>
	public override IReadOnlyList<GameProblem> Problems => [.. Slots.SelectMany(static slot => slot.Problems)];

	/// <summary>
	/// Finds a slot.
	/// </summary>
	/// <param name="id">The id of the slot.</param>
	/// <returns>The slot, or <see langword="null"/> when the engine has none of that id.</returns>
	public ImageSlotViewModel? Find(string id)
		=> Slots.FirstOrDefault(slot => slot.Id == id);

	/// <summary>
	/// Reads the files of every slot again.
	/// </summary>
	/// <returns>A task that is complete when every slot shows what the project has.</returns>
	public async Task RefreshAsync()
	{
		foreach (ImageSlotViewModel slot in Slots)
			await slot.RefreshAsync();
	}
}
