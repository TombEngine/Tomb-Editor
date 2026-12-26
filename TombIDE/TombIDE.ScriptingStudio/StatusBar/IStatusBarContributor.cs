using System.Collections.Generic;

namespace TombIDE.ScriptingStudio.StatusBar;

/// <summary>
/// Supplies segments of the status bar. A slice or a language module of the project scope registers one as a scoped
/// <c>IStatusBarContributor</c>; the bar asks each once when the window is built. A module that activates later calls
/// <see cref="StatusBarService.Register"/> and disposes the handle when it goes.
/// </summary>
public interface IStatusBarContributor
{
	/// <summary>
	/// Creates the segments of the contributor.
	/// </summary>
	/// <returns>The segments.</returns>
	IEnumerable<StatusBarSegment> CreateSegments();
}
