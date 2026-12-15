using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.ScriptingStudio.Navigation;

/// <summary>
/// The one way to jump somewhere in the studio (plan 2.5): outline, search results, problems, references, output links and the Script Catalog all
/// call it. It opens the file in a tab (or shows the tab that has it), puts the caret and selection at the target, and records the place the user
/// leaves in the navigation history before it jumps.
/// </summary>
public interface INavigationService
{
	/// <summary>
	/// Shows a target.
	/// </summary>
	/// <param name="target">Where to go.</param>
	/// <param name="options">How to show it, or <see langword="null"/> for <see cref="NavigationOptions.Default"/>.</param>
	/// <param name="cancellationToken">A token that cancels the jump.</param>
	/// <returns><see langword="true"/> when the target was shown; <see langword="false"/> when the file does not exist or cannot be opened (the reason is logged) and the history is left as it was.</returns>
	Task<bool> GoToAsync(NavigationTarget target, NavigationOptions? options = null, CancellationToken cancellationToken = default);
}
