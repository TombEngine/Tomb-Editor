using System.Windows;
using System.Windows.Controls;
using TombIDE.Presentation.Game;

namespace TombIDE.Wpf.Views;

/// <summary>
/// The In-game images section of the Game page.
/// </summary>
public partial class GameImagesSectionView : UserControl
{
	/// <summary>
	/// Creates the view.
	/// </summary>
	public GameImagesSectionView()
		=> InitializeComponent();

	/// <summary>
	/// Finds the view of a slot, so that the page can bring it into view.
	/// </summary>
	/// <param name="slotId">The id of the slot.</param>
	/// <returns>The element, or <see langword="null"/> when the slot has no view yet.</returns>
	public FrameworkElement? FindSlot(string slotId)
	{
		if (DataContext is not ImageSlotsSectionViewModel section || section.Find(slotId) is not { } slot)
			return null;

		return Slots.ItemContainerGenerator.ContainerFromItem(slot) as FrameworkElement;
	}
}
