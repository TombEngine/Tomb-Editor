using System.Collections.Generic;

namespace TombIDE.Core.Engines;

/// <summary>
/// What a new project of an engine is made of: the package of the engine and the archives that are laid over it. The archives are extracted in the order given into the
/// project folder, and a later archive replaces the files of an earlier one. The few steps that are code, not data, are the install quirk of the engine (see
/// <see cref="IEngineQuirks"/>).
/// </summary>
public sealed record InstallLayout
{
	/// <summary>The file name of the engine package in the folder of the engine packages (the presets folder of the IDE).</summary>
	public required string PresetArchive { get; init; }

	/// <summary>
	/// Gets a value indicating whether the package of the engine does not ship with the IDE: its makers publish it, and the user downloads it and installs it from the file
	/// ("Install from file"). The bundled packages are not searched for it.
	/// </summary>
	public bool DownloadedSeparately { get; init; }

	/// <summary>The archives that are extracted after the package, relative to the templates folder of the IDE (<c>Shared/Sounds.zip</c>).</summary>
	public IReadOnlyList<string> Layers { get; init; } = [];

	/// <summary>The archive of the optional FLEP component, relative to the templates folder, or <see langword="null"/>. It is extracted after <see cref="Layers"/>.</summary>
	public string? FlepArchive { get; init; }

	/// <summary>The icon of the launcher, relative to the templates folder of the IDE.</summary>
	public required string LauncherIcon { get; init; }

	/// <summary>The folders that exist after the install even when no archive had them, relative to the engine folder.</summary>
	public IReadOnlyList<string> CreatedFolders { get; init; } = [];

	/// <summary>The folder that receives <see cref="EngineDefinition.OriginalAudioFiles"/>, relative to the engine folder.</summary>
	public string OriginalAudioFolder { get; init; } = "audio";
}
