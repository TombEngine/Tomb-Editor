using Nickelony.Toolkit.Localization;
using System;
using System.IO;
using TombIDE.Core.LevelManager;

namespace TombIDE.Presentation.LevelManager;

/// <summary>
/// Turns what Core says went wrong with a level into the sentence that a page shows. The exceptions carry the problem and what it is about; their own messages are for the log.
/// </summary>
public sealed class LevelErrorText
{
	private readonly Localizer _text;

	/// <summary>
	/// Creates the describer.
	/// </summary>
	/// <param name="text">The texts.</param>
	public LevelErrorText(Localizer text)
		=> _text = text;

	/// <summary>
	/// Describes a problem with a level.
	/// </summary>
	/// <param name="exception">The exception.</param>
	/// <returns>The sentence.</returns>
	public string Describe(LevelOperationException exception)
	{
		string detail = exception.Detail ?? string.Empty;

		// The files and folders are named by their last part; the rest of a path is in the log.
		return exception.Problem switch
		{
			LevelProblem.SourceMissing or LevelProblem.NotAPrj2File or LevelProblem.BackupFile or LevelProblem.FileNotInLevel => _text.Format(Key(exception.Problem), Path.GetFileName(detail)),
			LevelProblem.Failed => _text.Format(Key(exception.Problem), exception.InnerException?.Message ?? exception.Message),
			_ => _text.Format(Key(exception.Problem), detail)
		};
	}

	/// <summary>
	/// Describes any exception that an operation on a level can end with.
	/// </summary>
	/// <param name="exception">The exception.</param>
	/// <returns>The sentence.</returns>
	public string Describe(Exception exception) => exception switch
	{
		LevelOperationException level => Describe(level),
		_ => _text.Format("TombIDE.Shell.LevelManager.Error.Other", exception.Message)
	};

	/// <summary>
	/// Gets the key of the sentence for a problem.
	/// </summary>
	/// <param name="problem">The problem.</param>
	/// <returns>The key in <c>TombIDE.json</c>.</returns>
	public static string Key(LevelProblem problem)
		=> "TombIDE.Shell.LevelManager.Error." + problem;
}
