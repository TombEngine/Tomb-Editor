using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.MessageBox;
using Nickelony.Toolkit.TextFiles;
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Languages;
using TombLib.Scripting;
using TombLib.Scripting.IrisScript;
using TombLib.Scripting.Lua;
using TombLib.Scripting.Profiles;
using TombLib.Workbench.Dialogs;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// Creates a new file of the project (File > New File, Ctrl+N): asks for a name, writes the file with a header comment, and opens it (plan T47f,
/// parity inventory 6).
/// </summary>
/// <remarks>
/// <para>
/// The file is created in the folder of the active tab when that lies in the script folder, else in the script folder itself. The name carries its
/// extension; the prompt starts with <c>untitled</c> and the extension of the first language of the engine profile (<c>.txt</c> for TR4, TRNG, TR2 and
/// TR3, <c>.lua</c> for TombEngine, <c>.json5</c> for TRX). The prompt refuses an empty name, an illegal character, a name that leaves the folder and a
/// name that exists already, as WinForms did ("A file with the same name already exists in that directory.").
/// </para>
/// <para>
/// The file is written at once with the comment <c>FILE: &lt;path below the script folder&gt;</c> in the comment style of its language, in the format of a new
/// file (<see cref="NewFileFormatPolicy"/>: Windows-1252 for a game script); a path with a character that format cannot store leaves the file empty. The
/// explorer of phase 7 offers its own dialog with a folder tree and calls the same creation.
/// </para>
/// </remarks>
internal sealed class NewFileService(
	DocumentSession documents,
	ScriptWorkspace workspace,
	LanguageBindingRegistry bindings,
	NewFileFormatPolicy formats,
	IMessageBoxService messages,
	ILocalizationService localization,
	ILogger<NewFileService> logger)
{
	/// <summary>
	/// Gets the name the prompt starts with: <c>untitled</c> and the extension of the first language of the engine profile.
	/// </summary>
	public string DefaultName
		=> "untitled" + ExtensionOfProfile();

	/// <summary>
	/// Asks for a name and creates the file.
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the question.</param>
	/// <returns>The tab of the new file, or <see langword="null"/> when the user cancelled or the file could not be created (the reason is shown or logged).</returns>
	public async Task<EditorTab?> CreateAsync(CancellationToken cancellationToken = default)
	{
		string folder = FolderForNewFile();

		MessageBoxPromptResult answer = await messages
			.PromptAsync(
				localization["~TombIDE.Files.NewFilePrompt"],
				localization["~TombIDE.Files.NewFileCaption"],
				new MessageBoxPromptOptions { InitialValue = DefaultName, Validate = name => Validate(folder, name) },
				MessageBoxIcon.Question,
				cancellationToken)
			.ConfigureAwait(true);

		if (answer.Outcome != MessageBoxOutcome.OK || answer.Text is not { } name)
			return null;

		name = name.Trim();

		if (Validate(folder, name) is { } reason)
		{
			await messages.ShowErrorAsync(reason, localization["~TombIDE.Files.NewFileCaption"], cancellationToken).ConfigureAwait(true);

			return null;
		}

		return await CreateAsync(Path.Combine(folder, name), cancellationToken).ConfigureAwait(true);
	}

	/// <summary>
	/// Creates a file and opens it.
	/// </summary>
	/// <param name="path">The full path of the new file, which must not exist.</param>
	/// <param name="cancellationToken">A token that cancels the open.</param>
	/// <returns>The tab, or <see langword="null"/> when the file could not be created.</returns>
	public async Task<EditorTab?> CreateAsync(string path, CancellationToken cancellationToken = default)
	{
		if (Path.GetDirectoryName(path) is not { } folder)
		{
			logger.LogWarning("The file {Path} has no folder to be created in.", path);

			return null;
		}

		try
		{
			_ = Directory.CreateDirectory(folder);

			await using (FileStream stream = new(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
			{
				byte[] header = EncodeHeader(path);

				await stream.WriteAsync(header, cancellationToken).ConfigureAwait(true);
			}
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			logger.LogWarning(exception, "The file {Path} could not be created.", path);

			await messages
				.ShowErrorAsync(localization.Format("~TombIDE.Files.NewFileFailedPrompt", Path.GetFileName(path), exception.Message), localization["~TombIDE.Files.NewFileCaption"], cancellationToken)
				.ConfigureAwait(true);

			return null;
		}

		return await documents.OpenAsync(path, cancellationToken: cancellationToken).ConfigureAwait(true);
	}

	/// <summary>
	/// Writes the header comment into a file that the explorer just created empty, so a file made there reads as one made by File > New File (parity recheck P11).
	/// </summary>
	/// <param name="path">The full path of the new, empty file.</param>
	/// <returns><see langword="true"/> when the header was written; <see langword="false"/> for a file that is not empty, that no language of the profile owns, or that could not be written (logged).</returns>
	public bool TryWriteHeader(string path)
	{
		try
		{
			if (!File.Exists(path) || new FileInfo(path).Length > 0 || new ScriptEngineProfileMatcher(workspace.Profile, workspace.ScriptFolder).FindBinding(path) is null)
				return false;

			File.WriteAllBytes(path, EncodeHeader(path));

			return true;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			logger.LogWarning(exception, "The header of the new file {Path} could not be written, so it stays empty.", path);

			return false;
		}
	}

	/// <summary>
	/// Tells whether a file holds nothing but the header that <see cref="TryWriteHeader"/> writes, so it is as good as empty: the undo of its creation may remove it.
	/// </summary>
	/// <param name="path">The full path of the file.</param>
	/// <returns><see langword="true"/> when the whole content of the file is its header.</returns>
	public bool IsHeaderOnly(string path)
	{
		try
		{
			byte[] header = EncodeHeader(path);

			return File.Exists(path) && new FileInfo(path).Length == header.Length && File.ReadAllBytes(path).AsSpan().SequenceEqual(header);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			return false;
		}
	}

	private string? Validate(string folder, string text)
	{
		string name = text.Trim();

		if (name.Length == 0 || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name is "." or "..")
			return localization["~TombIDE.Files.InvalidName"];

		return File.Exists(Path.Combine(folder, name)) || Directory.Exists(Path.Combine(folder, name)) ? localization["~TombIDE.Files.NameExists"] : null;
	}

	// The folder of the active file when it lies in the script folder, else the script folder.
	private string FolderForNewFile()
	{
		string scriptFolder = Path.GetFullPath(workspace.ScriptFolder);

		if (documents.Layout.ActiveTab?.DocumentUri.LocalPath is { } active && Path.GetDirectoryName(active) is { } directory)
		{
			string relative = Path.GetRelativePath(scriptFolder, directory);

			// Not in a folder that the profile leaves out (the Engine folder of a TombEngine project): the file goes to the script folder, as the dialog of WinForms offered no such folder.
			if (!relative.StartsWith("..", StringComparison.Ordinal) && !Path.IsPathRooted(relative) && !bindings.Matcher.IsFolderExcluded(directory))
				return directory;
		}

		return scriptFolder;
	}

	private string ExtensionOfProfile()
	{
		string? include = workspace.Profile.Languages.FirstOrDefault()?.Include.FirstOrDefault();

		return include is null ? ".txt" : Path.GetExtension(include) is { Length: > 0 } extension ? extension : ".txt";
	}

	private byte[] EncodeHeader(string path)
	{
		TextFileFormat format = formats.For(path);
		string relative = HeaderPathOf(path);
		string header = $"{CommentPrefixOf(path)} FILE: {relative}\r\n";

		try
		{
			return TextFileCodec.Encode(header, format.Encoding, format.HasBom);
		}
		catch (EncoderFallbackException)
		{
			// A path with a character the format cannot store: the file starts empty (but with its byte-order mark, if the format has one).
			return TextFileCodec.Encode(string.Empty, format.Encoding, format.HasBom);
		}
	}

	// WinForms wrote the path below the script root with the root cut off (`NewFilePath.Replace(RootDirectoryPath, string.Empty)`), which leaves the separator in front: \Sub\New.txt. A path
	// outside the script folder has no such form, so it is written relative to the project.
	private string HeaderPathOf(string path)
	{
		string relative = Path.GetRelativePath(workspace.ScriptFolder, path).Replace('/', '\\');

		return relative == ".." || relative.StartsWith("..\\", StringComparison.Ordinal) || Path.IsPathRooted(relative)
			? Path.GetRelativePath(workspace.ProjectRoot, path).Replace('/', '\\')
			: "\\" + relative;
	}

	private string CommentPrefixOf(string path)
	{
		LanguageBinding? binding = new ScriptEngineProfileMatcher(workspace.Profile, workspace.ScriptFolder).FindBinding(path);

		if (binding?.Language == IrisScriptIds.Language)
			return ";";

		// GameFlow and TRX use C style line comments; Lua has its own.
		return binding?.Language == LuaIds.Language ? "--" : "//";
	}
}
