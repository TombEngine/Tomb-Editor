using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Projects;
using TombLib.Utils;

namespace TombIDE.Core.Engines;

/// <summary>
/// The quirks of the Tomb Engine: the fixups of a new project and the API stubs that the language server reads.
/// </summary>
internal sealed class TombEngineQuirks : IEngineQuirks
{
	private const string AudioFolderName = "Audio";
	private const string OriginalSoundFile = "005.wav";
	private const string ReplacementSoundFile = "999.wav";

	/// <inheritdoc/>
	public string? FindMissingAssets(IdeResources resources)
		=> Directory.Exists(resources.AssetsDirectory) ? null : resources.AssetsDirectory;

	/// <inheritdoc/>
	public Task AfterInstallAsync(InstallContext context, CancellationToken cancellationToken = default)
		=> Task.Run(() => AfterInstall(context, cancellationToken), cancellationToken);

	/// <inheritdoc/>
	public Task<IReadOnlyList<string>> CompleteOpenedProjectAsync(Project project, IdeResources resources, CancellationToken cancellationToken = default)
		=> Task.Run(() => CompleteOpenedProject(project, resources), cancellationToken);

	/// <inheritdoc/>
	public Task<IReadOnlyList<string>> AfterUpdateAsync(UpdateContext context, CancellationToken cancellationToken = default)
		=> Task.Run(() => AfterUpdate(context), cancellationToken);

	// The stubs of the new version replace the ones of the old; files of the author in the .API folder stay (the generation only replaces what its stamp lists). The .luarc.json is the
	// configuration of the IDE for the language server: an update is the one time that it may need new settings, so a file that the IDE wrote is brought up to date (the legacy update
	// replaced it whatever it held), and a file that the author edited is kept and reported.
	private static IReadOnlyList<string> AfterUpdate(UpdateContext context)
	{
		string scriptRoot = context.Project.ScriptDirectory;

		if (!Directory.Exists(scriptRoot))
			return [];

		TenApiStubs.GenerateApi(scriptRoot, context.NewVersion, context.Resources.TenApiDirectory);

		if (TenApiStubs.RefreshLuarc(scriptRoot, context.Resources.TenApiDirectory) != LuarcRefresh.KeptEdited)
			return [];

		string shipped = Path.Combine(context.Resources.TenApiDirectory, TenApiStubs.LuarcFileName);

		return ["The " + TenApiStubs.LuarcFileName + " of the script folder has changes of its own and was kept. The settings of the IDE for the new version are in " + shipped + "."];
	}

	private static void AfterInstall(InstallContext context, CancellationToken cancellationToken)
	{
		// The shared audio of the classic engines is a folder called "audio"; this engine reads "Audio", and a rename to a name that differs in case needs a name in between.
		RenameFolderCase(context.EngineRoot, AudioFolderName);

		string audioFolder = Path.Combine(context.EngineRoot, AudioFolderName);
		string original = Path.Combine(audioFolder, OriginalSoundFile);
		string replacement = Path.Combine(audioFolder, ReplacementSoundFile);

		if (File.Exists(original) && !File.Exists(replacement))
			File.Move(original, replacement);

		cancellationToken.ThrowIfCancellationRequested();

		DirectoryUtils.DeepCopy(context.Resources.AssetsDirectory, Path.Combine(context.ProjectRoot, "Assets"));

		cancellationToken.ThrowIfCancellationRequested();

		// A new project gets the stubs of the engine it was installed with, and the language server configuration of the IDE.
		Version version = InstalledVersionReader.Read(context.Engine, context.EngineRoot);

		TenApiStubs.GenerateApi(context.ScriptDirectory, version, context.Resources.TenApiDirectory);
		_ = TenApiStubs.CopyLuarc(context.ScriptDirectory, overwrite: true, context.Resources.TenApiDirectory);
	}

	private static void RenameFolderCase(string parent, string name)
	{
		string? existing = FolderReader.GetFolders(parent).FirstOrDefault(folder => string.Equals(Path.GetFileName(folder), name, StringComparison.OrdinalIgnoreCase));

		if (existing is null)
		{
			_ = Directory.CreateDirectory(Path.Combine(parent, name));

			return;
		}

		if (string.Equals(Path.GetFileName(existing), name, StringComparison.Ordinal))
			return;

		string temporary = Path.Combine(parent, name + "_temp");

		Directory.Move(existing, temporary);
		Directory.Move(temporary, Path.Combine(parent, name));
	}

	// Nothing that exists is replaced: a .luarc.json that the author edited stays as it is, and a .API folder that has files and no stamp of the IDE is the one of the engine version
	// the project was last updated to (the engine update generates it again). A folder that carries the stamp and lacks TEN.lua (written last) is a partial one of ours and is generated
	// again, and so is one whose stamp records no engine version once the engine files are there, so the stubs of a project whose engine was missing are made again later.
	private static IReadOnlyList<string> CompleteOpenedProject(Project project, IdeResources resources)
	{
		string scriptRoot = project.ScriptDirectory;

		// A project whose script folder is gone has nothing to complete; the studio tells the user about the folder.
		if (!Directory.Exists(scriptRoot))
			return [];

		TenApiStubs.DeleteStaleTemporaryFolders(scriptRoot);

		var written = new List<string>();
		string apiFolder = Path.Combine(scriptRoot, TenApiStubs.ApiFolderName);

		if (NeedsApi(apiFolder, project, out Version version))
		{
			TenApiStubs.GenerateApi(scriptRoot, version, resources.TenApiDirectory);
			written.Add(TenApiStubs.ApiFolderName);
		}

		if (TenApiStubs.CopyLuarc(scriptRoot, overwrite: false, resources.TenApiDirectory))
			written.Add(TenApiStubs.LuarcFileName);

		return written;
	}

	private static bool NeedsApi(string apiFolder, Project project, out Version version)
	{
		version = InstalledVersionReader.Unknown;

		if (!Directory.Exists(apiFolder) || !Directory.EnumerateFileSystemEntries(apiFolder).Any())
		{
			version = project.ReadInstalledVersion();

			return true;
		}

		// A folder without our stamp is the one of the engine install or of the author: it stays as it is.
		if (!TenApiStubs.TryReadStamp(apiFolder, out Version? stamped))
			return false;

		// The stamp is written first and TEN.lua last: a folder that has the stamp and not the main file is a partial one of ours.
		if (!File.Exists(Path.Combine(apiFolder, TenApiStubs.MainFileName)))
		{
			version = project.ReadInstalledVersion();

			return true;
		}

		// The stubs of a project whose engine files were missing record no version: they are made again as soon as the engine version is known.
		if (stamped is null)
		{
			version = project.ReadInstalledVersion();

			return TenApiStubs.IsKnownVersion(version);
		}

		return false;
	}
}
