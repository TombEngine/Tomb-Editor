using TombLib.Theming.Wpf;

namespace TombIDE.ScriptingStudio.Tests.Infrastructure;

/// <summary>
/// The theme store of the test host: it keeps the id in memory, and refuses to save while <see cref="FailWith"/> is set, as a store does when its file cannot be written.
/// </summary>
internal sealed class FaultableThemeStore : IThemeSelectionStore
{
	private string? _id;

	/// <summary>Gets or sets the exception that every save throws, or <see langword="null"/> for a store that saves.</summary>
	public Exception? FailWith { get; set; }

	/// <inheritdoc/>
	public string? Load()
		=> _id;

	/// <inheritdoc/>
	public ValueTask SaveAsync(string id, CancellationToken cancellationToken = default)
	{
		if (FailWith is { } failure)
			throw failure;

		_id = id;

		return ValueTask.CompletedTask;
	}
}
