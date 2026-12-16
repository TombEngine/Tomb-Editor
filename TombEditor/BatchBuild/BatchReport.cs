#nullable enable

using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace TombEditor.BatchBuild;

/// <summary>
/// The report that Tomb Editor writes to its standard output in batch mode. It is line based and meant to be read by a program (the IDE) as the lines arrive.
/// <para>
/// A line of the report has fields that are separated by one tab character, and the first field is <c>TEB</c>. A line that does not start with <c>TEB</c> and a tab is not part of
/// the report and is to be ignored; so is a line whose second field the reader does not know, so that later versions can add lines. A field never contains a tab or a line break:
/// those are replaced by a space. The text is UTF-8 without a byte order mark and every line ends with a line feed. The standard output is the only channel; nothing is written to the
/// standard error. The numbers are written with digits only.
/// </para>
/// <para>
/// <c>TEB START version levels</c>: the first line of a run that starts. <c>version</c> is <see cref="FormatVersion"/>; <c>levels</c> is the number of entries of the batch list. The entries are
/// numbered from 1 in the order of the list, and an entry that is not a <c>.prj2</c> file counts. A run that cannot start (see <c>ERROR</c>) has no <c>START</c> line.
/// </para>
/// <para>
/// <c>TEB LEVEL index levels path</c>: the build of an entry starts. <c>path</c> is the <c>.prj2</c> file as the list names it.
/// </para>
/// <para>
/// <c>TEB PROGRESS index percent text</c>: the loader or the compiler reports progress. <c>percent</c> is a whole number from 0 to 100, or empty when the message has none; <c>text</c> may be empty.
/// </para>
/// <para>
/// <c>TEB INFO index text</c> and <c>TEB WARN index text</c>: a message of the loader or the compiler. The index is 0 for a message that belongs to no entry.
/// </para>
/// <para>
/// <c>TEB RESULT index status reason output text</c>: the entry is finished. <c>status</c> is <c>OK</c>, <c>FAILED</c>, <c>SKIPPED</c> or <c>CANCELED</c>. <c>reason</c> is empty for <c>OK</c> and otherwise the
/// name of the <see cref="BatchFailure"/> in capital letters with underscores (<c>NOT_PRJ2</c>, <c>FILE_MISSING</c>, <c>OPEN_FAILED</c>, <c>UNSUPPORTED_PROJECT</c>, <c>NO_WAD</c>, <c>WAD_MISSING</c>,
/// <c>TEXTURE_MISSING</c>, <c>INVALID_OUTPUT</c>, <c>COMPILE_FAILED</c>, <c>UNEXPECTED</c>, <c>CANCELED</c>). <c>output</c> is the compiled level for <c>OK</c> and empty otherwise. <c>text</c>
/// is a sentence for the user and may be empty.
/// </para>
/// <para>
/// <c>TEB ERROR code text</c>: something stopped the run outside of an entry. <c>code</c> is the name of the <see cref="BatchExitCode"/> in capital letters with underscores
/// (<c>INVALID_ARGUMENTS</c>, <c>STARTUP_FAILED</c>, <c>UNEXPECTED_ERROR</c>).
/// </para>
/// <para>
/// <c>TEB END succeeded failed skipped exitcode</c>: the last line, written once, unless the process is killed. <c>exitcode</c> is the number of the <see cref="BatchExitCode"/>, which is the exit
/// code of the process too.
/// </para>
/// </summary>
public sealed class BatchReport
{
    /// <summary>The version of the format that this class writes.</summary>
    public const int FormatVersion = 1;

    /// <summary>The first field of every line of the report.</summary>
    public const string Prefix = "TEB";

    private readonly object _gate = new();
    private readonly TextWriter _writer;

    /// <summary>
    /// Creates a report that writes to a writer.
    /// </summary>
    /// <param name="writer">The writer. Every line is flushed when it is written.</param>
    public BatchReport(TextWriter writer)
        => _writer = writer;

    /// <summary>
    /// Creates a report on the standard output of the process, as UTF-8 without a byte order mark. A process that has no standard output (no console and no redirection) writes nowhere.
    /// </summary>
    /// <returns>The report.</returns>
    public static BatchReport ForStandardOutput()
    {
        Stream stream = Console.OpenStandardOutput();

        return new(new StreamWriter(stream, new UTF8Encoding(false)) { NewLine = "\n", AutoFlush = true });
    }

    /// <summary>Writes the first line.</summary>
    public void Start(int levelCount)
        => Write("START", Number(FormatVersion), Number(levelCount));

    /// <summary>Writes the line of an entry whose build starts.</summary>
    public void LevelStarted(int index, int levelCount, string path)
        => Write("LEVEL", Number(index), Number(levelCount), path);

    /// <summary>Writes a progress line. A negative percent is written as an empty field.</summary>
    public void Progress(int index, float percent, string message)
        => Write("PROGRESS", Number(index), percent < 0.0f ? string.Empty : Number((int)Math.Round(Math.Clamp(percent, 0.0f, 100.0f))), message);

    /// <summary>Writes an information line.</summary>
    public void Info(int index, string message)
        => Write("INFO", Number(index), message);

    /// <summary>Writes a warning line.</summary>
    public void Warn(int index, string message)
        => Write("WARN", Number(index), message);

    /// <summary>Writes the line that finishes an entry.</summary>
    public void Result(int index, BatchLevelResult result)
        => Write("RESULT", Number(index), StatusName(result.Status), result.Failure == BatchFailure.None ? string.Empty : ToUpperSnake(result.Failure.ToString()),
            result.OutputPath ?? string.Empty, result.Message ?? string.Empty);

    /// <summary>Writes the line of an error that stopped the run.</summary>
    public void Error(BatchExitCode code, string message)
        => Write("ERROR", ToUpperSnake(code.ToString()), message);

    /// <summary>Writes the last line.</summary>
    public void End(int succeeded, int failed, int skipped, BatchExitCode code)
        => Write("END", Number(succeeded), Number(failed), Number(skipped), Number((int)code));

    /// <summary>
    /// Makes text fit in a field: a tab or a line break becomes a space, and the ends are trimmed.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The text without tabs and line breaks.</returns>
    public static string Sanitize(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return string.Empty;

        var builder = new StringBuilder(text.Length);

        foreach (char character in text)
            builder.Append(character is '\t' or '\r' or '\n' ? ' ' : character);

        return builder.ToString().Trim();
    }

    private static string Number(int value)
        => value.ToString(CultureInfo.InvariantCulture);

    private static string StatusName(BatchLevelStatus status) => status switch
    {
        BatchLevelStatus.Succeeded => "OK",
        BatchLevelStatus.Failed => "FAILED",
        BatchLevelStatus.Skipped => "SKIPPED",
        _ => "CANCELED"
    };

    private static string ToUpperSnake(string pascalCase)
    {
        var builder = new StringBuilder(pascalCase.Length + 4);

        for (int i = 0; i < pascalCase.Length; i++)
        {
            if (i > 0 && char.IsUpper(pascalCase[i]))
                builder.Append('_');

            builder.Append(char.ToUpperInvariant(pascalCase[i]));
        }

        return builder.ToString();
    }

    private void Write(string kind, params string[] fields)
    {
        var line = new StringBuilder(Prefix).Append('\t').Append(kind);

        foreach (string field in fields)
            line.Append('\t').Append(Sanitize(field));

        line.Append('\n');

        lock (_gate)
        {
            try
            {
                _writer.Write(line.ToString());
                _writer.Flush();
            }
            catch (Exception exception) when (exception is IOException or ObjectDisposedException)
            {
                // The reader of the pipe is gone: the build goes on and the report is lost.
            }
        }
    }
}
