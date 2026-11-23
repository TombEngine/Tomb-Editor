using System;
using System.IO;
using System.Linq;
using TombIDE.Shared.NewStructure;
using TombIDE.Shared.SharedClasses;
using TombLib.LevelData;

namespace TombIDE.ProjectMaster.Services.TenApi;

/// <summary>
/// Gives a Tomb Engine project the files that the Lua language server needs for the API completion of the engine: the <c>.API</c> stubs and the <c>.luarc.json</c> in the
/// script root directory (plan T45, T32). Projects that were created before <see cref="TENApiService"/> existed have neither, and the Scripting Studio never generates them,
/// so TombIDE checks them when a project opens.
/// </summary>
/// <remarks>
/// Nothing that exists is replaced: a <c>.luarc.json</c> that the author edited stays as it is, and a <c>.API</c> folder that has files is the one of the engine version the
/// project was last updated to (the engine update generates it again).
/// </remarks>
public static class TenApiProvisioningService
{
	/// <summary>
	/// Generates the missing TEN API files of a project.
	/// </summary>
	/// <param name="project">The project; nothing happens for any other game.</param>
	/// <param name="engineVersion">The engine version of the project, or <see langword="null"/> to read it from the engine files.</param>
	/// <param name="sourceDirectory">The folder with <c>API.xml</c> and <c>.luarc.json</c>, or <see langword="null"/> for the TEN folder of TombIDE.</param>
	/// <returns>What was written.</returns>
	public static TenApiProvisioningResult EnsureApi(IGameProject project, Version? engineVersion = null, string? sourceDirectory = null)
	{
		if (project.GameVersion != TRVersion.Game.TombEngine)
			return TenApiProvisioningResult.None;

		string scriptRoot = project.GetScriptRootDirectory();

		// A project whose script folder is gone has nothing to complete; the studio tells the user about the folder.
		if (!Directory.Exists(scriptRoot))
			return TenApiProvisioningResult.None;

		var result = TenApiProvisioningResult.None;
		string apiFolder = Path.Combine(scriptRoot, TENApiService.ApiFolderName);

		if (!Directory.Exists(apiFolder) || !Directory.EnumerateFileSystemEntries(apiFolder).Any())
		{
			TENApiService.GenerateApi(project, engineVersion ?? project.GetCurrentEngineVersion(), sourceDirectory);
			result |= TenApiProvisioningResult.ApiGenerated;
		}

		if (TENApiService.CopyLuarc(project, overwrite: false, sourceDirectory))
			result |= TenApiProvisioningResult.LuarcCopied;

		return result;
	}
}

/// <summary>
/// What <see cref="TenApiProvisioningService.EnsureApi"/> wrote.
/// </summary>
[Flags]
public enum TenApiProvisioningResult
{
	/// <summary>Nothing was missing, or the project is no Tomb Engine project.</summary>
	None = 0,

	/// <summary>The <c>.API</c> stubs were generated.</summary>
	ApiGenerated = 1,

	/// <summary>The <c>.luarc.json</c> was copied.</summary>
	LuarcCopied = 2
}
