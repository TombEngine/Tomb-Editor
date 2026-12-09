using IrisScript.LanguageService;
using Nickelony.CodeKit.LanguageFeatures.Navigation;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TombLib.Scripting.IO;
using TombLib.Scripting.IrisScript.Features;

namespace TombLib.Scripting.IrisScript.Navigation;

/// <summary>
/// Finds where the item at an offset of an IrisScript document is defined, when the definition is a place in the files of the project: the file
/// of an <c>#INCLUDE</c>, the <c>#DEFINE</c> line of a name, the <c>[Level]</c> of a string of a language file (and the string of a level), the
/// script of a plugin and the line of a plugin constant in it.
/// </summary>
/// <remarks>
/// <para>
/// An item of the language itself, such as a command or a constant, has no place in the files of the project, so nothing is found for it; the application
/// shows what it knows of such an item (the Script Catalog). A name resolves as the compiler resolves it: a <c>#DEFINE</c> of the same file first,
/// then a constant of the language, then a constant of a plugin, so a plugin constant that a constant of the language shadows is the language's.
/// </para>
/// <para>
/// A level name is found as the compiler finds it: the text of the main language file (the first one) that equals the name, without regard to letter case,
/// and the first <c>Name=</c> of the script, includes read where they stand. A string of another language file stands for the string of the main file at the
/// same index among the classic strings (<c>[Strings]</c>, <c>[PSXStrings]</c>, <c>[PCStrings]</c> in that order).
/// </para>
/// <para>
/// The files of the project other than the document that asks are read straight from the open buffers or the disk and parsed for this call alone, so a
/// lookup never changes what the context caches.
/// </para>
/// </remarks>
internal sealed class IrisScriptSourceDefinitions(IrisScriptProjectContext context)
{
	private const string PluginCommand = "Plugin=";
	private const string LevelNameCommand = "Name=";
	private const string PluginScriptExtension = ".script";

	/// <summary>
	/// Finds the definition of the item at an offset.
	/// </summary>
	/// <param name="documentUri">The document.</param>
	/// <param name="text">The text of the document.</param>
	/// <param name="offset">The offset of the item, which is the end of a word that ends there.</param>
	/// <returns>The place of the definition, or <see langword="null"/> when the item is none of the kinds above or its place is not in the project.</returns>
	/// <remarks>
	/// It reads the files of the project, so call it on a pool thread.
	/// </remarks>
	public DefinitionLocation? Find(DocumentUri documentUri, string text, int offset)
	{
		if (documentUri.LocalPath is not { } path || context.GetDocument(documentUri, text) is not { } parsed || FindLine(parsed, offset) is not { } line)
			return null;

		return line.Kind switch
		{
			SyntaxLineKind.Include => FindIncludedFile(parsed, path, offset),
			SyntaxLineKind.Text => FindLevelOfString(parsed, path, line),
			_ => FindOnCommandLine(parsed, line, offset) ?? FindName(parsed, offset)
		};
	}

	private static SyntaxLine? FindLine(IrisScriptParsedDocument parsed, int offset)
		=> parsed.Document.Lines.FirstOrDefault(line => parsed.GetRange(line.Range).Touches(offset));

	private DefinitionLocation? FindIncludedFile(IrisScriptParsedDocument parsed, string path, int offset)
	{
		foreach (IrisScriptDocumentLink link in context.GetLinks(parsed, path))
		{
			if (link.TargetExists && parsed.GetRange(link.Range).Touches(offset))
				return AtStartOf(DocumentUri.FromLocalPath(link.TargetPath));
		}

		return null;
	}

	// The text of a language file that names a level is the name of the level in a script of the project.
	private DefinitionLocation? FindLevelOfString(IrisScriptParsedDocument parsed, string path, SyntaxLine line)
	{
		if (parsed.Kind != IrisScriptDocumentKind.Language)
			return null;

		int index = ClassicStrings(parsed).ToList().IndexOf(line);

		if (index < 0)
			return null;

		IrisScriptProjectFiles files = context.GetFiles();
		string name = TextOf(line);

		// A string of a language other than the main one stands for the string of the main file at the same index.
		if (files.LanguageFiles.ToList().FindIndex(language => IsSamePath(language, path)) > 0)
		{
			if (ReadDocument(files.LanguageFiles[0], IrisScriptDocumentKind.Language) is not { } main)
				return null;

			IReadOnlyList<SyntaxLine> mainStrings = ClassicStrings(main);

			if (index >= mainStrings.Count)
				return null;

			name = TextOf(mainStrings[index]);
		}

		if (name.Length == 0)
			return null;

		foreach ((string scriptPath, IrisScriptParsedDocument script, SyntaxLine candidate) in ScriptLines(files))
		{
			if (IsLevelName(script, candidate) && string.Equals(candidate.Arguments[0].Text, name, StringComparison.OrdinalIgnoreCase))
				return new DefinitionLocation(ToRange(candidate.Arguments[0].Range), DocumentUri.FromLocalPath(scriptPath));
		}

		return null;
	}

	// The name of a level is a text that the main language file holds, and the plugin of a Plugin= line is a script of the plugin folder.
	private DefinitionLocation? FindOnCommandLine(IrisScriptParsedDocument parsed, SyntaxLine line, int offset)
	{
		if (line.Kind != SyntaxLineKind.Command)
			return null;

		if (line.Name.Equals(PluginCommand, StringComparison.OrdinalIgnoreCase) && line.Arguments.Count > 1 && parsed.GetRange(line.Arguments[1].Range).Touches(offset))
			return FindPluginScript(line.Arguments[1].Text) is { } script ? AtStartOf(DocumentUri.FromLocalPath(script)) : null;

		if (IsLevelName(parsed, line) && parsed.GetRange(line.Arguments[0].Range).Touches(offset))
			return FindStringOfLevel(line.Arguments[0].Text);

		return null;
	}

	private DefinitionLocation? FindStringOfLevel(string name)
	{
		if (name.Length == 0 || context.GetFiles().LanguageFiles.FirstOrDefault() is not { } mainPath || ReadDocument(mainPath, IrisScriptDocumentKind.Language) is not { } main)
			return null;

		SyntaxLine? found = ClassicStrings(main).FirstOrDefault(candidate => string.Equals(TextOf(candidate), name, StringComparison.OrdinalIgnoreCase));

		return found is null ? null : new DefinitionLocation(ToRange(found.Arguments[0].Range), DocumentUri.FromLocalPath(mainPath));
	}

	// A name in an expression: a #DEFINE of the same file, then a constant of the language (which the catalog shows), then a constant of a plugin script.
	private DefinitionLocation? FindName(IrisScriptParsedDocument parsed, int offset)
	{
		foreach (SyntaxToken token in parsed.Document.Tokens)
		{
			if (token.Kind != SyntaxTokenKind.Name)
				continue;

			TextRange range = parsed.GetRange(token.Range);

			if (!range.Touches(offset))
				continue;

			string name = parsed.Text.Substring(range.Offset, range.Length);

			if (FindDefine(parsed, name) is { } define)
				return define;

			return IsConstantOfLanguage(name) ? null : FindPluginConstant(name);
		}

		return null;
	}

	private static DefinitionLocation? FindDefine(IrisScriptParsedDocument parsed, string name)
	{
		SyntaxLine? define = parsed.Document.Defines.FirstOrDefault(
			line => line.Arguments.Count > 0 && !line.Arguments[0].Text.StartsWith('@') && line.Arguments[0].Text.Equals(name, StringComparison.OrdinalIgnoreCase));

		return define is null ? null : new DefinitionLocation(ToRange(define.Arguments[0].Range));
	}

	private bool IsConstantOfLanguage(string name)
		=> context.Reference.Reference.Constants.Any(constant => constant.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

	private DefinitionLocation? FindPluginConstant(string name)
	{
		ReferencePluginConstant? constant = context.Reference.Environment.PluginConstants.FirstOrDefault(
			candidate => candidate.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

		if (constant is null || FindPluginScript(constant.Plugin) is not { } script)
			return null;

		string[] lines = ReadLines(script);

		for (int i = 0; i < lines.Length; i++)
		{
			string line = lines[i];
			int start = line.Length - line.TrimStart().Length;

			if (line.AsSpan(start).StartsWith(constant.Name, StringComparison.OrdinalIgnoreCase) && line.AsSpan(start + constant.Name.Length).TrimStart() is [':', ..])
			{
				var range = new TextPositionRange(new TextPosition(i, start), new TextPosition(i, start + constant.Name.Length));

				return new DefinitionLocation(range, DocumentUri.FromLocalPath(script));
			}
		}

		return AtStartOf(DocumentUri.FromLocalPath(script));
	}

	// The compiler reads the scripts at the top of the plugin folder first, and those of its immediate subfolders after them, in the order of their names.
	private string? FindPluginScript(string pluginName)
	{
		string directory = context.PluginDirectory;

		if (string.IsNullOrWhiteSpace(pluginName) || string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
			return null;

		string fileName = pluginName.Trim() + PluginScriptExtension;

		try
		{
			string top = Path.Combine(directory, fileName);

			if (File.Exists(top))
				return top;

			return Directory.EnumerateDirectories(directory)
				.Order(StringComparer.OrdinalIgnoreCase)
				.Select(folder => Path.Combine(folder, fileName))
				.FirstOrDefault(File.Exists);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
		{
			// A folder that cannot be listed has no plugin script to go to.
			return null;
		}
	}

	// The lines of the script and of the files it includes, in the order the compiler reads them: an include is read where it stands.
	private IEnumerable<(string Path, IrisScriptParsedDocument Parsed, SyntaxLine Line)> ScriptLines(IrisScriptProjectFiles files)
		=> files.ScriptFile.Length == 0 ? [] : WalkScript(files.ScriptFile, files, new HashSet<string>(StringComparer.OrdinalIgnoreCase));

	private IEnumerable<(string Path, IrisScriptParsedDocument Parsed, SyntaxLine Line)> WalkScript(string path, IrisScriptProjectFiles files, HashSet<string> visited)
	{
		if (!visited.Add(path) || ReadDocument(path, IrisScriptDocumentKind.Script) is not { } parsed)
			yield break;

		foreach (SyntaxLine line in parsed.Document.Lines)
		{
			yield return (path, parsed, line);

			if (line.Kind != SyntaxLineKind.Include)
				continue;

			IrisScriptInclude? include = files.Includes.FirstOrDefault(
				candidate => candidate.TargetExists
					&& IsSamePath(candidate.IncludingFile, path)
					&& candidate.Range.Start.Line >= line.Range.Start.Line
					&& candidate.Range.Start.Line <= line.Range.End.Line);

			if (include is null)
				continue;

			foreach ((string Path, IrisScriptParsedDocument Parsed, SyntaxLine Line) inner in WalkScript(include.TargetPath, files, visited))
				yield return inner;
		}
	}

	// The text of an open document, else the file: parsed for this call as the kind that the project gives the file, and kept nowhere.
	private IrisScriptParsedDocument? ReadDocument(string path, IrisScriptDocumentKind kind)
	{
		string? text = context.Buffers.GetDocuments().FirstOrDefault(open => string.Equals(open.Uri.LocalPath, path, StringComparison.OrdinalIgnoreCase))?.Text;

		try
		{
			text ??= File.ReadAllText(path, ScriptEncodings.Windows1252);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			// A file that cannot be read has no lines to find a place in.
			return null;
		}

		return new IrisScriptParsedDocument(text, kind, IrisScriptDocument.Parse(text, kind));
	}

	private static string[] ReadLines(string path)
	{
		try
		{
			return File.ReadAllLines(path, ScriptEncodings.Windows1252);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			// A plugin script that cannot be read is opened at its top.
			return [];
		}
	}

	// The strings of a language file in the order of their indexes: the [Strings] lines, the [PSXStrings] lines and the [PCStrings] lines.
	private static IReadOnlyList<SyntaxLine> ClassicStrings(IrisScriptParsedDocument parsed)
	{
		return
		[
			.. parsed.Document.Lines
				.Where(line => line.Kind == SyntaxLineKind.Text && ClassicRank(parsed.Document.SectionOf(line)?.Kind) >= 0)
				.OrderBy(line => ClassicRank(parsed.Document.SectionOf(line)?.Kind)),
		];
	}

	private static int ClassicRank(ScriptSectionKind? kind) => kind switch
	{
		ScriptSectionKind.Strings => 0,
		ScriptSectionKind.PsxStrings => 1,
		ScriptSectionKind.PcStrings => 2,
		_ => -1
	};

	private static string TextOf(SyntaxLine line)
		=> line.Arguments.Count > 0 ? line.Arguments[^1].Text : string.Empty;

	private static bool IsSamePath(string first, string second)
		=> string.Equals(first, second, StringComparison.OrdinalIgnoreCase);

	private static bool IsLevelName(IrisScriptParsedDocument parsed, SyntaxLine line)
	{
		return line.Kind == SyntaxLineKind.Command
			&& line.Arguments.Count == 1
			&& line.Name.Equals(LevelNameCommand, StringComparison.OrdinalIgnoreCase)
			&& parsed.Document.SectionOf(line)?.Kind == ScriptSectionKind.Level;
	}

	private static DefinitionLocation AtStartOf(DocumentUri documentUri)
		=> new(new TextPositionRange(new TextPosition(0, 0), new TextPosition(0, 0)), documentUri);

	private static TextPositionRange ToRange(ScriptRange range)
		=> new(new TextPosition(range.Start.Line, range.Start.Character), new TextPosition(range.End.Line, range.End.Character));
}
