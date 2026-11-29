namespace TombIDE.Core.Engines;

/// <summary>
/// Where the picture of a slot that the engine's package ships is, so that Reset to Default can bring it back. The paths are relative to the templates folder of the IDE
/// (<see cref="IdeResources.TemplatesDirectory"/>).
/// </summary>
public abstract record ImageDefault;

/// <summary>
/// A picture that is a file of the templates folder.
/// </summary>
/// <param name="Path">The path of the file, relative to the templates folder (<c>Defaults/TR4 Resources/load.bmp</c>).</param>
public sealed record TemplateFileDefault(string Path) : ImageDefault;

/// <summary>
/// A picture that is a file inside an archive of the templates folder (the package of the engine, or an archive of resources).
/// </summary>
/// <param name="Archive">The archive, relative to the templates folder (<c>Presets/TR1.zip</c>).</param>
/// <param name="Entry">The path of the file in the archive, with forward slashes (<c>Engine/data/images/legal.webp</c>).</param>
public sealed record ArchiveEntryDefault(string Archive, string Entry) : ImageDefault
{
	/// <summary>The file name of the picture in the archive.</summary>
	public string FileName => Entry[(Entry.LastIndexOf('/') + 1)..];
}
