namespace TombIDE.ScriptingStudio.Icons;

/// <summary>
/// The vector icons that the studio draws itself, in the colours of the palette: the severities of a problem and the kinds of a symbol.
/// </summary>
internal enum StudioIcon
{
	/// <summary>An error.</summary>
	Error,

	/// <summary>A warning.</summary>
	Warning,

	/// <summary>An information message.</summary>
	Information,

	/// <summary>A hint.</summary>
	Hint,

	/// <summary>A function, a method or a constructor.</summary>
	Callable,

	/// <summary>A variable, a field, a property or an event.</summary>
	Variable,

	/// <summary>A constant or a member of an enumeration.</summary>
	Constant,

	/// <summary>A class, a struct, an interface or an enumeration.</summary>
	Type,

	/// <summary>A module, a namespace, a package or a file.</summary>
	Module,

	/// <summary>A keyword or an operator.</summary>
	Keyword,

	/// <summary>A snippet.</summary>
	Snippet,

	/// <summary>A plain text, a unit or anything else.</summary>
	Text,

	/// <summary>A file, for the header of a group of results.</summary>
	File
}
