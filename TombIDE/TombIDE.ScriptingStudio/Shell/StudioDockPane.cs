#nullable enable

using System;
using System.Windows;

namespace TombIDE.ScriptingStudio.Shell;

public enum StudioDockPaneLocation
{
	Left,
	Right,
	Bottom
}

public abstract class StudioDockPane : IDisposable
{
	protected StudioDockPane(string title, string serializationKey, StudioDockPaneLocation defaultLocation, Size defaultSize)
	{
		Title = title ?? throw new ArgumentNullException(nameof(title));
		SerializationKey = serializationKey ?? throw new ArgumentNullException(nameof(serializationKey));
		DefaultLocation = defaultLocation;
		DefaultSize = defaultSize;
	}

	public string Title { get; protected set; }

	public string SerializationKey { get; }

	public StudioDockPaneLocation DefaultLocation { get; }

	/// <summary>
	/// Gets the size the pane opens at when the default layout does not say otherwise (also the size of its
	/// auto-hide flyout and of its floating window).
	/// </summary>
	public Size DefaultSize { get; }

	/// <summary>
	/// Gets the smallest size at which the pane is still useful. Splitters and the auto-hide flyout do not go below it.
	/// </summary>
	public virtual Size MinimumSize
		=> new(Math.Min(DefaultSize.Width, 180.0), Math.Min(DefaultSize.Height, 120.0));

	public abstract UIElement Content { get; }

	public virtual void Dispose()
	{ }
}
