using System;
using System.Windows;

namespace TombIDE.ScriptingStudio.Hosting;

/// <summary>
/// A plain text editor that the studio makes for its host (plan step 6.7: the README of the Publish page): the text editor of the code editors in plain text mode, with no line numbers, in the
/// font, the size and the colours of the studio's own editors, which follow what the user changes in the Options window of the studio.
/// </summary>
public interface IStudioTextEditor : IDisposable
{
	/// <summary>Gets the control that the host puts in its window. It fills the place that it is given.</summary>
	FrameworkElement View { get; }

	/// <summary>Gets or sets the text of the editor.</summary>
	string Text { get; set; }

	/// <summary>Raised when the user (or a set of <see cref="Text"/>) changed the text.</summary>
	event EventHandler? TextChanged;
}
