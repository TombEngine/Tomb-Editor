using System.Collections.Generic;
using System.ComponentModel;

namespace TombIDE.Agent;

/// <summary>The arguments of <c>project.publish</c>.</summary>
/// <param name="ArchiveFile">The zip file, or <see langword="null"/> for the suggested one.</param>
/// <param name="ReadmeText">The text of the README, or <see langword="null"/> for none.</param>
/// <param name="Overwrite">Whether an archive that is there may be replaced.</param>
/// <param name="Project">The project, or <see langword="null"/> for the project in front.</param>
internal sealed record PublishArguments(
	[property: Description("The full path of the .zip file to write; its folder must exist. Empty for the file that project.getPublishPlan suggests (suggestedArchiveFile), in the project folder.")] string? ArchiveFile = null,
	[property: Description("The text of the README.txt at the root of the archive. Empty for an archive without one, as on the Publish page.")] string? ReadmeText = null,
	[property: Description("True to replace an archive that is there already; it is replaced only when the new one is whole. False by default: a file that exists is refused.")] bool Overwrite = false,
	[property: Description(AgentProjects.ProjectArgument)] string? Project = null);

/// <summary>The answer of <c>project.getPublishPlan</c>.</summary>
/// <param name="ProjectFile">The project file.</param>
/// <param name="CanPublish">Whether an archive can be written now.</param>
/// <param name="Problem">Why it cannot.</param>
/// <param name="SuggestedArchiveFile">The file that is written when the command names none.</param>
/// <param name="ArchiveExists">Whether that file is there already.</param>
/// <param name="FileCount">The number of files of the archive.</param>
/// <param name="CompiledLevelCount">The number of compiled levels among them.</param>
/// <param name="LevelCount">The number of levels of the project.</param>
/// <param name="TotalBytes">The size of the files.</param>
/// <param name="HasLauncher">Whether the archive has a program that starts the game.</param>
/// <param name="Entries">The files and folders of the archive.</param>
/// <param name="CompiledLevels">The compiled levels of the archive.</param>
internal sealed record PublishPlanResult(
	[property: Description("The full path of the .trproj file of the project.")] string ProjectFile,
	[property: Description("Whether project.publish can write an archive now.")] bool CanPublish,
	[property: Description("Why it cannot (the project has no level, or no file to ship, or its levels are being built), or nothing.")] string? Problem,
	[property: Description("The full path of the .zip file that project.publish writes when it names none: the name of the project in the project folder.")] string SuggestedArchiveFile,
	[property: Description("Whether that file is there already; project.publish then needs overwrite, or another archiveFile.")] bool ArchiveExists,
	[property: Description("The number of files that the archive will contain, without the README.")] int FileCount,
	[property: Description("How many of them are compiled levels. Compare it with levelCount: a level that was never built is not in the archive (levels.build builds the levels).")] int CompiledLevelCount,
	[property: Description("The number of levels of the project.")] int LevelCount,
	[property: Description("The size of the files together in bytes, before they are compressed.")] long TotalBytes,
	[property: Description("Whether the archive has a program at its root that starts the game.")] bool HasLauncher,
	[property: Description("The files and folders of the archive with the number and size of the files of each: those at its root and those of its Engine folder. The archive has the files that the engine ships and the launcher; the .prj2 files, the script sources outside of the engine folder and the state of the Scripting Studio never ship.")] IReadOnlyList<PublishEntryInfo> Entries,
	[property: Description("The paths of the compiled levels in the archive.")] IReadOnlyList<string> CompiledLevels);

/// <summary>A file or folder of the archive.</summary>
/// <param name="Path">The path in the archive.</param>
/// <param name="FileCount">The number of files.</param>
/// <param name="Bytes">The size of the files.</param>
internal sealed record PublishEntryInfo(
	[property: Description("The path of the file in the archive, or of the folder with a slash at its end.")] string Path,
	[property: Description("The number of files.")] int FileCount,
	[property: Description("The size of the files in bytes, before they are compressed.")] long Bytes);

/// <summary>The answer of <c>project.publish</c>.</summary>
/// <param name="ArchiveFile">The archive.</param>
/// <param name="FileCount">The number of files in it.</param>
/// <param name="ArchiveBytes">The size of the archive.</param>
/// <param name="HasReadme">Whether it has a README.</param>
/// <param name="Replaced">Whether an archive was replaced.</param>
internal sealed record PublishAnswer(
	[property: Description("The full path of the .zip file that was written.")] string ArchiveFile,
	[property: Description("The number of files in it.")] int FileCount,
	[property: Description("The size of the .zip file in bytes.")] long ArchiveBytes,
	[property: Description("Whether it has a README.txt at its root.")] bool HasReadme,
	[property: Description("Whether it replaced an archive that was there.")] bool Replaced);
