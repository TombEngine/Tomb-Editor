using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;

namespace TombIDE.ScriptingStudio.Features.Results;

/// <summary>
/// Knows which result list the next-result keys (F4 and Shift+F4) walk: the list that was filled last and still has results, as in Visual Studio Code, where the keys follow the
/// latest search or reference search. When that list is cleared, the keys go to the list filled before it, if that one has results.
/// </summary>
/// <remarks>
/// <see cref="TakesTheResultKeys"/> is the one place that decides whether F4 walks results or is left to the host (it launches the game there). The owner decided the rule on
/// 2026-11-24: F4 walks the results while any exist, as in Visual Studio Code, and otherwise launches the game.
/// </remarks>
internal sealed class ResultNavigator : IDisposable
{
	// The lists that were used, the latest first.
	private readonly List<ResultListModel> _lists = [];

	/// <summary>
	/// Occurs when the list that the keys walk, or whether it has anything to walk, changed.
	/// </summary>
	public event EventHandler? Changed;

	/// <summary>
	/// Gets a value indicating whether there is a result to go to.
	/// </summary>
	public bool HasResults => Active is not null;

	/// <summary>
	/// Gets a value indicating whether the keys of the next result (F4 and Shift+F4) are taken by the results. This is the one rule (the decision of the owner of 2026-11-24): the keys are the
	/// results' while any list has a result, and the host's (it launches the game on F4) otherwise.
	/// </summary>
	public bool TakesTheResultKeys => HasResults;

	private ResultListModel? Active => _lists.FirstOrDefault(static list => list.HasResults);

	/// <summary>
	/// Makes a list the one that the keys walk.
	/// </summary>
	/// <param name="list">The list.</param>
	public void Use(ResultListModel list)
	{
		ArgumentNullException.ThrowIfNull(list);

		if (!_lists.Remove(list))
			list.PropertyChanged += HandleListChanged;

		_lists.Insert(0, list);

		Changed?.Invoke(this, EventArgs.Empty);
	}

	/// <summary>
	/// Goes to the next result of the list in use.
	/// </summary>
	public void Next()
		=> Active?.NextResult();

	/// <summary>
	/// Goes to the previous result of the list in use.
	/// </summary>
	public void Previous()
		=> Active?.PreviousResult();

	/// <inheritdoc/>
	public void Dispose()
	{
		foreach (ResultListModel list in _lists)
			list.PropertyChanged -= HandleListChanged;

		_lists.Clear();
	}

	private void HandleListChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == nameof(ResultListModel.HasResults))
			Changed?.Invoke(this, EventArgs.Empty);
	}
}
