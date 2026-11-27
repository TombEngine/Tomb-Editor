using System;
using System.Globalization;

namespace TombIDE.Core.Build;

/// <summary>
/// Reads the lines that Tomb Editor writes in batch mode. The format is the one that <c>TombEditor.BatchBuild.BatchReport</c> documents: every line of the report is
/// <c>TEB</c>, a kind and its fields, separated by one tab character. Any other line is not part of the report and any kind that this version does not know is kept as text, so that
/// a later Tomb Editor can add lines without breaking the IDE. A line that has the right kind and fields that cannot be read is kept as text too: the parser never throws.
/// </summary>
public static class BuildOutputParser
{
	/// <summary>The first field of every line of the report.</summary>
	public const string Prefix = "TEB";

	/// <summary>The version of the report that this parser reads (the second field of the <c>START</c> line).</summary>
	public const int FormatVersion = 1;

	/// <summary>
	/// Reads one line.
	/// </summary>
	/// <param name="line">The line, without its line break.</param>
	/// <param name="isError">Whether the line came from the error stream; a line of the report is read the same way on both streams.</param>
	/// <returns>The event that the line is, or a <see cref="BuildText"/>.</returns>
	public static BuildEvent Parse(string line, bool isError = false)
		=> TryParse(line) ?? new BuildText(line, isError);

	private static BuildEvent? TryParse(string line)
	{
		string[] fields = line.Split('\t');

		if (fields.Length < 2 || fields[0] != Prefix)
			return null;

		return fields[1] switch
		{
			"START" => fields.Length >= 4 && Number(fields[2]) is not null && Number(fields[3]) is { } count ? new BuildStarted(count) : null,
			"LEVEL" => fields.Length >= 5 && Number(fields[2]) is { } index && Number(fields[3]) is { } count ? new LevelBuildStarted(index, count, fields[4]) : null,
			"PROGRESS" => fields.Length >= 5 && Number(fields[2]) is { } index ? new BuildProgress(index, Number(fields[3]), fields[4]) : null,
			"INFO" => fields.Length >= 4 && Number(fields[2]) is { } index ? new BuildNote(index, IsWarning: false, fields[3]) : null,
			"WARN" => fields.Length >= 4 && Number(fields[2]) is { } index ? new BuildNote(index, IsWarning: true, fields[3]) : null,
			"RESULT" => ParseResult(fields),
			"ERROR" => fields.Length >= 4 ? new BuildErrorReported(fields[2], fields[3]) : null,
			"END" => fields.Length >= 6 && Number(fields[2]) is { } ok && Number(fields[3]) is { } failed && Number(fields[4]) is { } skipped && Number(fields[5]) is { } code
				? new BuildEnded(ok, failed, skipped, code)
				: null,
			_ => null
		};
	}

	private static LevelBuildFinished? ParseResult(string[] fields)
	{
		if (fields.Length < 7 || Number(fields[2]) is not { } index)
			return null;

		LevelBuildStatus? status = fields[3] switch
		{
			"OK" => LevelBuildStatus.Succeeded,
			"FAILED" => LevelBuildStatus.Failed,
			"SKIPPED" => LevelBuildStatus.Skipped,
			"CANCELED" => LevelBuildStatus.Canceled,
			_ => null
		};

		return status is { } known ? new LevelBuildFinished(index, known, NullIfEmpty(fields[4]), NullIfEmpty(fields[5]), fields[6]) : null;
	}

	private static int? Number(string field)
		=> int.TryParse(field, NumberStyles.None, CultureInfo.InvariantCulture, out int value) ? value : null;

	private static string? NullIfEmpty(string field)
		=> field.Length == 0 ? null : field;
}
