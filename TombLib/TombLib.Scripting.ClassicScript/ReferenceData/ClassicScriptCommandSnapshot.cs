using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using TombLib.Scripting.ClassicScript.Syntaxes;
using TRNGScriptCompiler.LanguageService;

namespace TombLib.Scripting.ClassicScript.ReferenceData;

/// <summary>
/// The command data of a <see cref="ClassicScriptReference"/> in the shape the regex providers read: names for the completion and the
/// highlighting, and the syntax lines the signature help, the hover and the diagnostics parse.
/// </summary>
/// <remarks>
/// The syntax text is written as the WinForms studio wrote it, <c>[Section] Command= arguments</c>, with <c>[Any]</c> for a directive
/// that has no section, because the providers read the section and the arguments from that text.
/// </remarks>
internal sealed class ClassicScriptCommandSnapshot
{
	private const string AnySection = "Any";
	private const string CustomizeCommand = "Customize";
	private const string ParametersCommand = "Parameters";
	private const string SubcommandSection = "Level";

	// The command list of the dataset is shared by every reference that reads it, so the snapshot of one list serves them all.
	private static readonly ConditionalWeakTable<IReadOnlyList<ReferenceCommand>, ClassicScriptCommandSnapshot> s_snapshots = new();

	private ClassicScriptCommandSnapshot(ClassicScriptReference reference)
	{
		Sections = [.. reference.Sections.Select(section => section.Name)];

		// A classic command is an old command; a directive and an NG command are a new one, directives first. The topics of the classic help
		// (Unknown, which describes commands of unclear use) are no command, so they are left out of both lists and stay in the Reference
		// Browser (Phase 2 adapters review #12).
		OldCommands = [.. reference.Commands.Where(command => command.Kind == ReferenceCommandKind.Classic).Select(command => command.Name)];

		ReferenceCommand[] newCommands =
		[
			.. reference.Commands.Where(command => command.Kind == ReferenceCommandKind.Directive),
			.. reference.Commands.Where(command => command.Kind == ReferenceCommandKind.Ng)
		];

		NewCommands = [.. newCommands.Select(command => command.Name)];
		OldCommandNames = new HashSet<string>(OldCommands, StringComparer.OrdinalIgnoreCase);

		ReferenceCommand[] oldCommands = [.. reference.Commands.Where(command => command.Kind == ReferenceCommandKind.Classic)];

		Definitions = [.. oldCommands.Concat(newCommands).SelectMany(CreateDefinitions)];
		DefinitionsByKey = ToLookup(Definitions);
		CustomizeByKey = ToLookup(CreateSubcommandDefinitions(reference, CustomizeCommand));
		ParametersByKey = ToLookup(CreateSubcommandDefinitions(reference, ParametersCommand));
	}

	/// <summary>
	/// Gets the section names.
	/// </summary>
	public IReadOnlyList<string> Sections { get; }

	/// <summary>
	/// Gets the names of the classic commands.
	/// </summary>
	public IReadOnlyList<string> OldCommands { get; }

	/// <summary>
	/// Gets the names of the directives, then those of the NG commands.
	/// </summary>
	public IReadOnlyList<string> NewCommands { get; }

	/// <summary>
	/// Gets the names of <see cref="OldCommands"/> for a lookup that ignores the case.
	/// </summary>
	public ISet<string> OldCommandNames { get; }

	/// <summary>
	/// Gets the syntax definitions of the classic commands, then those of the directives and the NG commands.
	/// </summary>
	public IReadOnlyList<ClassicScriptSyntaxDefinition> Definitions { get; }

	/// <summary>
	/// Gets <see cref="Definitions"/> by key (the command name, or the command name and the section for a command that has several).
	/// </summary>
	public IReadOnlyDictionary<string, ClassicScriptSyntaxDefinition> DefinitionsByKey { get; }

	/// <summary>
	/// Gets the syntax definitions of the <c>Customize=</c> types by name.
	/// </summary>
	public IReadOnlyDictionary<string, ClassicScriptSyntaxDefinition> CustomizeByKey { get; }

	/// <summary>
	/// Gets the syntax definitions of the <c>Parameters=</c> types by name.
	/// </summary>
	public IReadOnlyDictionary<string, ClassicScriptSyntaxDefinition> ParametersByKey { get; }

	/// <summary>
	/// Gets the snapshot of a reference.
	/// </summary>
	/// <param name="reference">The reference.</param>
	/// <returns>The snapshot, which is built once for each command list.</returns>
	public static ClassicScriptCommandSnapshot For(ClassicScriptReference reference)
		=> s_snapshots.GetValue(reference.Commands, _ => new ClassicScriptCommandSnapshot(reference));

	private static IEnumerable<ClassicScriptSyntaxDefinition> CreateDefinitions(ReferenceCommand command)
	{
		foreach (ReferenceSyntax syntax in command.Syntaxes)
		{
			string key = command.Syntaxes.Count > 1 ? command.Name + GetSectionSuffix(syntax.Section) : command.Name;

			yield return CreateDefinition(key, FormatSyntax(syntax));
		}
	}

	private static IEnumerable<ClassicScriptSyntaxDefinition> CreateSubcommandDefinitions(ClassicScriptReference reference, string commandName)
	{
		if (!reference.TryGetCommand(commandName, out ReferenceCommand? command))
			return [];

		return command.Subcommands.Select(subcommand => CreateDefinition(subcommand.Name, $"[{SubcommandSection}] {subcommand.Text}"));
	}

	private static string FormatSyntax(ReferenceSyntax syntax)
		=> $"[{syntax.Section ?? AnySection}] {syntax.Text}";

	// A command that has a syntax for each of several sections (Level=, Cut= and FMV=) gets one key for each of them.
	private static string GetSectionSuffix(string? section) => section switch
	{
		"PCExtensions" => "PC",
		"PSXExtensions" => "PSX",
		_ => section ?? string.Empty
	};

	private static ClassicScriptSyntaxDefinition CreateDefinition(string key, string syntaxText)
		=> new(key, syntaxText, GetApplicableSection(syntaxText), GetArgumentCount(syntaxText), ContainsArrayArgument(syntaxText));

	private static bool ContainsArrayArgument(string syntaxText)
		=> syntaxText.Contains("ARRAY", StringComparison.OrdinalIgnoreCase);

	private static string GetApplicableSection(string syntaxText)
	{
		int sectionStart = syntaxText.IndexOf('[');
		int sectionEnd = syntaxText.IndexOf(']');

		if (sectionStart < 0 || sectionEnd <= sectionStart)
			return string.Empty;

		return syntaxText.Substring(sectionStart + 1, sectionEnd - sectionStart - 1).Trim();
	}

	private static int GetArgumentCount(string syntaxText)
	{
		int sectionEnd = syntaxText.IndexOf(']');
		string argumentsText = sectionEnd >= 0 ? syntaxText[(sectionEnd + 1)..].Trim() : syntaxText.Trim();

		return string.IsNullOrWhiteSpace(argumentsText) ? 0 : argumentsText.Split(',').Length;
	}

	private static Dictionary<string, ClassicScriptSyntaxDefinition> ToLookup(IEnumerable<ClassicScriptSyntaxDefinition> definitions)
		=> definitions.ToDictionary(definition => definition.Key, StringComparer.OrdinalIgnoreCase);
}
