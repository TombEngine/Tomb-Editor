using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TombIDE.Core.Engines;
using TombIDE.Core.Projects;

namespace TombIDE.Core.Game;

/// <summary>
/// Where the files of a slot are in a project, found as the game finds them (plan step 8.2b): the file of a fixed slot, the name that a script gives and the folders the game searches for
/// it, and the folder that the versions for other shapes of screen are in.
/// </summary>
internal sealed class ImageSlotFiles
{
	// The extensions that a TRX game reads, in the order of its own list; a name that has no file is looked for again with another one.
	private static readonly string[] s_trxExtensions = [".webp", ".png", ".jpg", ".jpeg", ".pcx", ".bmp"];

	private ImageSlotFiles(Project project, ImageSlot slot)
	{
		Project = project;
		Slot = slot;
		EngineRoot = project.EngineRoot;
	}

	public Project Project { get; }

	public ImageSlot Slot { get; }

	public string EngineRoot { get; }

	/// <summary>The file of a slot of a fixed name (also the pak file); <see langword="null"/> for a slot that a script names.</summary>
	public string? FixedFile { get; private init; }

	/// <summary>The script that names the picture, when it was found.</summary>
	public string? ScriptFile { get; private init; }

	/// <summary>The text of the script.</summary>
	public string? ScriptText { get; private init; }

	/// <summary>Where the script names the picture; <see langword="null"/> when it names none.</summary>
	public ScriptReference? Reference { get; private init; }

	/// <summary>The layout of the files of a TRX game, when the project has one.</summary>
	public GameflowLayout? Layout { get; private init; }

	/// <summary>Whether the script is a script that the slot can name a picture in.</summary>
	public bool HasScript => ScriptFile is not null;

	/// <summary>The file that holds the picture of the slot as it is now; <see langword="null"/> when there is none.</summary>
	public string? PictureFile { get; private init; }

	/// <summary>The name that the script gives the picture.</summary>
	public string? ReferenceName => Reference?.Value;

	/// <summary>
	/// Finds the files of a slot.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="slot">The slot.</param>
	/// <returns>Where the files are.</returns>
	public static ImageSlotFiles Resolve(Project project, ImageSlot slot)
	{
		string engineRoot = project.EngineRoot;

		switch (slot.Locator)
		{
			case FixedFileLocator fixedFile:
				return Fixed(project, slot, Join(engineRoot, fixedFile.Path));

			case PakImageLocator pak:
				return Fixed(project, slot, Join(engineRoot, pak.Path));

			case GameflowJsonPathLocator json:
				return ResolveJson(project, slot, json);

			case LuaCallLocator call:
				return ResolveLua(project, slot, call.File, call);

			case LuaLevelPropertyLocator property:
				return ResolveLua(project, slot, property.File, property);

			default:
				throw new NotSupportedException("The locator " + slot.Locator + " is not known.");
		}
	}

	/// <summary>
	/// Finds where the link of the slot to its script goes: at the name of the picture when the script names it, otherwise where the name would be added (the place that <see cref="ScriptReferenceEditor"/>
	/// writes it to), and at the top of the file for a slot whose picture the script does not name (the logo of the Tomb Engine and <c>Settings.lua</c>).
	/// </summary>
	/// <returns>The place; <see langword="null"/> for a slot without a link, or when the script is not there.</returns>
	public ScriptLocation? FindScriptLocation()
	{
		if (Slot.ScriptLinkFile is not { } linkFile)
			return null;

		if (Slot.Locator is ScriptReferenceLocator locator)
		{
			if (ScriptFile is not { } script || ScriptText is not { } text)
				return null;

			return ScriptReferenceEditor.Locate(text, locator) is { } offset ? ScriptLocation.At(script, text, offset) : new ScriptLocation(script, 0, 0);
		}

		string file = Join(Project.ScriptDirectory, linkFile);

		return File.Exists(file) ? new ScriptLocation(file, 0, 0) : null;
	}

	/// <summary>
	/// Joins a path of the engine data (forward or back slashes) to a folder.
	/// </summary>
	public static string Join(string root, string relative)
		=> Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar));

	/// <summary>
	/// Joins a path to a folder and tells which file it is, but only when the file is inside the folder: a name with <c>..</c> in it leads out and is no picture of the project.
	/// </summary>
	public static string? JoinInside(string root, string relative)
	{
		string full = Path.GetFullPath(Join(root, relative));

		return FolderPaths.IsSameOrInside(full, root) ? full : null;
	}

	/// <summary>
	/// Tells whether a path is inside a folder without a link on the way: a junction or a symbolic link below the folder leads out of it, and nothing is written or removed through one.
	/// </summary>
	public static bool IsInsideWithoutLinks(string root, string path)
	{
		if (!FolderPaths.IsSameOrInside(path, root))
			return false;

		// The probe below reads a junction whose reparse data cannot be read as no link; the final path that the operating system gives is the second fence.
		if (!LocalPath.IsFolderOrDescendantThroughLinks(FolderPaths.Normalize(path), FolderPaths.Normalize(root), LocalPathComparisonPolicy.CaseInsensitive))
			return false;

		string normalizedRoot = FolderPaths.Normalize(root);
		string current = Path.GetDirectoryName(FolderPaths.Normalize(path)) ?? normalizedRoot;

		while (FolderPaths.IsSameOrInside(current, normalizedRoot) && !FolderPaths.IsSame(current, normalizedRoot))
		{
			if (Directory.Exists(current) && FileSystemLinkProbe.IsLink(current, File.GetAttributes(current)))
				return false;

			current = Path.GetDirectoryName(current) ?? normalizedRoot;
		}

		return !File.Exists(path) || !FileSystemLinkProbe.IsLink(path, File.GetAttributes(path));
	}

	/// <summary>
	/// The folder that new pictures of the slot are written to when there is no picture to put them beside.
	/// </summary>
	/// <returns>The folder.</returns>
	public string WriteFolder()
	{
		if (Slot.Locator is GameflowJsonPathLocator && Layout is { } layout)
			return Join(EngineRoot, layout.WriteFolder);

		return EngineRoot;
	}

	/// <summary>
	/// The folder that holds the versions for other shapes of screen: the folder of the picture.
	/// </summary>
	public string? PictureFolder
		=> PictureFile is null ? null : Path.GetDirectoryName(PictureFile);

	/// <summary>
	/// Lists the versions of the picture: a folder next to it that is named after a shape and holds a file of the same name.
	/// </summary>
	/// <returns>The versions, the narrowest shape first.</returns>
	public IReadOnlyList<ImageVersion> FindVersions()
	{
		if (Slot.ShapeVersions is not { } rules || PictureFile is null || PictureFolder is not { } folder)
			return [];

		string fileName = Path.GetFileName(PictureFile);
		var versions = new List<ImageVersion>();

		foreach (string directory in FolderReader.GetFolders(folder))
		{
			if (!ScreenShape.TryParseFolder(Path.GetFileName(directory), out ScreenShape? shape) || FileSystemLinkProbe.IsLink(directory, File.GetAttributes(directory)))
				continue;

			string file = Path.Combine(directory, fileName);

			if (File.Exists(file))
				versions.Add(new ImageVersion(shape.Value, file, rules.Offered.Contains(shape.Value)));
		}

		return [.. versions.OrderBy(static version => version.Shape.Ratio)];
	}

	/// <summary>
	/// Finds the folder for the versions of a shape: the one that exists (a folder may be spelled <c>4X3</c>), or the one that a version would be written to.
	/// </summary>
	/// <param name="shape">The shape.</param>
	/// <returns>The folder, or <see langword="null"/> when the slot has no picture file to put it beside.</returns>
	public string? VersionFolder(ScreenShape shape)
	{
		if (PictureFolder is not { } folder)
			return null;

		foreach (string directory in FolderReader.GetFolders(folder))
		{
			if (ScreenShape.TryParseFolder(Path.GetFileName(directory), out ScreenShape? existing) && existing == shape)
				return directory;
		}

		return Path.Combine(folder, shape.FolderName);
	}

	private static ImageSlotFiles Fixed(Project project, ImageSlot slot, string file)
		=> new(project, slot) { FixedFile = file, PictureFile = File.Exists(file) ? file : null };

	private static ImageSlotFiles ResolveJson(Project project, ImageSlot slot, GameflowJsonPathLocator locator)
	{
		string engineRoot = project.EngineRoot;
		GameflowLayout? layout = locator.Layouts.FirstOrDefault(candidate => File.Exists(Join(engineRoot, candidate.GameflowFile)));
		string? scriptFile = layout is null ? null : Join(engineRoot, layout.GameflowFile);

		// A project of an older release names its game flow file differently (<c>cfg/TR1X_gameflow.json5</c>): the main script of the project is the one.
		if (layout is null && locator.Layouts.Count > 0 && project.FindMainScript() is { } main && FolderPaths.IsSameOrInside(main, engineRoot))
		{
			layout = locator.Layouts[0];
			scriptFile = main;
		}

		if (layout is null || scriptFile is null)
			return new ImageSlotFiles(project, slot) { Layout = locator.Layouts.Count > 0 ? locator.Layouts[0] : null };

		string text = ReadText(scriptFile);
		ScriptReference? reference = ScriptReferenceReader.Find(text, locator);
		string? picture = reference is null ? null : FindTrxPicture(engineRoot, layout.SearchFolders, reference.Value);

		return new ImageSlotFiles(project, slot) { ScriptFile = scriptFile, ScriptText = text, Reference = reference, Layout = layout, PictureFile = picture };
	}

	private static ImageSlotFiles ResolveLua(Project project, ImageSlot slot, string scriptName, ScriptReferenceLocator locator)
	{
		string scriptFile = Join(project.ScriptDirectory, scriptName);

		if (!File.Exists(scriptFile))
			return new ImageSlotFiles(project, slot);

		string text = ReadText(scriptFile);
		ScriptReference? reference = ScriptReferenceReader.Find(text, locator);
		string? picture = reference is null ? null : JoinInside(project.EngineRoot, reference.Value);

		return new ImageSlotFiles(project, slot) { ScriptFile = scriptFile, ScriptText = text, Reference = reference, PictureFile = picture is not null && File.Exists(picture) ? picture : null };
	}

	// The game looks in the folders in turn, and in each for the exact name first and then for the same name with another extension.
	private static string? FindTrxPicture(string engineRoot, IReadOnlyList<string> searchFolders, string name)
	{
		foreach (string searchFolder in searchFolders)
		{
			string folder = Join(engineRoot, searchFolder);

			if (JoinInside(folder, name) is not { } exact)
				continue;

			if (File.Exists(exact))
				return exact;

			string stem = Path.Combine(Path.GetDirectoryName(exact) ?? folder, Path.GetFileNameWithoutExtension(exact));

			foreach (string extension in s_trxExtensions)
			{
				if (File.Exists(stem + extension))
					return stem + extension;
			}
		}

		return null;
	}

	private static string ReadText(string file)
		=> File.ReadAllText(file);
}
