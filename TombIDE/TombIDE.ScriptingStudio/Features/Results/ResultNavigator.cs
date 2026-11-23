using System;

namespace TombIDE.ScriptingStudio.Features.Results;

/// <summary>
/// Knows which result list the next-result keys (F4 and Shift+F4) walk: the list that was filled last, as in Visual Studio Code, where the keys follow the latest search or
/// reference search.
/// </summary>
internal sealed class ResultNavigator
{
	private ResultListModel? _active;

	/// <summary>
	/// Occurs when the list that the keys walk, or whether it has anything to walk, changed.
	/// </summary>
	public event EventHandler? Changed;

	/// <summary>
	/// Gets a value indicating whether there is a result to go to.
	/// </summary>
	public bool HasResults => _active?.HasResults == true;

	/// <summary>
	/// Makes a list the one that the keys walk.
	/// </summary>
	/// <param name="list">The list.</param>
	public void Use(ResultListModel list)
	{
		ArgumentNullException.ThrowIfNull(list);

		if (ReferenceEquals(_active, list))
		{
			Changed?.Invoke(this, EventArgs.Empty);

			return;
		}

		if (_active is not null)
			_active.PropertyChanged -= HandleListChanged;

		_active = list;
		_active.PropertyChanged += HandleListChanged;

		Changed?.Invoke(this, EventArgs.Empty);
	}

	/// <summary>
	/// Goes to the next result of the list in use.
	/// </summary>
	public void Next()
		=> _active?.NextResult();

	/// <summary>
	/// Goes to the previous result of the list in use.
	/// </summary>
	public void Previous()
		=> _active?.PreviousResult();

	private void HandleListChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
	{
		if (e.PropertyName == nameof(ResultListModel.HasResults))
			Changed?.Invoke(this, EventArgs.Empty);
	}
}
