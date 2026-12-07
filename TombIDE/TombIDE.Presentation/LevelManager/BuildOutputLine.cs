using CommunityToolkit.Mvvm.ComponentModel;

namespace TombIDE.Presentation.LevelManager;

/// <summary>
/// What a line of the build output is, which decides its icon and its colour.
/// </summary>
public enum BuildLineKind
{
	/// <summary>A note: muted text without an icon (the start of the batch, a message of the loader).</summary>
	Info,

	/// <summary>The level that is being built: the compile icon and its percentage; the line is updated as the build goes on.</summary>
	Progress,

	/// <summary>A level that was built: a tick.</summary>
	Success,

	/// <summary>A warning of the loader or the compiler.</summary>
	Warning,

	/// <summary>A level that was not built, or an error that stopped the build: the error icon, and for a level the links that help with it.</summary>
	Error
}

/// <summary>
/// A line of the build output (design V16).
/// </summary>
public sealed class BuildOutputLine : ObservableObject
{
	private BuildLineKind _kind;
	private string _text;

	/// <summary>
	/// Creates the line.
	/// </summary>
	/// <param name="kind">What the line is.</param>
	/// <param name="text">The text.</param>
	/// <param name="row">The level that the line is about, or <see langword="null"/>.</param>
	public BuildOutputLine(BuildLineKind kind, string text, LevelRowViewModel? row = null)
	{
		_kind = kind;
		_text = text;

		Row = row;
	}

	/// <summary>Gets what the line is. A line that shows the progress of a level becomes a success or an error when the level is finished.</summary>
	public BuildLineKind Kind
	{
		get => _kind;
		set
		{
			if (!SetProperty(ref _kind, value))
				return;

			OnPropertyChanged(nameof(IconKey));
			OnPropertyChanged(nameof(HasIcon));
			OnPropertyChanged(nameof(HasLevelActions));
		}
	}

	/// <summary>Gets or sets the text.</summary>
	public string Text
	{
		get => _text;
		set => SetProperty(ref _text, value);
	}

	/// <summary>Gets the level that the line is about, or <see langword="null"/>.</summary>
	public LevelRowViewModel? Row { get; }

	/// <summary>Gets the key of the icon of the line, or an empty text for a note.</summary>
	public string IconKey => _kind switch
	{
		BuildLineKind.Progress => "Actions/compile",
		BuildLineKind.Success => "Misc/tick",
		BuildLineKind.Warning => "General/severity-warning",
		BuildLineKind.Error => "General/severity-error",
		_ => string.Empty
	};

	/// <summary>Gets a value indicating whether the line has an icon.</summary>
	public bool HasIcon => IconKey.Length > 0;

	/// <summary>Gets a value indicating whether the line offers "Open in Tomb Editor" and "Level settings": a level that was not built.</summary>
	public bool HasLevelActions => _kind == BuildLineKind.Error && Row is not null;
}

/// <summary>
/// A problem that a build found: a level that was not built, or a warning for a level.
/// </summary>
/// <param name="Level">The name of the level, or an empty text for a problem that belongs to no level.</param>
/// <param name="Text">What is wrong.</param>
/// <param name="IsWarning">Whether it is a warning and not an error.</param>
/// <param name="Row">The level, or <see langword="null"/>.</param>
public sealed record BuildProblem(string Level, string Text, bool IsWarning, LevelRowViewModel? Row);
