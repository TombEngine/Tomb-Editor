using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace TombIDE.ScriptingStudio.StatusBar;

/// <summary>
/// The registry behind the status bar of one project: the segments of each zone, in order. It is the one registration API (plan phase 5):
/// slices and modules contribute through <see cref="IStatusBarContributor"/> or call <see cref="Register"/> themselves.
/// </summary>
/// <remarks>
/// The collections are what the view binds to; they change on the UI thread, which is where every call belongs.
/// </remarks>
internal sealed class StatusBarService
{
	private readonly ObservableCollection<StatusBarSegment> _left = [];
	private readonly ObservableCollection<StatusBarSegment> _center = [];
	private readonly ObservableCollection<StatusBarSegment> _right = [];

	/// <summary>
	/// Initializes a new instance of the <see cref="StatusBarService"/> class and registers the segments of the contributors.
	/// </summary>
	/// <param name="contributors">The contributors of the project scope.</param>
	public StatusBarService(IEnumerable<IStatusBarContributor> contributors)
	{
		foreach (IStatusBarContributor contributor in contributors)
		{
			foreach (StatusBarSegment segment in contributor.CreateSegments())
				_ = Register(segment);
		}
	}

	/// <summary>Gets the segments of the left zone.</summary>
	public ObservableCollection<StatusBarSegment> Left => _left;

	/// <summary>Gets the segments of the center zone.</summary>
	public ObservableCollection<StatusBarSegment> Center => _center;

	/// <summary>Gets the segments of the right zone.</summary>
	public ObservableCollection<StatusBarSegment> Right => _right;

	/// <summary>
	/// Gets every segment, left zone first.
	/// </summary>
	public IReadOnlyList<StatusBarSegment> Segments => [.. _left, .. _center, .. _right];

	/// <summary>
	/// Adds a segment to its zone.
	/// </summary>
	/// <param name="segment">The segment.</param>
	/// <returns>The handle that removes the segment again.</returns>
	/// <exception cref="InvalidOperationException">A segment of the same id is registered.</exception>
	public IDisposable Register(StatusBarSegment segment)
	{
		ArgumentNullException.ThrowIfNull(segment);

		if (Segments.Any(existing => existing.Id == segment.Id))
			throw new InvalidOperationException($"A status bar segment '{segment.Id}' is registered already.");

		ObservableCollection<StatusBarSegment> zone = ZoneOf(segment.Zone);
		int index = zone.TakeWhile(existing => existing.Order <= segment.Order).Count();

		zone.Insert(index, segment);

		return new Handle(this, segment);
	}

	private ObservableCollection<StatusBarSegment> ZoneOf(StatusBarZone zone)
		=> zone switch
		{
			StatusBarZone.Left => _left,
			StatusBarZone.Center => _center,
			_ => _right
		};

	private sealed class Handle(StatusBarService owner, StatusBarSegment segment) : IDisposable
	{
		private bool _isDisposed;

		public void Dispose()
		{
			if (_isDisposed)
				return;

			_isDisposed = true;
			_ = owner.ZoneOf(segment.Zone).Remove(segment);
		}
	}
}
