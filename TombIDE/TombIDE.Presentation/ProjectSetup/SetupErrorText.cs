using Nickelony.Toolkit.Localization;
using System;
using System.IO;
using TombIDE.Core.EnginePackages;
using TombIDE.Core.ProjectSetup;

namespace TombIDE.Presentation.ProjectSetup;

/// <summary>
/// Turns what Core says went wrong with a package, a new project or an import into the sentence that the page shows above its footer. The exceptions carry the problem and what it is about;
/// their own messages are for the log.
/// </summary>
public sealed class SetupErrorText
{
	private readonly Localizer _text;

	/// <summary>
	/// Creates the describer.
	/// </summary>
	/// <param name="text">The texts.</param>
	public SetupErrorText(Localizer text)
		=> _text = text;

	/// <summary>
	/// Describes a problem with a project that is created or imported.
	/// </summary>
	/// <param name="exception">The exception.</param>
	/// <returns>The sentence.</returns>
	public string Describe(ProjectSetupException exception)
	{
		string detail = exception.Detail ?? string.Empty;

		return exception.Problem switch
		{
			ProjectSetupProblem.InvalidName => _text["TombIDE.Shell.Setup.Error.InvalidName"],
			ProjectSetupProblem.ReservedName => _text["TombIDE.Shell.Setup.Error.ReservedName"],
			ProjectSetupProblem.FolderNotEmpty => _text.Format("TombIDE.Shell.Setup.FolderNotEmpty", detail),
			ProjectSetupProblem.FoldersOverlap => _text["TombIDE.Shell.Setup.Error.FoldersOverlap"],
			ProjectSetupProblem.ArchiveMissing => _text.Format("TombIDE.Shell.Setup.Error.ArchiveMissing", Path.GetFileName(detail)),
			ProjectSetupProblem.AssetsMissing => _text.Format("TombIDE.Shell.Setup.Error.AssetsMissing", detail),
			ProjectSetupProblem.OriginalAudioIncomplete => _text.Format("TombIDE.Shell.Setup.Error.AudioIncomplete", Path.GetFileName(detail)),
			ProjectSetupProblem.MusicPackInvalid => _text.Format("TombIDE.Shell.Setup.Error.MusicInvalid", Path.GetFileName(detail)),
			ProjectSetupProblem.PackageIncomplete => _text.Format("TombIDE.Shell.Setup.Error.PackageIncomplete", detail),
			ProjectSetupProblem.InstallFailed => _text.Format("TombIDE.Shell.Setup.Error.InstallFailed", exception.InnerException?.Message ?? exception.Message),
			ProjectSetupProblem.FolderNotWritable => _text.Format("TombIDE.Shell.Setup.Error.FolderNotWritable", detail),
			ProjectSetupProblem.FileBlocked => _text.Format("TombIDE.Shell.Setup.Error.FileBlocked", detail),
			ProjectSetupProblem.EngineNotChosen => _text["TombIDE.Shell.Setup.Error.EngineNotChosen"],
			ProjectSetupProblem.FolderMissing => _text.Format("TombIDE.Shell.Setup.Error.FolderMissing", detail),
			ProjectSetupProblem.ProjectFileExists => _text.Format("TombIDE.Shell.Setup.Error.ProjectFileExists", Path.GetFileName(detail)),
			ProjectSetupProblem.FolderNotNamed => _text["TombIDE.Shell.Setup.Error.FolderNotNamed"],
			_ => _text.Format("TombIDE.Shell.Setup.Error.Other", exception.Message)
		};
	}

	/// <summary>
	/// Describes a problem with an engine package.
	/// </summary>
	/// <param name="exception">The exception.</param>
	/// <returns>The sentence.</returns>
	public string Describe(PackageException exception)
	{
		string file = Path.GetFileName(exception.Path ?? string.Empty);

		return exception.Problem switch
		{
			PackageProblem.NotAnArchive => _text.Format("TombIDE.Shell.Setup.Package.NotAnArchive", file),
			PackageProblem.ManifestMissing => _text.Format("TombIDE.Shell.Setup.Package.ManifestMissing", file),
			PackageProblem.ManifestInvalid => _text.Format("TombIDE.Shell.Setup.Package.ManifestInvalid", file),
			PackageProblem.UnknownEngine => _text.Format("TombIDE.Shell.Setup.Package.UnknownEngine", file),
			PackageProblem.EngineNotOffered => _text.Format("TombIDE.Shell.Setup.Package.EngineNotOffered", file),
			PackageProblem.HashMismatch => _text.Format("TombIDE.Shell.Setup.Package.HashMismatch", file),
			PackageProblem.SourceUnavailable => _text["TombIDE.Shell.Setup.Package.Offline"],
			_ => _text.Format("TombIDE.Shell.Setup.Package.Unreadable", file)
		};
	}

	/// <summary>
	/// Describes any exception that a creation or an import can end with.
	/// </summary>
	/// <param name="exception">The exception.</param>
	/// <returns>The sentence.</returns>
	public string Describe(Exception exception) => exception switch
	{
		ProjectSetupException setup => Describe(setup),
		PackageException package => Describe(package),
		_ => _text.Format("TombIDE.Shell.Setup.Error.Other", exception.Message)
	};
}
