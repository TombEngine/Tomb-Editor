using LuaApiBuilder;
using System;
using System.IO;
using TombIDE.Shared.NewStructure;
using TombLib.LevelData;

namespace TombIDE.Shared.SharedClasses;

public static class TENApiService
{
	/// <summary>
	/// The name of the folder of the API stubs, in the script root directory.
	/// </summary>
	public const string ApiFolderName = ".API";

	/// <summary>
	/// The name of the Lua language server configuration, in the script root directory.
	/// </summary>
	public const string LuarcFileName = ".luarc.json";

	/// <summary>
	/// Injects the TEN API into the specified game project's script root directory: the stubs are generated again and the
	/// <c>.luarc.json</c> of TombIDE replaces the one of the project. The engine install and update use this.
	/// </summary>
	public static void InjectTENApi(IGameProject project, Version currentEngineVersion)
	{
		if (project.GameVersion != TRVersion.Game.TombEngine)
			return;

		GenerateApi(project, currentEngineVersion);
		_ = CopyLuarc(project, overwrite: true);
	}

	/// <summary>
	/// Generates the API stubs of the engine version into the <c>.API</c> folder of the script root directory of a Tomb Engine project.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="currentEngineVersion">The engine version the stubs describe.</param>
	/// <param name="sourceDirectory">The folder with <c>API.xml</c>, or <see langword="null"/> for the TEN folder of TombIDE.</param>
	public static void GenerateApi(IGameProject project, Version currentEngineVersion, string? sourceDirectory = null)
	{
		if (project.GameVersion != TRVersion.Game.TombEngine)
			return;

		string inputPath = Path.Combine(sourceDirectory ?? DefaultPaths.TENApiDirectory, "API.xml");
		string outputPath = Path.Combine(project.GetScriptRootDirectory(), ApiFolderName);

		var converter = new ApiConverter();
		converter.Convert(currentEngineVersion, inputPath, outputPath);
	}

	/// <summary>
	/// Copies the <c>.luarc.json</c> of TombIDE into the script root directory of a Tomb Engine project.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="overwrite">Whether a <c>.luarc.json</c> that the project has is replaced.</param>
	/// <param name="sourceDirectory">The folder with the <c>.luarc.json</c>, or <see langword="null"/> for the TEN folder of TombIDE.</param>
	/// <returns><see langword="true"/> when the file was written.</returns>
	public static bool CopyLuarc(IGameProject project, bool overwrite, string? sourceDirectory = null)
	{
		if (project.GameVersion != TRVersion.Game.TombEngine)
			return false;

		string luarcPath = Path.Combine(sourceDirectory ?? DefaultPaths.TENApiDirectory, LuarcFileName);
		string luarcTargetPath = Path.Combine(project.GetScriptRootDirectory(), LuarcFileName);

		if (!File.Exists(luarcPath) || (!overwrite && File.Exists(luarcTargetPath)))
			return false;

		File.Copy(luarcPath, luarcTargetPath, overwrite);

		return true;
	}
}
