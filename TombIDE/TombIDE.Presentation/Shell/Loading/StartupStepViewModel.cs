using CommunityToolkit.Mvvm.ComponentModel;

namespace TombIDE.Presentation.Shell.Loading;

/// <summary>
/// Where a step of the start of a project is.
/// </summary>
public enum StartupStepState
{
	/// <summary>The step waits for the ones before it.</summary>
	Pending,

	/// <summary>The step runs.</summary>
	Current,

	/// <summary>The step is done.</summary>
	Done
}

/// <summary>
/// A step in the list of the loading surface: what it is called, what it found (muted, after the name), and where it is.
/// </summary>
public sealed class StartupStepViewModel : ObservableObject
{
	private StartupStepState _state;
	private string? _detail;

	/// <summary>
	/// Creates a step that waits.
	/// </summary>
	/// <param name="id">The id of the step, for the code that runs it.</param>
	/// <param name="text">The name of the step.</param>
	/// <param name="detail">The muted words after the name, or <see langword="null"/>.</param>
	public StartupStepViewModel(string id, string text, string? detail = null)
	{
		Id = id;
		Text = text;
		_detail = detail;
	}

	/// <summary>Gets the id of the step.</summary>
	public string Id { get; }

	/// <summary>Gets the name of the step.</summary>
	public string Text { get; }

	/// <summary>Gets the muted words after the name, such as "(one time)", or <see langword="null"/>.</summary>
	public string? Detail
	{
		get => _detail;
		internal set
		{
			if (SetProperty(ref _detail, value))
				OnPropertyChanged(nameof(HasDetail));
		}
	}

	/// <summary>Gets a value indicating whether the step has words after its name.</summary>
	public bool HasDetail => !string.IsNullOrEmpty(_detail);

	/// <summary>Gets where the step is.</summary>
	public StartupStepState State
	{
		get => _state;
		internal set
		{
			if (!SetProperty(ref _state, value))
				return;

			OnPropertyChanged(nameof(IsDone));
			OnPropertyChanged(nameof(IsCurrent));
			OnPropertyChanged(nameof(IsPending));
		}
	}

	/// <summary>Gets a value indicating whether the step is done.</summary>
	public bool IsDone => _state == StartupStepState.Done;

	/// <summary>Gets a value indicating whether the step runs.</summary>
	public bool IsCurrent => _state == StartupStepState.Current;

	/// <summary>Gets a value indicating whether the step waits.</summary>
	public bool IsPending => _state == StartupStepState.Pending;
}
