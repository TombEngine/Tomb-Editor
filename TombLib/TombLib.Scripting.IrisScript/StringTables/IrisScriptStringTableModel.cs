using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace TombLib.Scripting.IrisScript.StringTables;

/// <summary>
/// The parsed logical sections of an IrisScript string-table source.
/// </summary>
public sealed class IrisScriptStringTable
{
	/// <summary>
	/// Initializes a new instance of the <see cref="IrisScriptStringTable"/> class.
	/// </summary>
	/// <param name="sections">The sections in source order.</param>
	public IrisScriptStringTable(IEnumerable<IrisScriptStringTableSection> sections)
	{
		ArgumentNullException.ThrowIfNull(sections);
		Sections = new ReadOnlyCollection<IrisScriptStringTableSection>(sections.ToArray());
	}

	/// <summary>
	/// Gets the sections in source order.
	/// </summary>
	public IReadOnlyList<IrisScriptStringTableSection> Sections { get; }
}

/// <summary>
/// A parsed section in an IrisScript string table.
/// </summary>
public sealed class IrisScriptStringTableSection
{
	/// <summary>
	/// Initializes a new instance of the <see cref="IrisScriptStringTableSection"/> class.
	/// </summary>
	/// <param name="name">The section name without surrounding brackets.</param>
	/// <param name="isExtraNg"><see langword="true"/> when rows use the ExtraNG ID format.</param>
	/// <param name="rows">The rows in source order.</param>
	public IrisScriptStringTableSection(
		string name,
		bool isExtraNg,
		IEnumerable<IrisScriptStringTableRow> rows)
	{
		ArgumentNullException.ThrowIfNull(name);
		ArgumentNullException.ThrowIfNull(rows);

		if (string.IsNullOrWhiteSpace(name))
			throw new ArgumentException("A section name is required.", nameof(name));

		Name = name;
		IsExtraNg = isExtraNg;
		Rows = new ReadOnlyCollection<IrisScriptStringTableRow>(rows.ToArray());
	}

	/// <summary>
	/// Gets the section name without surrounding brackets.
	/// </summary>
	public string Name { get; }

	/// <summary>
	/// Gets a value indicating whether rows contain explicit ExtraNG IDs.
	/// </summary>
	public bool IsExtraNg { get; }

	/// <summary>
	/// Gets the rows in source order.
	/// </summary>
	public IReadOnlyList<IrisScriptStringTableRow> Rows { get; }
}

/// <summary>
/// A parsed string-table row.
/// </summary>
public sealed class IrisScriptStringTableRow
{
	/// <summary>
	/// Initializes a new instance of the <see cref="IrisScriptStringTableRow"/> class.
	/// </summary>
	/// <param name="id">The explicit ExtraNG ID, or <see langword="null"/> for a normal row.</param>
	/// <param name="value">The decoded row value.</param>
	public IrisScriptStringTableRow(int? id, string value)
	{
		ArgumentNullException.ThrowIfNull(value);

		Id = id;
		Value = value;
	}

	/// <summary>
	/// Gets the explicit ExtraNG ID, or <see langword="null"/> for a normal row.
	/// </summary>
	public int? Id { get; }

	/// <summary>
	/// Gets the decoded row value.
	/// </summary>
	public string Value { get; }
}

/// <summary>
/// Identifies the line ending emitted by the IrisScript string-table writer.
/// </summary>
public enum IrisScriptStringTableNewlineStyle
{
	/// <summary>
	/// Carriage return followed by line feed.
	/// </summary>
	CrLf,

	/// <summary>
	/// Line feed.
	/// </summary>
	Lf,

	/// <summary>
	/// Carriage return.
	/// </summary>
	Cr
}

/// <summary>
/// Supplies explicit newline behavior while parsing escaped embedded newlines.
/// </summary>
public sealed class IrisScriptStringTableParseOptions
{
	/// <summary>
	/// Initializes a new instance of the <see cref="IrisScriptStringTableParseOptions"/> class.
	/// </summary>
	/// <param name="parsedNewline">The newline represented by a <c>\n</c> token.</param>
	public IrisScriptStringTableParseOptions(string parsedNewline = "\n")
	{
		if (parsedNewline is not ("\r\n" or "\n" or "\r"))
			throw new ArgumentException("The parsed newline must be CRLF, LF, or CR.", nameof(parsedNewline));

		ParsedNewline = parsedNewline;
	}

	/// <summary>
	/// Gets the newline represented by a <c>\n</c> token in a row.
	/// </summary>
	public string ParsedNewline { get; }
}

/// <summary>
/// Identifies the explicit generated header metadata written before sections.
/// </summary>
public sealed class IrisScriptStringTableHeader
{
	/// <summary>
	/// Initializes a new instance of the <see cref="IrisScriptStringTableHeader"/> class.
	/// </summary>
	/// <param name="generatorName">The name written after <c>using</c>.</param>
	/// <param name="generatorVersion">The version written after the generator name.</param>
	public IrisScriptStringTableHeader(string generatorName, string generatorVersion)
	{
		ArgumentNullException.ThrowIfNull(generatorName);
		ArgumentNullException.ThrowIfNull(generatorVersion);

		if (string.IsNullOrWhiteSpace(generatorName))
			throw new ArgumentException("A generator name is required.", nameof(generatorName));

		if (string.IsNullOrWhiteSpace(generatorVersion))
			throw new ArgumentException("A generator version is required.", nameof(generatorVersion));

		GeneratorName = generatorName;
		GeneratorVersion = generatorVersion;
	}

	/// <summary>
	/// Gets the generator name.
	/// </summary>
	public string GeneratorName { get; }

	/// <summary>
	/// Gets the generator version.
	/// </summary>
	public string GeneratorVersion { get; }
}

/// <summary>
/// Supplies explicit output formatting for normalized string-table serialization.
/// </summary>
public sealed class IrisScriptStringTableWriteOptions
{
	/// <summary>
	/// Initializes a new instance of the <see cref="IrisScriptStringTableWriteOptions"/> class.
	/// </summary>
	/// <param name="newlineStyle">The line ending to emit.</param>
	/// <param name="generatedHeader">Optional generated-header metadata.</param>
	public IrisScriptStringTableWriteOptions(
		IrisScriptStringTableNewlineStyle newlineStyle = IrisScriptStringTableNewlineStyle.Lf,
		IrisScriptStringTableHeader? generatedHeader = null)
	{
		NewlineStyle = newlineStyle;
		GeneratedHeader = generatedHeader;
	}

	/// <summary>
	/// Gets the line ending to emit.
	/// </summary>
	public IrisScriptStringTableNewlineStyle NewlineStyle { get; }

	/// <summary>
	/// Gets optional generated-header metadata.
	/// </summary>
	public IrisScriptStringTableHeader? GeneratedHeader { get; }
}

/// <summary>
/// Identifies a parser diagnostic.
/// </summary>
public enum IrisScriptStringTableDiagnosticCode
{
	/// <summary>
	/// A section header is malformed or empty.
	/// </summary>
	MalformedSectionHeader,

	/// <summary>
	/// An ExtraNG row does not contain the required integer and colon.
	/// </summary>
	MalformedExtraNgRow,

	/// <summary>
	/// An ExtraNG row ID is not a valid integer.
	/// </summary>
	InvalidExtraNgId,

	/// <summary>
	/// A section name occurs more than once.
	/// </summary>
	DuplicateSectionName,

	/// <summary>
	/// Non-comment text occurs before the first section.
	/// </summary>
	UnexpectedPreambleText
}

/// <summary>
/// Describes one typed string-table parse diagnostic.
/// </summary>
public sealed class IrisScriptStringTableDiagnostic
{
	/// <summary>
	/// Initializes a new instance of the <see cref="IrisScriptStringTableDiagnostic"/> class.
	/// </summary>
	/// <param name="code">The diagnostic code.</param>
	/// <param name="line">The one-based source line.</param>
	/// <param name="column">The one-based source column.</param>
	/// <param name="message">The diagnostic message.</param>
	public IrisScriptStringTableDiagnostic(
		IrisScriptStringTableDiagnosticCode code,
		int line,
		int column,
		string message)
	{
		ArgumentNullException.ThrowIfNull(message);

		Code = code;
		Line = line;
		Column = column;
		Message = message;
	}

	/// <summary>
	/// Gets the diagnostic code.
	/// </summary>
	public IrisScriptStringTableDiagnosticCode Code { get; }

	/// <summary>
	/// Gets the one-based source line.
	/// </summary>
	public int Line { get; }

	/// <summary>
	/// Gets the one-based source column.
	/// </summary>
	public int Column { get; }

	/// <summary>
	/// Gets the diagnostic message.
	/// </summary>
	public string Message { get; }
}

/// <summary>
/// Contains the result of parsing an IrisScript string-table source.
/// </summary>
public sealed class IrisScriptStringTableParseResult
{
	/// <summary>
	/// Initializes a new instance of the <see cref="IrisScriptStringTableParseResult"/> class.
	/// </summary>
	/// <param name="model">The parsed model, or <see langword="null"/> when diagnostics exist.</param>
	/// <param name="diagnostics">The diagnostics produced by parsing.</param>
	public IrisScriptStringTableParseResult(
		IrisScriptStringTable? model,
		IEnumerable<IrisScriptStringTableDiagnostic> diagnostics)
	{
		ArgumentNullException.ThrowIfNull(diagnostics);

		Model = model;
		Diagnostics = new ReadOnlyCollection<IrisScriptStringTableDiagnostic>(diagnostics.ToArray());
	}

	/// <summary>
	/// Gets a value indicating whether parsing produced a publishable model.
	/// </summary>
	public bool IsSuccess => Model is not null && Diagnostics.Count == 0;

	/// <summary>
	/// Gets the parsed model, or <see langword="null"/> when parsing failed.
	/// </summary>
	public IrisScriptStringTable? Model { get; }

	/// <summary>
	/// Gets the typed diagnostics in source order.
	/// </summary>
	public IReadOnlyList<IrisScriptStringTableDiagnostic> Diagnostics { get; }
}
