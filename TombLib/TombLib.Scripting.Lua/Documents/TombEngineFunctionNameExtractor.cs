using Nickelony.CodeKit.Text;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using TombLib.Scripting.Lua.Parsing;

namespace TombLib.Scripting.Lua.Documents;

/// <summary>
/// Lists the level functions (<c>LevelFuncs.Name</c>) that a Tomb Engine level script declares, in the script and in the files it
/// includes with <c>require</c>. A level can call these functions from its event sets and trigger nodes.
/// </summary>
/// <remarks>
/// <para>
/// The extractor reads snapshots through a delegate, so open buffers and files on disk are handled alike and nothing depends on WPF or on
/// which documents are open. A line that is a comment, or sits inside a long comment or long string, declares nothing.
/// </para>
/// <para>
/// A name is listed once, in order of appearance, and an included file is read at the line of its <c>require</c>. The engine callbacks
/// (<see cref="CallbackNames"/>) and the names that start with <c>__</c> are internal and are not listed. A file that is missing or cannot be
/// read contributes nothing; a file is read once, so circular includes end.
/// </para>
/// </remarks>
public sealed partial class TombEngineFunctionNameExtractor
{
	private const string ReservedPrefix = "__";

	// A declaration is either "LevelFuncs.Name = ..." or "function LevelFuncs.Name(...)". A name may be dotted ("Engine.Node.Name").
	[GeneratedRegex(@"^(?:function\s+LevelFuncs\.(?<name>[A-Za-z_][A-Za-z0-9_.]*)\s*\(|LevelFuncs\.(?<name>[A-Za-z_][A-Za-z0-9_.]*)\s*=(?!=))", RegexOptions.Compiled)]
	private static partial Regex GetDeclarationRegex();

	[GeneratedRegex(@"\brequire\s*\(?\s*(?<quote>[""'])(?<module>[^""']+)\k<quote>", RegexOptions.Compiled)]
	private static partial Regex GetRequireRegex();

	private static readonly Regex s_declarationRegex = GetDeclarationRegex();
	private static readonly Regex s_requireRegex = GetRequireRegex();

	/// <summary>
	/// Gets the names of the callbacks that the engine calls by name; they are declared as level functions but are not meant to be chosen.
	/// </summary>
	public static IReadOnlyList<string> CallbackNames { get; } =
	[
		"OnStart", "OnEnd", "OnLoad", "OnSave", "OnControlPhase", "OnLoop", "OnUseItem", "OnPickup", "OnVehicleEnter", "OnVehicleLeave", "OnFreeze"
	];

	private static readonly HashSet<string> s_callbackNames = [.. CallbackNames];

	/// <summary>
	/// Lists the level functions that a script and the files it includes declare.
	/// </summary>
	/// <param name="scriptPath">The path of the level script.</param>
	/// <param name="readFile">Reads the text of a file by its full path, or returns <see langword="null"/> when it does not exist.</param>
	/// <returns>The function names, without the <c>LevelFuncs.</c> prefix, in order of appearance.</returns>
	public IReadOnlyList<string> GetFunctionNames(string scriptPath, Func<string, ITextSnapshot?> readFile)
	{
		var names = new List<string>();

		Collect(Path.GetFullPath(scriptPath), readFile, names, new HashSet<string>(StringComparer.OrdinalIgnoreCase));

		return names;
	}

	/// <summary>
	/// Lists the level functions that a script and the files it includes declare, reading the files from disk.
	/// </summary>
	/// <param name="scriptPath">The path of the level script.</param>
	/// <returns>The function names, without the <c>LevelFuncs.</c> prefix, in order of appearance.</returns>
	public IReadOnlyList<string> GetFunctionNames(string scriptPath)
		=> GetFunctionNames(scriptPath, ReadFromDisk);

	private static ITextSnapshot? ReadFromDisk(string path)
	{
		try
		{
			return File.Exists(path) ? new StringTextSnapshot(File.ReadAllText(path)) : null;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			return null;
		}
	}

	private static void Collect(string path, Func<string, ITextSnapshot?> readFile, List<string> names, HashSet<string> visitedFiles)
	{
		if (!visitedFiles.Add(path) || readFile(path) is not { } document)
			return;

		LuaLineParserState parserState = default;

		foreach (ITextLine line in document.Lines)
		{
			string lineText = document.GetText(line.Offset, line.Length);
			bool insideLongBlockAtLineStart = parserState.Kind != LuaLineParserStateKind.None;

			LuaLineParser.IsInsideCommentOrString(lineText, parserState, out parserState);

			if (insideLongBlockAtLineStart)
				continue;

			string code = LuaLineParser.StripLineComment(lineText).Trim();

			if (s_declarationRegex.Match(code) is { Success: true } declaration)
				AddName(declaration.Groups["name"].Value, names);
			else if (s_requireRegex.Match(code) is { Success: true } include)
				Collect(ResolveModulePath(path, include.Groups["module"].Value), readFile, names, visitedFiles);
		}
	}

	private static void AddName(string name, List<string> names)
	{
		if (name.StartsWith(ReservedPrefix, StringComparison.Ordinal) || s_callbackNames.Contains(name) || names.Contains(name))
			return;

		names.Add(name);
	}

	// A module name is a dotted path below the folder of the including file.
	private static string ResolveModulePath(string includingFile, string module)
		=> Path.GetFullPath(Path.Combine(Path.GetDirectoryName(includingFile) ?? string.Empty, module.Trim().Replace('.', '/') + ".lua"));
}
