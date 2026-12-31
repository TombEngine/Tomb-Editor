using System;

namespace TombIDE.Core.Engines;

/// <summary>
/// Where the installed version of an engine is read from.
/// </summary>
public sealed record VersionSource
{
	/// <summary>The file that carries the version resource, in the engine folder; <see langword="null"/> for the engine executable.</summary>
	public string? FileName { get; init; }

	/// <summary>The version resource field that holds the version.</summary>
	public VersionField Field { get; init; } = VersionField.ProductVersion;

	/// <summary>How the text of the field is turned into a version.</summary>
	public VersionFormat Format { get; init; } = VersionFormat.Plain;

	/// <summary>For <see cref="VersionFormat.Trx"/>: the prefix of the versions of older releases, or <see langword="null"/> when they have none.</summary>
	public string? LegacyPrefix { get; init; }

	/// <summary>A version that is not read from a file, for an engine that has none; otherwise <see langword="null"/>.</summary>
	public Version? Constant { get; init; }
}

/// <summary>
/// A field of the version resource of a file.
/// </summary>
public enum VersionField
{
	/// <summary>The file version.</summary>
	FileVersion,

	/// <summary>The product version.</summary>
	ProductVersion
}

/// <summary>
/// How a version resource text is read.
/// </summary>
public enum VersionFormat
{
	/// <summary>The text is a version.</summary>
	Plain,

	/// <summary>The text is a version with spaces and commas as separators (<c>1, 3, 0, 5</c>).</summary>
	SeparatorsNormalized,

	/// <summary>The text has the prefix of the current releases (<c>TRX </c>), and the older releases are mapped to a <c>0.x</c> version (see <see cref="TrxVersionParser"/>).</summary>
	Trx
}
