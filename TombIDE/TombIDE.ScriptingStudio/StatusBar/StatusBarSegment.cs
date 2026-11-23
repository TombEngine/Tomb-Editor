using System;
using System.Windows;

namespace TombIDE.ScriptingStudio.StatusBar;

/// <summary>
/// One item of the status bar: an identity, a zone, a place in the zone, and the element that shows it.
/// </summary>
/// <remarks>
/// A segment that has nothing to say collapses its element, so the bar needs no knowledge of what is on it. The element keeps itself current;
/// the bar only places it.
/// </remarks>
public sealed class StatusBarSegment
{
	/// <summary>
	/// Initializes a new instance of the <see cref="StatusBarSegment"/> class.
	/// </summary>
	/// <param name="id">The identity of the segment, unique in the bar.</param>
	/// <param name="zone">The zone the segment stands in.</param>
	/// <param name="order">The place in the zone, smaller first.</param>
	/// <param name="content">The element that shows the segment.</param>
	public StatusBarSegment(string id, StatusBarZone zone, int order, UIElement content)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(id);
		ArgumentNullException.ThrowIfNull(content);

		Id = id;
		Zone = zone;
		Order = order;
		Content = content;
	}

	/// <summary>Gets the identity of the segment.</summary>
	public string Id { get; }

	/// <summary>Gets the zone of the segment.</summary>
	public StatusBarZone Zone { get; }

	/// <summary>Gets the place of the segment in its zone, smaller first.</summary>
	public int Order { get; }

	/// <summary>Gets the element that shows the segment.</summary>
	public UIElement Content { get; }
}
