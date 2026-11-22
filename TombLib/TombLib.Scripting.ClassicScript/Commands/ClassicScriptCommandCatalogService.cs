using System.Collections.Generic;
using TombLib.Scripting.ClassicScript.ReferenceData;

namespace TombLib.Scripting.ClassicScript.Commands;

/// <summary>
/// Serves the section names and the command names of ClassicScript from the reference data of NG_Scripter.NET.
/// </summary>
/// <remarks>
/// A command is old when the reference lists it as a classic command (or as a topic of the classic help) and new otherwise, as a
/// directive or an NG command; a command that the reference does not know counts as new, as it always did.
/// </remarks>
public sealed class ClassicScriptCommandCatalogService
{
	private readonly ClassicScriptReferenceSource _source;

	/// <summary>
	/// Initializes a new instance of the <see cref="ClassicScriptCommandCatalogService"/> class over the default reference source.
	/// </summary>
	public ClassicScriptCommandCatalogService()
		: this(ClassicScriptReferenceSource.Default)
	{ }

	/// <summary>
	/// Initializes a new instance of the <see cref="ClassicScriptCommandCatalogService"/> class.
	/// </summary>
	/// <param name="source">The reference source of the binding.</param>
	public ClassicScriptCommandCatalogService(ClassicScriptReferenceSource source)
		=> _source = source;

	/// <summary>
	/// Gets the known section names.
	/// </summary>
	public IReadOnlyList<string> Sections => Snapshot.Sections;

	/// <summary>
	/// Gets the names of commands classified as new: the directives, then the NG commands.
	/// </summary>
	public IReadOnlyList<string> NewCommands => Snapshot.NewCommands;

	/// <summary>
	/// Gets the names of commands classified as old: the classic commands.
	/// </summary>
	public IReadOnlyList<string> OldCommands => Snapshot.OldCommands;

	private ClassicScriptCommandSnapshot Snapshot => ClassicScriptCommandSnapshot.For(_source.Reference);

	/// <summary>
	/// Returns whether the given command is classified as old.
	/// </summary>
	/// <param name="command">The command name, without the equals sign.</param>
	/// <returns><see langword="true"/> when the reference lists the command as a classic one.</returns>
	public bool IsOldCommand(string command)
		=> Snapshot.OldCommandNames.Contains(command);

	/// <summary>
	/// Returns whether the given command is classified as new.
	/// </summary>
	/// <param name="command">The command name, without the equals sign.</param>
	/// <returns><see langword="true"/> unless the reference lists the command as a classic one.</returns>
	public bool IsNewCommand(string command)
		=> !IsOldCommand(command);
}
